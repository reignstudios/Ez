namespace Ez;

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;

// What one `ez` process printed, and how it ended.
sealed class EzResult
{
	internal int code;
	internal string output = "";
}

// One test, run by one worker of the pool.
sealed class SuiteTest
{
	internal string kind = "";  // `Pass`, `Fail` or `Project`.
	internal string group = ""; // The folder of a pass test in `Pass`.
	internal string name = "";
	internal List<SuiteTest>? followers; // The tests that may start only when this one has ended.

	internal string label()
	{
		if (group.Length != 0) return kind + "/" + group + "/" + name;
		return kind + "/" + name;
	}
}

// `ez suite`: runs the tests of the Ez repository (`Ez.Tests`) on any system.
//
// Every test is an `ez` process of its own, because the compiler keeps its state in static fields.
static class Suite
{
	private static string repository = "";
	private static string testsPath = "";
	private static string ezPath = "";

	private static readonly List<string> passArguments = new(); // Go to `ez test` of every pass test.
	private static bool listPassed;

	// The queue of the workers. Everything below is read and written under this lock.
	private static readonly object queueLock = new();
	private static readonly LinkedList<SuiteTest> queue = new();
	private static int leadersRunning; // Tests taken from the queue that will still add their followers.
	private static int passedCount;
	private static int failedCount;

	private static void printHelp()
	{
		Console.WriteLine();
		Console.WriteLine("  Runs the tests in `Ez.Tests`.");
		Console.WriteLine();
		Console.WriteLine("   $ ez suite                 -- Run every test.");
		Console.WriteLine("   $ ez suite <Name>..        -- Run the named tests, of any kind.");
		Console.WriteLine("   $ ez suite Pass            -- Run every test of one kind: Pass, Fail or Project.");
		Console.WriteLine();
		Console.WriteLine("   -jobs N       -- Run N tests at a time (default: one for each processor).");
		Console.WriteLine("   -emit FOLDER  -- Write the C of the pass tests to FOLDER with a script that compiles and runs");
		Console.WriteLine("                    them, for a machine without an Ez compiler. `-target NAME` chooses the machine.");
		Console.WriteLine();
		Console.WriteLine("   Other options go to `ez test` of the pass tests: -rebuild, -Clang, -O2, ..");
		Console.WriteLine();
	}

	// `args[0]` is `suite`. Returns the exit code.
	internal static int run(string[] args)
	{
		var names = new List<string>();
		var jobs = Environment.ProcessorCount;
		string? emitPath = null;
		string? targetName = null;

		for (var i = 1; i < args.Length; ++i)
		{
			var arg = args[i];
			switch (arg)
			{
				case "-h":
				case "-help":
					printHelp();
					return 0;

				case "-jobs":
					if (i + 1 >= args.Length || !int.TryParse(args[i + 1], out jobs) || jobs < 1)
						throw new Exception("-jobs requires a number of tests to run at a time.");
					i += 1;
					break;

				case "-emit":
					if (i + 1 >= args.Length || args[i + 1].StartsWith('-')) throw new Exception("-emit requires a folder.");
					emitPath = Path.GetFullPath(args[++i]);
					break;

				case "-target":
					if (i + 1 >= args.Length || args[i + 1].StartsWith('-')) throw new Exception("-target requires a system and an architecture, as in `Linux.X64`.");
					targetName = args[++i];
					break;

				case "-build":
				case "-cache":
				case "-with":
					throw new Exception($"`{arg}` is not an option of `ez suite`.");

				default:
					if (arg.StartsWith('-')) passArguments.Add(arg);
					else names.Add(arg);
					break;
			}
		}
		if (targetName != null && emitPath == null) throw new Exception("-target is for `ez suite -emit FOLDER`: the tests run on this machine.");

		findRepository();

		var tests = selectTests(names);
		if (emitPath != null) return SuiteEmit.write(tests, emitPath, targetName, jobs);

		listPassed = names.Count != 0 && tests.Count <= 40;
		// The tests are what runs in parallel, so each compiles its C one file at a time.
		if (tests.Count > jobs) passArguments.Add("-single");

		var timer = Stopwatch.StartNew();
		Console.WriteLine($"=== Running {tests.Count} tests, {jobs} at a time ===");
		fillQueue(tests);
		runWorkers(jobs, work);
		Console.WriteLine(FormattableString.Invariant($"=== Summary: {passedCount} passed, {failedCount} failed, in {timer.Elapsed.TotalSeconds:F0}s ==="));

		if (failedCount != 0 || passedCount != tests.Count) return 1;
		return 0;
	}

	// The repository is the first folder above this program that holds `Ez.Tests`.
	private static void findRepository()
	{
		ezPath = Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "ez.exe" : "ez");
		if (!File.Exists(ezPath)) throw new Exception($"No Ez compiler at '{ezPath}'.");

		var folder = new DirectoryInfo(AppContext.BaseDirectory);
		while (folder != null && !Directory.Exists(Path.Combine(folder.FullName, "Ez.Tests")))
		{
			folder = folder.Parent;
		}
		if (folder == null) throw new Exception($"No `Ez.Tests` folder above '{AppContext.BaseDirectory}': `ez suite` runs from a build of the Ez repository.");

		repository = folder.FullName;
		testsPath = Path.Combine(repository, "Ez.Tests");
	}

	// The folder an environment variable names, or `folderName` of the repository when it is not set.
	internal static string libraryPath(string variable, string folderName)
	{
		var path = Environment.GetEnvironmentVariable(variable);
		if (!string.IsNullOrEmpty(path)) return path;
		return Path.Combine(repository, folderName);
	}

	internal static string repositoryPath(string relative)
	{
		return Path.Combine(repository, relative);
	}

	internal static string testFolder(SuiteTest test)
	{
		if (test.kind == "Pass") return Path.Combine(testsPath, "Pass", test.group);
		return Path.Combine(testsPath, test.kind, test.name);
	}

	// Where a project test works on its copy.
	internal static string workFolder(SuiteTest test)
	{
		return Path.Combine(testsPath, "bin", test.name);
	}

	private static string[] sortedFolders(string path)
	{
		var folders = Directory.GetDirectories(path);
		Array.Sort(folders, StringComparer.Ordinal);
		return folders;
	}

	private static List<SuiteTest> findTests()
	{
		var tests = new List<SuiteTest>();
		foreach (var folder in sortedFolders(Path.Combine(testsPath, "Project")))
		{
			tests.Add(new SuiteTest { kind = "Project", name = Path.GetFileName(folder) });
		}
		foreach (var folder in sortedFolders(Path.Combine(testsPath, "Pass")))
		{
			var files = Directory.GetFiles(folder, "*.z");
			Array.Sort(files, StringComparer.Ordinal);
			foreach (var file in files)
			{
				tests.Add(new SuiteTest { kind = "Pass", group = Path.GetFileName(folder), name = Path.GetFileNameWithoutExtension(file) });
			}
		}
		foreach (var folder in sortedFolders(Path.Combine(testsPath, "Fail")))
		{
			tests.Add(new SuiteTest { kind = "Fail", name = Path.GetFileName(folder) });
		}
		return tests;
	}

	// The tests `names` asks for: a test, a group of pass tests, or a kind. No names is every test.
	private static List<SuiteTest> selectTests(List<string> names)
	{
		var all = findTests();
		if (names.Count == 0) return all;

		var selected = new List<SuiteTest>();
		foreach (var name in names)
		{
			var found = false;
			foreach (var test in all)
			{
				if (test.name != name && test.group != name && test.kind != name) continue;
				found = true;
				if (!selected.Contains(test)) selected.Add(test);
			}
			if (!found) throw new Exception($"No test, group or kind of test is named `{name}` in '{testsPath}'.");
		}
		return selected;
	}

	// The programs of one group have a cache folder each and share `bin/cache/tree.ini`, which the first `ez test`
	// fills for the whole folder. So one test of each group runs first, and the rest of the group follows it.
	private static void fillQueue(List<SuiteTest> tests)
	{
		var leaders = new Dictionary<string, SuiteTest>();
		// From the last test to the first: which one leads does not matter, and the slowest one (`AllCreate`) does not.
		for (var i = tests.Count - 1; i >= 0; --i)
		{
			var test = tests[i];
			if (test.kind != "Pass") continue;
			if (leaders.TryGetValue(test.group, out var leader))
			{
				if (leader.followers == null) leader.followers = new List<SuiteTest>();
				leader.followers.Add(test);
				continue;
			}
			leaders[test.group] = test;
			queue.AddLast(test);
		}
		foreach (var test in tests)
		{
			if (test.kind != "Pass") queue.AddLast(test);
		}
	}

	// Runs `action` on `count` threads and waits for all of them.
	internal static void runWorkers(int count, Action action)
	{
		var threads = new List<Thread>();
		for (var i = 0; i < count; ++i)
		{
			var thread = new Thread(() => action());
			thread.Start();
			threads.Add(thread);
		}
		foreach (var thread in threads)
		{
			thread.Join();
		}
	}

	// The next test, or null when there is none and none will be added.
	private static SuiteTest? takeTest()
	{
		lock (queueLock)
		{
			while (queue.First == null)
			{
				if (leadersRunning == 0) return null;
				Monitor.Wait(queueLock);
			}
			var test = queue.First.Value;
			queue.RemoveFirst();
			if (test.followers != null) leadersRunning += 1;
			return test;
		}
	}

	private static void work()
	{
		while (true)
		{
			var test = takeTest();
			if (test == null) return;

			// The text that says what went wrong, or null.
			string? failure;
			try
			{
				switch (test.kind)
				{
					case "Pass": failure = runPass(test); break;
					case "Fail": failure = runFail(test); break;
					default: failure = ProjectTest.run(test); break;
				}
			}
			catch (Exception error) { failure = $"    The test stopped: {error.Message}"; }

			lock (queueLock)
			{
				if (failure == null)
				{
					passedCount += 1;
					if (listPassed) Console.WriteLine($"  [PASS] {test.label()}");
				}
				else
				{
					failedCount += 1;
					Console.WriteLine($"  [FAIL] {test.label()}");
					Console.WriteLine(failure);
				}

				if (test.followers != null)
				{
					// In front of the queue, so the longest group is not what the end waits for.
					foreach (var follower in test.followers) queue.AddFirst(follower);
					leadersRunning -= 1;
					Monitor.PulseAll(queueLock);
				}
			}
		}
	}

	private static string? runPass(SuiteTest test)
	{
		var arguments = new List<string> { "test", test.name };
		arguments.AddRange(passArguments);
		var result = runEz(testFolder(test), arguments);
		if (result.code == 0) return null;

		// Without the lines that only name a module that was loaded.
		var text = new StringBuilder();
		foreach (var line in result.output.Split('\n'))
		{
			if (!line.Contains(" ├─ ")) text.Append("    ").Append(line).Append('\n');
		}
		return text.ToString().TrimEnd();
	}

	private static string? runFail(SuiteTest test)
	{
		var folder = testFolder(test);
		if (!File.Exists(Path.Combine(folder, test.name + ".z"))) return $"    Missing file {test.name}.z";

		var result = runEz(folder, new List<string> { "check", test.name });
		if (result.code != 0) return null;
		return "    Expected failure, but succeeded.";
	}

	// Runs `ez` in `folder` and keeps what it prints.
	internal static EzResult runEz(string folder, List<string> arguments)
	{
		var start = new ProcessStartInfo
		{
			FileName = ezPath,
			WorkingDirectory = folder,
			UseShellExecute = false,
			RedirectStandardInput = true,
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			CreateNoWindow = true
		};
		foreach (var argument in arguments)
		{
			start.ArgumentList.Add(argument);
		}
		start.Environment["EZLIB"] = libraryPath("EZLIB", "Ez.Library");
		start.Environment["EZLIBC"] = libraryPath("EZLIBC", "Ez.Library.C");

		var output = new StringBuilder();
		using (var process = new Process())
		{
			process.StartInfo = start;
			DataReceivedEventHandler keepLine = (sender, line) =>
			{
				if (line.Data == null) return;
				lock (output) { output.Append(line.Data).Append('\n'); }
			};
			process.OutputDataReceived += keepLine;
			process.ErrorDataReceived += keepLine;
			process.Start();
			process.StandardInput.Close();
			process.BeginOutputReadLine();
			process.BeginErrorReadLine();
			process.WaitForExit();
			return new EzResult { code = process.ExitCode, output = output.ToString() };
		}
	}
}
