namespace Ez;

using System;
using System.Collections.Generic;
using System.IO;

// `ez suite -emit FOLDER`: writes the C of the pass tests for a target into one folder, with the runtime header, the
// probe, the profile the C was written from, and `run.sh`, which compiles and runs them. The folder is what goes to
// a machine that has a C compiler and a shell and no Ez compiler.
static class SuiteEmit
{
	private static readonly object listLock = new();
	private static int nextTest;
	private static int writtenCount;
	private static int failedCount;

	internal static int write(List<SuiteTest> tests, string outPath, string? targetName, int jobs)
	{
		if (targetName != null) Target.set(targetName);
		var profile = Path.Combine(Suite.libraryPath("EZLIB", "Ez.Library"), "targets", Target.name + ".ini");
		if (!File.Exists(profile)) throw new Exception($"No profile for the target {Target.name}: '{profile}' is missing.");

		// Only a folder this command wrote is replaced.
		if (Directory.Exists(outPath))
		{
			var isEmpty = Directory.GetFileSystemEntries(outPath).Length == 0;
			var isOurs = File.Exists(Path.Combine(outPath, "run.sh")) && File.Exists(Path.Combine(outPath, "profile.ini"));
			if (!isEmpty && !isOurs) throw new Exception($"'{outPath}' holds other files. Name a new folder.");
			Directory.Delete(outPath, true);
		}

		var passTests = new List<SuiteTest>();
		foreach (var test in tests)
		{
			if (test.kind == "Pass") passTests.Add(test);
		}

		var workPath = Path.Combine(outPath, "_work");
		Directory.CreateDirectory(workPath);
		Suite.runWorkers(jobs, () => writeTests(passTests, outPath, workPath));
		Directory.Delete(workPath, true);

		copyFolder(Suite.libraryPath("EZLIBC", "Ez.Library.C"), Path.Combine(outPath, "runtime"));
		File.Copy(Suite.repositoryPath("Ez.Utils/Probe/Probe.c"), Path.Combine(outPath, "Probe.c"));
		File.Copy(profile, Path.Combine(outPath, "profile.ini"));
		// A shell does not read a script with Windows line ends.
		var script = File.ReadAllText(Suite.repositoryPath("Ez.Utils/Probe/run.sh"));
		File.WriteAllText(Path.Combine(outPath, "run.sh"), script.Replace("\r\n", "\n"));

		Console.WriteLine($"=== Wrote {writtenCount} tests for {Target.name} to {outPath} ({failedCount} could not be written) ===");
		if (failedCount != 0) return 1;
		return 0;
	}

	private static void writeTests(List<SuiteTest> tests, string outPath, string workPath)
	{
		while (true)
		{
			SuiteTest test;
			lock (listLock)
			{
				if (nextTest >= tests.Count) return;
				test = tests[nextTest];
				nextTest += 1;
			}

			string? failure;
			try { failure = writeTest(test, outPath, workPath); }
			catch (Exception error) { failure = error.Message; }

			lock (listLock)
			{
				if (failure == null)
				{
					writtenCount += 1;
				}
				else
				{
					failedCount += 1;
					Console.WriteLine($"  [FAIL] {test.label()} was not written");
					Console.WriteLine(failure);
				}
			}
		}
	}

	private static string? writeTest(SuiteTest test, string outPath, string workPath)
	{
		var name = test.group + "_" + test.name;
		var buildPath = Path.Combine(workPath, name);
		var result = Suite.runEz(Suite.testFolder(test), new List<string> { "write", test.name, "-build", buildPath, "-target", Target.name });
		if (result.code != 0) return result.output;

		var sources = Directory.GetFiles(buildPath, "*.c", SearchOption.AllDirectories);
		if (sources.Length == 0) return "    No C was written.";

		var folder = Path.Combine(outPath, "tests", name);
		Directory.CreateDirectory(folder);
		foreach (var source in sources)
		{
			File.Copy(source, Path.Combine(folder, Path.GetFileName(source)));
		}
		return null;
	}

	internal static void copyFolder(string from, string to)
	{
		Directory.CreateDirectory(to);
		foreach (var file in Directory.GetFiles(from))
		{
			File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
		}
		foreach (var folder in Directory.GetDirectories(from))
		{
			// Build output is never part of a test: a `bin` left by a run of `ez` in the folder stays behind.
			if (Path.GetFileName(folder) == "bin") continue;
			copyFolder(folder, Path.Combine(to, Path.GetFileName(folder)));
		}
	}
}
