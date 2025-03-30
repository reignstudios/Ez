namespace Ez;

using System;
using System.IO;
//using Ez.Compiler_OLD.Compiler;

static class Program
{
	static void printHelp()
	{
		Console.WriteLine("");
		Console.WriteLine("Ez Compiler - v0.1");
		Console.WriteLine("");
		Console.WriteLine("  Usage:");
		Console.WriteLine("   $ Ez <Backend> <Module> <Arguments>");
		Console.WriteLine("");
		Console.WriteLine("  Backends:");
		Console.WriteLine("   c          Build to C");
		Console.WriteLine("   ez         Build to Ez");
		Console.WriteLine("");
		Console.WriteLine("  Arguments:");
		Console.WriteLine("   -Run       Run after compile.");
		Console.WriteLine("   -Debug     Compile for debug.");
		Console.WriteLine("   -Publish   Compile for release.");
		Console.WriteLine("   -Optimize  Optimize build (default on publish).");
		Console.WriteLine("");
	}

	static void Main(string[] args)
	{
		// Print help if there's no arguments.
		if (args.Length == 0)
		{
			printHelp();
			return;
		}

		// Get backend from first argument.
		//int mainModuleIndex = 0;
		//var language = "c";

		//if (args.Length > 1)
		//{
		//	switch (args[0])
		//	{
		//		case "c":
		//			mainModuleIndex++;
		//			//language = "c";
		//			break;

		//		case "ez":
		//			mainModuleIndex++;
		//			language = "ez";
		//			break;
		//	}
		//}

		//// Get command-line arguments for Ez source name.
		//if (mainModuleIndex >= args.Length)
		//{
		//	Console.WriteLine("ERROR - No main module name specified.");
		//	printHelp();
		//	return;
		//}

		string? mainModuleName = null;
		var mainModuleLang = Compiler.Language.C;

		var parseOnly = false;
		bool writeFiles = true;
		bool buildFiles = true;
		bool useParallel = false;

		var buildMode = BuildMode.Default;

		// Parse arguments for language, main, etc..
		foreach (var arg in args)
		{
			switch (arg)
			{
				case "-C": mainModuleLang = Compiler.Language.C; break;
				case "-Ez": mainModuleLang = Compiler.Language.Ez; break;

				case "-O1": buildMode = BuildMode.O1; break;
				case "-O2": buildMode = BuildMode.O2; break;
				case "-O3": buildMode = BuildMode.O3; break;
				case "-Fast": buildMode = BuildMode.Fast; break;
				case "-Debug": buildMode = BuildMode.Debug; break;

				case "-NoWrite": writeFiles = false; break;
				case "-NoBuild": buildFiles = false; break;
				case "-Parallel": useParallel = true; break;

				case "-Parse":
					parseOnly = true;
					break;

				case "-Check":
					writeFiles = false;
					buildFiles = false;
					break;

				default:
					mainModuleName = arg;
					break;
			}
		}

		// Ensure we have a main module name.
		if (mainModuleName == null)
		{
			Console.WriteLine("ERROR - No main module specified.");
			return;
		}

		var workingDir = Directory.GetCurrentDirectory();
		if (workingDir == null)
		{
			Console.WriteLine("ERROR - Failed to get working directory.");
			return;
		}

		// HACK TODO: Add paths Envronment Vars and .ini Ez files.
		var ezLibraryDir = Path.Combine(workingDir, "..", "..", "Ez.Library", "NewSyntax");
		if (ezLibraryDir == null)
		{
			Console.WriteLine("ERROR - Failed to get Ez library directory.");
			return;
		}

		// Print directories we're working from.
		Console.WriteLine($"Ez directory: '{ezLibraryDir}'");
		Console.WriteLine($"Working directory: '{workingDir}'");

		// Compile from current direction with main-module name.
		Compiler.setDirectory(workingDir);
		Compiler.addPackage(ezLibraryDir);
		Compiler.addPackage(workingDir);

		//Compiler.compile();
		Compiler.parse();

		if (!parseOnly)
		{
			Compiler.findEzTypes(Compiler.packages[0]); // NOTE: Assume Ez if first package for now.
			Compiler.resolve();

			if (mainModuleName != null)
			{
				Compiler.findMain(mainModuleName);
				Compiler.build(mainModuleLang, buildMode, writeFiles, buildFiles, useParallel);
			}
		}
	}
}