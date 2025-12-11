namespace Ez;

using System;
using System.IO;
//using Ez.Compiler_OLD.Compiler;

static class Program
{
	static void printHelp()
	{
		Console.WriteLine();
		Console.WriteLine("Ez Compiler - v0.1");
		Console.WriteLine();
		Console.WriteLine("  Usage:");
		Console.WriteLine("   $ Ez <Module> [Arguments..]");
		Console.WriteLine();
		Console.WriteLine("  Backends:");
		Console.WriteLine("   -C         Build to C");
		Console.WriteLine("   -Ez        Build to Ez");
		Console.WriteLine();
		Console.WriteLine("   -GCC       Build via GCC -- TODO!");
		Console.WriteLine("   -MSVC      Build via MSVC -- TODO!");
		Console.WriteLine("   -Clang     Build via Clang -- TODO!");
		Console.WriteLine("   -LLVM      Build via LLVM -- TODO!");
		Console.WriteLine();
		Console.WriteLine("  Building:");
		Console.WriteLine("   -Og        Compile with -Og debugging.");
		Console.WriteLine("   -O0        Compile with -O0 optimization.");
		Console.WriteLine("   -O1        Compile with -O1 optimization.");
		Console.WriteLine("   -O2        Compile with -O2 optimization.");
		Console.WriteLine("   -O3        Compile with -O3 optimization.");
		Console.WriteLine("   -Of        Compile with -Ofast optimization.");
		Console.WriteLine("   -On        Compile for native arcitecture -- TODO!");
		Console.WriteLine("   -Ob        Compile for native benchmarking -- TODO!");
		Console.WriteLine();
		Console.WriteLine("   -Parallel  Compile via multi-threading.");
		Console.WriteLine("   -Run       Run program after.");
		Console.WriteLine();
		Console.WriteLine("  Debugging:");
		Console.WriteLine("   -Parse     Parse ONLY (no symbol resolve).");
		Console.WriteLine("   -Check     Check ONLY (no write or build).");
		Console.WriteLine();
		Console.WriteLine("   -NoWrite   Do NOT write output files.");
		Console.WriteLine("   -NoBuild   Do NOT build output files.");
		Console.WriteLine();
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

		var runProgram = false;

		var buildMode = BuildMode.Default;

		// Parse arguments for language, main, etc..
		foreach (var arg in args)
		{
			switch (arg)
			{
				case "-C": mainModuleLang = Compiler.Language.C; break;
				case "-Ez": mainModuleLang = Compiler.Language.Ez; break;

				case "-O0": buildMode = BuildMode.O0; break;
				case "-O1": buildMode = BuildMode.O1; break;
				case "-O2": buildMode = BuildMode.O2; break;
				case "-O3": buildMode = BuildMode.O3; break;
				case "-Of": buildMode = BuildMode.Of; break;

				//cast "-Native": buildMode = BuildMode.Native; break;
				case "-Debug": buildMode = BuildMode.Og; break;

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

				case "-Run":
					runProgram = true;
					break;

				default:
					switch (arg[0])
					{
						case 'A':
						case 'B':
						case 'C':
						case 'D':
						case 'E':
						case 'F':
						case 'G':
						case 'H':
						case 'I':
						case 'J':
						case 'K':
						case 'L':
						case 'M':
						case 'N':
						case 'O':
						case 'P':
						case 'Q':
						case 'R':
						case 'S':
						case 'T':
						case 'U':
						case 'V':
						case 'W':
						case 'X':
						case 'Y':
						case 'Z':
							mainModuleName = arg;
							break;

						default:
							throw new Exception($"Invalid Argument `{arg}`");
					}
					break;
			}
		}

		// Ensure we have a main module name.
		if (mainModuleName == null)
		{
			throw new Exception("ERROR - No main module specified.");
		}

		var workingDir = Directory.GetCurrentDirectory();
		if (workingDir == null)
		{
			throw new Exception("ERROR - Failed to get working directory.");
		}

		// HACK TODO: Add paths Envronment Vars and .ini Ez files.
		//var ezLibraryDir = Path.Combine(workingDir, "..", "..", "Ez.Library");
		var ezLibraryDir = Environment.GetEnvironmentVariable("EZLIB", EnvironmentVariableTarget.User);
		if (ezLibraryDir == null)
		{
			throw new Exception("ERROR - Failed to get Ez library directory.");
		}

		// Print directories we're working from.
		Console.WriteLine($"Ez directory: '{ezLibraryDir}'");
		Console.WriteLine($"Working directory: '{workingDir}'");

		// Compile from current direction with main-module name.
		Compiler.setDirectory(workingDir, buildFiles);
		Compiler.addPackage(ezLibraryDir);
		Compiler.addPackage(workingDir);

		//Compiler.compile();
		Compiler.parse();

		if (!parseOnly)
		{
			Compiler.findEzTypes(Compiler.packages[0]); // NOTE: Assume Ez if first package for now.
			Compiler.findMain(mainModuleName);

			Compiler.resolveStructure();
			Compiler.resolveStatements();

			Compiler.build(mainModuleLang, buildMode, writeFiles, buildFiles, useParallel);

			if (runProgram)
			{
				Compiler.run();
			}
		}
	}
}