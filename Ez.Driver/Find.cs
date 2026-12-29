namespace Ez;

using System;
using System.IO;

// `ez find <name>..`: prints where each name is defined in the package of the working folder.
//
// The folder is parsed and nothing more (`NameIndex`): no library is read and nothing is resolved or built.
// Every word after `find` is a name. None is an option, so `ez find run -run` looks up `run` and rejects `-run`.
static class Find
{
	internal static int run(string[] args)
	{
		if (args.Length < 2)
		{
			printHelp();
			return 0;
		}

		// `$Name` in a source is read from the target profile, when the library is known.
		var library = Environment.GetEnvironmentVariable("EZLIB");
		if (!string.IsNullOrEmpty(library))
		{
			try { Target.loadProfile(library); }
			catch (Exception) { }
		}

		NameIndex.load(Directory.GetCurrentDirectory());

		var result = print("[Find]", args);
		// A module that did not parse may hold a name that was asked for.
		if (NameIndex.problems.Count != 0)
		{
			Console.WriteLine();
			foreach (var problem in NameIndex.problems)
			{
				Console.WriteLine($"Skipped = {oneLine(problem)}");
			}
		}
		return result;
	}

	// The message of a compiler error without its frame and its `GUIDE:` line.
	internal static string oneLine(string problem)
	{
		var result = "";
		foreach (var line in problem.Replace("--- ---------- ---", "\n").Split('\n'))
		{
			var text = line.Trim();
			if (text.Length == 0 || text.StartsWith("--- ") || text.StartsWith("ERROR in ") || text.StartsWith("GUIDE: ")) continue;
			result += (result.Length == 0) ? text : " " + text;
		}
		return result;
	}

	// One block for each word of `args` after the command. Returns 1 when a word has no place.
	internal static int print(string header, string[] args)
	{
		var result = 0;
		for (var i = 1; i < args.Length; ++i)
		{
			if (i != 1) Console.WriteLine();
			var name = args[i];

			if (!NameIndex.isName(name))
			{
				Console.WriteLine("Invalid Name");
				Console.WriteLine($"Name = {name}");
				result = 1;
				continue;
			}

			var places = NameIndex.find(name);
			if (places.Count == 0)
			{
				Console.WriteLine("Not Found");
				Console.WriteLine($"Name = {name}");
				result = 1;
				continue;
			}

			Console.WriteLine(header);
			Console.WriteLine($"Name = {name}");
			foreach (var place in places)
			{
				var key = place.kind.PadRight(4);
				var owner = (place.owner.Length == 0) ? "" : $" in {place.owner}";
				Console.WriteLine($"{key} = \"{place.path.Replace('\\', '/')}\" (line {place.line}){owner}");
			}
		}
		return result;
	}

	private static void printHelp()
	{
		Console.WriteLine();
		Console.WriteLine("  Prints where a name is defined in the package of the working folder: the file and the line.");
		Console.WriteLine();
		Console.WriteLine("   $ ez find <name>..  -- Every word is a name, and none is an option.");
		Console.WriteLine();
		Console.WriteLine("  The folder is parsed and nothing more: no library is read, nothing is resolved or built.");
		Console.WriteLine("  Prints `Not Found` or `Invalid Name` and exits with 1 when a name has no place.");
		Console.WriteLine();
	}
}
