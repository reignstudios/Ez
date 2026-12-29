namespace Ez;

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

// Runs one project test: `Project/<Name>/Test.txt`, one step on each line. `Ez.Tests/README.md` lists the steps.
//
// The test works on a copy of its folder in `Ez.Tests/bin`, so it may edit its files and starts without build
// output. The copy stays when the test fails.
sealed class ProjectTest
{
	private string root = "";   // The copy of the test's folder.
	private string folder = ""; // The folder the steps work in.
	private string output = ""; // What the last `ez` printed.
	private int runCount;

	private Dictionary<string, string> snapshot = new();
	private string snapshotPath = "";
	private Dictionary<string, string> tree = new();
	private readonly Dictionary<string, string> kept = new();

	// Returns what went wrong, or null.
	internal static string? run(SuiteTest test)
	{
		var scriptPath = Path.Combine(Suite.testFolder(test), "Test.txt");
		if (!File.Exists(scriptPath)) return "    Missing file Test.txt";

		var project = new ProjectTest();
		project.root = Suite.workFolder(test);
		project.folder = project.root;
		if (Directory.Exists(project.root)) Directory.Delete(project.root, true);
		SuiteEmit.copyFolder(Suite.testFolder(test), project.root);

		var failures = new StringBuilder();
		var lines = File.ReadAllLines(scriptPath);
		for (var i = 0; i < lines.Length; ++i)
		{
			var line = lines[i].Trim();
			if (line.Length == 0 || line[0] == '#') continue;

			string? failure;
			try { failure = project.step(line); }
			catch (IOException error) { failure = error.Message; }
			if (failure == null) continue;

			failures.Append($"    Test.txt:{i + 1}: {line}\n      {failure}\n");
		}
		if (project.runCount == 0) failures.Append("    The test runs nothing.\n");
		if (failures.Length != 0) return failures.ToString().TrimEnd('\n');

		Directory.Delete(project.root, true);
		return null;
	}

	// Splits `text` at its first space.
	private static void splitWord(string text, out string word, out string rest)
	{
		var space = text.IndexOf(' ');
		if (space < 0)
		{
			word = text;
			rest = "";
			return;
		}
		word = text.Substring(0, space);
		rest = text.Substring(space + 1).Trim();
	}

	private string path(string relative)
	{
		return Path.GetFullPath(Path.Combine(folder, relative));
	}

	// Does one line. Returns what went wrong, or null.
	private string? step(string line)
	{
		splitWord(line, out var verb, out var rest);
		if (rest.Length == 0 && verb != "unchanged" && verb != "tree") return "The step names nothing.";
		splitWord(rest, out var first, out var text);

		switch (verb)
		{
			case "on":
				// `on Linux <step>`, `on Linux.X64 <step>`: only on that machine.
				foreach (var part in first.Split('.'))
				{
					if (!Target.isMachineOption(part)) return $"`{part}` is not a system or an architecture.";
					if (part != Target.system && part != Target.architecture) return null;
				}
				return step(text);

			case "in":
				folder = Path.GetFullPath(Path.Combine(root, rest));
				if (!Directory.Exists(folder)) return "No such folder.";
				return null;

			case "pass":
				if (runEz(rest) == 0) return null;
				return "Expected success, but failed:\n" + errorLines();
			case "fail":
				if (runEz(rest) != 0) return null;
				return "Expected failure, but succeeded.";

			case "output": return expect(hasOutput(rest.Replace("\\t", "\t")), true); // `\t` is a tab.
			case "no-output": return expect(hasOutput(rest.Replace("\\t", "\t")), false);
			case "loaded": return expectLoaded(rest, true);
			case "no-loaded": return expectLoaded(rest, false);

			case "file": return expect(exists(rest), true);
			case "no-file": return expect(exists(rest), false);
			case "text": return expect(hasText(first, text), true);
			case "no-text": return expect(hasText(first, text), false);

			case "snapshot":
				snapshotPath = path(rest);
				snapshot = readTimes(snapshotPath);
				if (snapshot.Count == 0) return "The folder holds no files.";
				return null;
			case "unchanged":
				if (snapshotPath.Length == 0) return "No `snapshot` before it.";
				var changes = changedKeys(snapshot, readTimes(snapshotPath));
				if (changes.Count == 0) return null;
				return "These changed: " + string.Join(", ", changes);

			case "keep":
				kept[path(rest)] = File.ReadAllText(path(rest));
				return null;
			case "same":
				if (!kept.TryGetValue(path(rest), out var before)) return "No `keep` of the file before it.";
				return expect(File.ReadAllText(path(rest)) == before, true);

			case "create":
				File.WriteAllText(path(first), text.Replace("\\n", "\n"));
				return null;
			case "append":
				Thread.Sleep(50); // The file gets a time that differs from the last one.
				File.AppendAllText(path(first), text.Replace("\\n", "\n") + "\n");
				return null;
			case "delete":
				if (!File.Exists(path(rest))) return "No such file.";
				File.Delete(path(rest));
				return null;
			case "replace":
				var arrow = text.IndexOf(" => ", StringComparison.Ordinal);
				if (arrow < 0) return "The step has no ` => `.";
				var content = File.ReadAllText(path(first));
				if (!content.Contains(text.Substring(0, arrow))) return "The file does not hold the text.";
				File.WriteAllText(path(first), content.Replace(text.Substring(0, arrow), text.Substring(arrow + 4)));
				return null;
			case "swap": return swap(path(first), text);
			case "age":
				File.SetLastWriteTimeUtc(path(rest), File.GetLastWriteTimeUtc(path(rest)).AddDays(-1));
				return null;

			case "tree":
				tree = readTree();
				return null;
			case "tree-changed": return expectTreeChanged(rest);
			case "record": return expectRecord(first, text);
			case "no-record": return expect(readTree().ContainsKey(treeHeader("file " + rest)), false);

			default: return $"`{verb}` is not a step.";
		}
	}

	private static string? expect(bool found, bool wanted)
	{
		if (found == wanted) return null;
		if (wanted) return "It is not so.";
		return "It is there.";
	}

	// --- Running ---

	private int runEz(string arguments)
	{
		runCount += 1;
		var list = new List<string>(arguments.Split(' ', StringSplitOptions.RemoveEmptyEntries));
		var result = Suite.runEz(folder, list);
		output = result.output;
		return result.code;
	}

	// The lines of the output that say what failed, or all of it when none does.
	private string errorLines()
	{
		var found = new StringBuilder();
		foreach (var line in output.Split('\n'))
		{
			if (line.Contains("error", StringComparison.OrdinalIgnoreCase) || line.Contains("exception", StringComparison.OrdinalIgnoreCase) || line.Contains("FAILURE"))
				found.Append("        ").Append(line).Append('\n');
		}
		if (found.Length == 0) return output;
		return found.ToString().TrimEnd('\n');
	}

	// A path is written with `/` in the test and with the separator of the system in the output.
	private bool hasOutput(string text)
	{
		return output.Replace('\\', '/').Contains(text.Replace('\\', '/'));
	}

	// `ez` prints one line for each module it loads: two marks and the name.
	private bool isLoaded(string module)
	{
		foreach (var line in output.Split('\n'))
		{
			var words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
			if (words.Length == 3 && words[2].Trim() == module) return true;
		}
		return false;
	}

	private string? expectLoaded(string modules, bool wanted)
	{
		var wrong = new List<string>();
		foreach (var module in modules.Split(' ', StringSplitOptions.RemoveEmptyEntries))
		{
			if (isLoaded(module) != wanted) wrong.Add(module);
		}
		if (wrong.Count == 0) return null;
		return (wanted ? "Not loaded: " : "Loaded: ") + string.Join(", ", wrong);
	}

	// --- Files ---

	private bool exists(string relative)
	{
		return File.Exists(path(relative)) || Directory.Exists(path(relative));
	}

	// True when a file in the folder, or below it, holds the text.
	private bool hasText(string relative, string text)
	{
		if (!Directory.Exists(path(relative))) throw new IOException($"No folder {relative}.");
		if (text.Length == 0) throw new IOException("The step names no text.");
		foreach (var file in Directory.GetFiles(path(relative), "*", SearchOption.AllDirectories))
		{
			if (File.ReadAllText(file).Contains(text)) return true;
		}
		return false;
	}

	private static Dictionary<string, string> readTimes(string folderPath)
	{
		var times = new Dictionary<string, string>();
		foreach (var file in Directory.GetFiles(folderPath, "*", SearchOption.AllDirectories))
		{
			var info = new FileInfo(file);
			times[file] = $"{info.LastWriteTimeUtc.Ticks} {info.Length}";
		}
		return times;
	}

	// The keys whose values differ, and those only one of the two has.
	private static List<string> changedKeys(Dictionary<string, string> before, Dictionary<string, string> after)
	{
		var changed = new List<string>();
		foreach (var key in after.Keys)
		{
			if (!before.TryGetValue(key, out var value) || value != after[key]) changed.Add(key);
		}
		foreach (var key in before.Keys)
		{
			if (!after.ContainsKey(key)) changed.Add(key);
		}
		changed.Sort(StringComparer.Ordinal);
		return changed;
	}

	// Gives a file another text and leaves its time and its size as they were.
	private static string? swap(string filePath, string text)
	{
		var info = new FileInfo(filePath);
		var time = info.LastWriteTimeUtc;
		var size = info.Length;
		if (text.Length > size) return $"The text is longer than the file ({size}).";
		File.WriteAllText(filePath, text.PadRight((int)size, ' '));
		File.SetLastWriteTimeUtc(filePath, time);
		return null;
	}

	// --- `bin/cache/tree.ini`: what a build recorded about the source files ---

	// The sections by header.
	private Dictionary<string, string> readTree()
	{
		var sections = new Dictionary<string, string>();
		var header = "";
		foreach (var line in File.ReadAllLines(path("bin/cache/tree.ini")))
		{
			if (line.StartsWith('['))
			{
				header = line;
				sections[header] = "";
			}
			else if (header.Length != 0) sections[header] += line + "\n";
		}
		return sections;
	}

	// `file Deep/Leaf.z` is the section `[file <path>]`.
	private string treeHeader(string name)
	{
		splitWord(name, out var kind, out var relative);
		return "[" + kind + " " + path(relative) + "]";
	}

	private string? expectTreeChanged(string names)
	{
		var wanted = new List<string>();
		foreach (var name in names.Split(','))
		{
			wanted.Add(treeHeader(name.Trim()));
		}
		wanted.Sort(StringComparer.Ordinal);
		var changed = string.Join(" ", changedKeys(tree, readTree()));
		if (changed == string.Join(" ", wanted)) return null;
		return "These changed: " + changed;
	}

	private string? expectRecord(string relative, string line)
	{
		if (!readTree().TryGetValue(treeHeader("file " + relative), out var section)) return "No record of the file.";
		if (line.Length == 0 || ("\n" + section).Contains("\n" + line + "\n")) return null;
		return "The record is:\n" + section;
	}
}
