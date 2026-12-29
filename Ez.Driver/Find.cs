namespace Ez;

using System;
using System.Collections.Generic;
using System.IO;

// The commands that look a program up: `ez find`, `ez search`, `ez describe` and `ez define`.
//
// All four load and walk the program once, in the same way (`NameIndex.load`), and differ in which records they
// ask for and how they print them:
// - `find <name>..`      the definitions of a name in the working folder, parameters included, in file order.
// - `search <name>..`    the definitions of a name in every package, the most used by the program first.
// - `describe <path>..`  a module, type or node and all it holds, one record a line for a program to read.
// - `define <File> <line> <column>`  what the name at a position resolved to, as records.
// - `errors <File>`      the errors of the program a file belongs to, as records.
// For the first three every word after the command is a name or a path, and none is an option.
static class Find
{
	internal static int run(string[] args)
	{
		var command = args[0];
		if (args.Length < 2)
		{
			printHelp();
			return 0;
		}
		if (command == "define") return runDefine(args);
		if (command == "errors") return runErrors(args);

		load(false, "");

		var result = 0;
		for (var i = 1; i < args.Length; ++i)
		{
			var word = args[i];
			var isDescribe = command == "describe";
			if (i != 1 && !isDescribe) Console.WriteLine();

			if (isDescribe ? !NameIndex.isPath(word) : !NameIndex.isName(word))
			{
				if (isDescribe) printRecord(new NameIndex.Place { kind = "Invalid", name = word });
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
			else if (command == "find") places = named(word, true, true);
			else places = named(word, false, false);

			if (places.Count == 0)
			{
				if (isDescribe) printRecord(new NameIndex.Place { kind = "NotFound", name = word });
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
				foreach (var place in places) printRecord(place);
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
			foreach (var problem in NameIndex.problems) printRecord(problem);
			return result;
		}
		if (NameIndex.problems.Count != 0) Console.WriteLine();
		foreach (var problem in NameIndex.problems) Console.WriteLine($"{problem.kind} = {problem.name}");
		return result;
	}

	// `ez define <File> <line> <column>`, with two options for whoever runs it (the ISP):
	// `-noSearchFallback`: a name that did not resolve is not looked up by its word.
	// `-noBuildSteps`: `ExecBeforeBuild` of the working folder is not run first.
	private static int runDefine(string[] args)
	{
		var words = new List<string>();
		var fallback = true;
		var buildSteps = true;
		for (var i = 1; i < args.Length; ++i)
		{
			switch (args[i])
			{
				case "-noSearchFallback": fallback = false; break;
				case "-noBuildSteps": buildSteps = false; break;
				default: words.Add(args[i]); break;
			}
		}
		if (words.Count != 3 || !int.TryParse(words[1], out var line) || !int.TryParse(words[2], out var column) || line < 1 || column < 1)
		{
			printRecord(new NameIndex.Place { kind = "Invalid", name = "ez define <File> <line> <column>, with the line and the column counted from 1" });
			return 1;
		}
		var file = Path.GetFullPath(words[0]);
		if (!File.Exists(file))
		{
			printRecord(new NameIndex.Place { kind = "Invalid", name = $"No such file: {file.Replace('\\', '/')}" });
			return 1;
		}

		// The program may have files a command writes (`ExecBeforeBuild`): they are written first, as for a build.
		NameIndex.Place? stepProblem = null;
		if (buildSteps)
		{
			try { BuildCommands.run(Directory.GetCurrentDirectory(), BuildCommands.beforeKey, true); }
			catch (Exception error) { stepProblem = new NameIndex.Place { kind = "Stopped", name = error.Message.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ') }; }
		}

		load(true, file);
		var places = NameIndex.defined(file, line, column);
		var word = NameIndex.wordAt(file, line, column);
		if (places.Count == 0 && fallback && word.Length != 0)
		{
			// The name did not resolve: every definition of the word, as `ez search` gives them.
			places = named(word, false, false);
			if (places.Count != 0) printRecord(new NameIndex.Place { kind = "Fallback", name = word });
		}

		foreach (var place in places) printRecord(place);
		if (places.Count == 0) printRecord(new NameIndex.Place { kind = "NotFound", name = word });
		if (stepProblem != null) printRecord(stepProblem);
		foreach (var problem in NameIndex.problems) printRecord(problem);
		return (places.Count == 0) ? 1 : 0;
	}

	// `ez errors <File>`: the errors of the program the file belongs to, each as a record of the kind `Error`.
	// Nothing is printed for a program without one. `-noBuildSteps` as for `define`.
	private static int runErrors(string[] args)
	{
		var words = new List<string>();
		var buildSteps = true;
		for (var i = 1; i < args.Length; ++i)
		{
			if (args[i] == "-noBuildSteps") buildSteps = false;
			else words.Add(args[i]);
		}
		if (words.Count != 1 || !File.Exists(words[0]))
		{
			printRecord(new NameIndex.Place { kind = "Invalid", name = "ez errors <File>, with a file that is there" });
			return 1;
		}

		var result = 0;
		if (buildSteps)
		{
			try { BuildCommands.run(Directory.GetCurrentDirectory(), BuildCommands.beforeKey, true); }
			catch (Exception error)
			{
				printRecord(new NameIndex.Place { kind = "Error", name = error.Message.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ') });
				result = 1;
			}
		}

		load(true, Path.GetFullPath(words[0]));
		foreach (var problem in NameIndex.problems)
		{
			problem.kind = "Error";
			printRecord(problem);
			result = 1;
		}
		return result;
	}

	private static void load(bool statements, string file)
	{
		var library = Environment.GetEnvironmentVariable("EZLIB");
		if (string.IsNullOrEmpty(library)) throw new Exception("ERROR - Failed to get Ez library directory.");
		Target.loadProfile(library);
		NameIndex.load(library, Directory.GetCurrentDirectory(), statements, file);
	}

	// The definitions of a name: of the working folder in file order (`find`), or of every package with the most
	// used first (`search`).
	private static List<NameIndex.Place> named(string word, bool programOnly, bool parameters)
	{
		var places = new List<NameIndex.Place>();
		foreach (var place in NameIndex.named(word))
		{
			if (programOnly && !place.inProgram) continue;
			if (!parameters && place.kind == "Param") continue;
			places.Add(place);
		}
		if (programOnly) places.Sort(NameIndex.compareFiles);
		else places.Sort(NameIndex.compareUses);
		return places;
	}

	// One record a line, its eleven fields separated by a tab: the form a program reads.
	internal static void printRecord(NameIndex.Place place)
	{
		var line = (place.line == 0) ? "" : place.line.ToString();
		var column = (place.column == 0) ? "" : place.column.ToString();
		Console.WriteLine(string.Join("\t", place.kind, place.name, place.owner, place.category, place.type, place.typeCategory, place.baseType, place.traits, place.path.Replace('\\', '/'), line, column));
	}

	private static void printHelp()
	{
		Console.WriteLine();
		Console.WriteLine("  Look a program up. Each reads the working folder, the library and every package the");
		Console.WriteLine("  folder's `.ini` files name, and resolves their structure. Nothing is built.");
		Console.WriteLine();
		Console.WriteLine("   $ ez find <name>..      -- Where a name is defined in the working folder.");
		Console.WriteLine("   $ ez search <name>..    -- Where a name is defined in the program and its libraries,");
		Console.WriteLine("                              the place the program most likely means first.");
		Console.WriteLine("   $ ez describe <path>..  -- A module, type or node (`Rain.GUI`, `Scene`) and all it holds.");
		Console.WriteLine("   $ ez define <File> <line> <column>  -- What the name at that place resolved to.");
		Console.WriteLine("                              Resolves statements too. -noSearchFallback, -noBuildSteps.");
		Console.WriteLine("   $ ez errors <File>      -- The errors of the program the file belongs to. -noBuildSteps.");
		Console.WriteLine();
		Console.WriteLine("  `describe` and `define` print one record a line, with tabs between the fields");
		Console.WriteLine("  kind, name, owner, category, type, type category, base, traits, file, line, column.");
		Console.WriteLine();
		Console.WriteLine("  For `find`, `search` and `describe` every word is a name or a path, and none is an option.");
		Console.WriteLine("  Exits with 1 when a word is no name or has no definition.");
		Console.WriteLine();
	}
}
