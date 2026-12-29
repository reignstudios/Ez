namespace Ez;

using System;
using System.Collections.Generic;
using System.IO;

// The commands that look a program up: `ez find`, `ez search` and `ez describe`.
//
// All three load and walk the program once, in the same way (`NameIndex.load`), and differ in which records they
// ask for and how they print them:
// - `find <name>..`      the definitions of a name in the working folder, parameters included, in file order.
// - `search <name>..`    the definitions of a name in every package, the most used by the program first.
// - `describe <path>..`  a module, type or node and all it holds, one record a line for a program to read.
// Every word after the command is a name or a path. None is an option.
static class Find
{
	internal static int run(string[] args)
	{
		var command = args[0];
		if (args.Length < 2)
		{
			printHelp(command);
			return 0;
		}

		var library = Environment.GetEnvironmentVariable("EZLIB");
		if (string.IsNullOrEmpty(library)) throw new Exception("ERROR - Failed to get Ez library directory.");
		Target.loadProfile(library);
		NameIndex.load(library, Directory.GetCurrentDirectory());

		var result = 0;
		for (var i = 1; i < args.Length; ++i)
		{
			var word = args[i];
			var isDescribe = command == "describe";
			if (i != 1 && !isDescribe) Console.WriteLine();

			if (isDescribe ? !NameIndex.isPath(word) : !NameIndex.isName(word))
			{
				if (isDescribe) printRecord("Invalid", word, "", "", "", "", "", "", "", 0, 0);
				else
				{
					Console.WriteLine("Invalid Name");
					Console.WriteLine($"Name = {word}");
				}
				result = 1;
				continue;
			}

			List<NameIndex.Place> places;
			if (isDescribe) places = NameIndex.held(word);
			else
			{
				places = new List<NameIndex.Place>();
				foreach (var place in NameIndex.named(word))
				{
					if (command == "find" && !place.inProgram) continue;
					if (command == "search" && place.kind == "Param") continue;
					places.Add(place);
				}
				if (command == "find") places.Sort(NameIndex.compareFiles);
				else places.Sort(NameIndex.compareUses);
			}

			if (places.Count == 0)
			{
				if (isDescribe) printRecord("NotFound", word, "", "", "", "", "", "", "", 0, 0);
				else
				{
					Console.WriteLine("Not Found");
					Console.WriteLine($"Name = {word}");
				}
				result = 1;
				continue;
			}

			if (isDescribe)
			{
				foreach (var place in places)
				{
					printRecord(place.kind, place.name, place.owner, place.category, place.type, place.typeCategory, place.baseType, place.traits, place.path.Replace('\\', '/'), place.line, place.column);
				}
				continue;
			}

			Console.WriteLine((command == "find") ? "[Find]" : "[Search]");
			Console.WriteLine($"Name = {word}");
			foreach (var place in places)
			{
				var key = place.kind.PadRight(4);
				var owner = (place.owner.Length == 0) ? "" : $" in {place.owner}";
				Console.WriteLine($"{key} = \"{place.path.Replace('\\', '/')}\" (line {place.line}){owner}");
			}
		}

		// A module that did not parse, or a structure that did not resolve to its end: a name may be missing.
		if (command == "describe")
		{
			foreach (var problem in NameIndex.problems) printRecord("Skipped", oneLine(problem), "", "", "", "", "", "", "", 0, 0);
			if (NameIndex.stopped != null) printRecord("Stopped", oneLine(NameIndex.stopped), "", "", "", "", "", "", "", 0, 0);
			return result;
		}
		if (NameIndex.problems.Count != 0 || NameIndex.stopped != null) Console.WriteLine();
		foreach (var problem in NameIndex.problems) Console.WriteLine($"Skipped = {oneLine(problem)}");
		if (NameIndex.stopped != null) Console.WriteLine($"Stopped = {oneLine(NameIndex.stopped)}");
		return result;
	}

	// One record a line, its fields separated by a tab: the form a program reads.
	private static void printRecord(string kind, string name, string owner, string category, string type, string typeCategory, string baseType, string traits, string path, int line, int column)
	{
		var lineText = (line == 0) ? "" : line.ToString();
		var columnText = (column == 0) ? "" : column.ToString();
		Console.WriteLine(string.Join("\t", kind, name, owner, category, type, typeCategory, baseType, traits, path, lineText, columnText));
	}

	// The message of a compiler error on one line, without its frame and its `GUIDE:` line.
	private static string oneLine(string problem)
	{
		var result = "";
		foreach (var line in problem.Replace("--- ---------- ---", "\n").Split('\n'))
		{
			var text = line.Trim();
			if (text.Length == 0 || text.StartsWith("--- ") || text.StartsWith("ERROR in ") || text.StartsWith("GUIDE: ")) continue;
			result += (result.Length == 0) ? text : " " + text;
		}
		return result.Replace('\t', ' ');
	}

	private static void printHelp(string command)
	{
		Console.WriteLine();
		Console.WriteLine("  Look a program up. Each reads the working folder, the library and every package the");
		Console.WriteLine("  folder's `.ini` files name, and resolves their structure. Nothing is built.");
		Console.WriteLine();
		Console.WriteLine("   $ ez find <name>..      -- Where a name is defined in the working folder.");
		Console.WriteLine("   $ ez search <name>..    -- Where a name is defined in the program and its libraries,");
		Console.WriteLine("                              the place the program most likely means first.");
		Console.WriteLine("   $ ez describe <path>..  -- A module, type or node (`Rain.GUI`, `Scene`) and all it holds:");
		Console.WriteLine("                              one record a line, with tabs between the fields");
		Console.WriteLine("                              kind, name, owner, category, type, type category, base, traits,");
		Console.WriteLine("                              file, line, column.");
		Console.WriteLine();
		Console.WriteLine("  Every word is a name or a path, and none is an option.");
		Console.WriteLine("  Exits with 1 when a word is no name or has no definition.");
		Console.WriteLine();
	}
}
