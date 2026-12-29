namespace Ez;

using System;
using System.IO;

// `ez search <name>..`: prints where each name is defined in the program of the working folder and in every
// package it loads, the library included.
//
// The packages are read as `ez check` reads them and their structure is resolved (`NameIndex.loadResolved`);
// statements are not. Every word after `search` is a name and none is an option, as with `ez find`.
static class Search
{
	internal static int run(string[] args)
	{
		if (args.Length < 2)
		{
			printHelp();
			return 0;
		}

		var library = Environment.GetEnvironmentVariable("EZLIB");
		if (string.IsNullOrEmpty(library)) throw new Exception("ERROR - Failed to get Ez library directory.");
		Target.loadProfile(library);

		var problem = NameIndex.loadResolved(library, Directory.GetCurrentDirectory());
		var result = Find.print("[Search]", args);

		// The structure was not resolved to its end: a name may be missing.
		if (problem != null)
		{
			Console.WriteLine();
			Console.WriteLine($"Stopped = {Find.oneLine(problem)}");
		}
		return result;
	}

	private static void printHelp()
	{
		Console.WriteLine();
		Console.WriteLine("  Prints where a name is defined in the program of the working folder and in every package");
		Console.WriteLine("  it loads, the library included: the file and the line.");
		Console.WriteLine();
		Console.WriteLine("   $ ez search <name>..  -- Every word is a name, and none is an option.");
		Console.WriteLine();
		Console.WriteLine("  The packages are read as `ez check` reads them and their structure is resolved.");
		Console.WriteLine("  The places the files of the program name most come first.");
		Console.WriteLine("  Prints `Not Found` or `Invalid Name` and exits with 1 when a name has no place.");
		Console.WriteLine();
	}
}
