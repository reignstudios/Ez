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
		Console.WriteLine("   -O4        Compile with -O3 optimization and -ffast-math.");
		Console.WriteLine("   -Of        Compile with -Ofast optimization.");
		Console.WriteLine("   -On        Compile for native arcitecture -- TODO!");
		Console.WriteLine("   -Ob        Compile for native benchmarking -- TODO!");
		Console.WriteLine();
		Console.WriteLine("   -run       Run program after.");
		Console.WriteLine("   -single    Build without multi-threading.");
		Console.WriteLine();
		Console.WriteLine("  Debugging:");
		Console.WriteLine("   -parse     Parse ONLY (no symbol resolve).");
		Console.WriteLine("   -check     Check ONLY (no write or build).");
		Console.WriteLine();
		Console.WriteLine("   -noWrite   Do NOT write output files.");
		Console.WriteLine("   -noBuild   Do NOT build output files.");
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
		bool useParallel = true;

		var runProgram = false;

		var cStandard = CStandard.Default;
		var buildMode = BuildMode.Default;

		// Parse arguments for language, main, etc..
		foreach (var arg in args)
		{
			switch (arg)
			{
				case "-C": mainModuleLang = Compiler.Language.C; break;
				case "-Ez": mainModuleLang = Compiler.Language.Ez; break;

				case "-c90": cStandard = CStandard.C90; break;
				case "-c99": cStandard = CStandard.C99; break;
				case "-c11": cStandard = CStandard.C11; break;
				case "-c17": cStandard = CStandard.C17; break;
				case "-c23": cStandard = CStandard.C23; break;

				case "-O0": buildMode = BuildMode.O0; break;
				case "-O1": buildMode = BuildMode.O1; break;
				case "-O2": buildMode = BuildMode.O2; break;
				case "-O3": buildMode = BuildMode.O3; break;
				case "-O4": buildMode = BuildMode.O4; break;
				case "-Of": buildMode = BuildMode.Of; break;
				case "-On": buildMode = BuildMode.On; break;
				case "-Ob": buildMode = BuildMode.Ob; break;
				case "-Og": buildMode = BuildMode.Og; break;

				case "-run": runProgram = true; break;
				case "-single": useParallel = false; break;

				case "-parse": parseOnly = true; break;
				case "-noWrite": writeFiles = false; break;
				case "-noBuild": buildFiles = false; break;

				case "-check":
					writeFiles = false;
					buildFiles = false;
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
		if (mainModuleName == null) throw new Exception("ERROR - No main module specified.");

		// Get the working directory.
		var workingDir = Directory.GetCurrentDirectory();
		if (workingDir == null) throw new Exception("ERROR - Failed to get working directory.");

		// Get the library directory.
		var ezLibraryDir = Environment.GetEnvironmentVariable("EZLIB", EnvironmentVariableTarget.Process);
		if (ezLibraryDir == null) throw new Exception("ERROR - Failed to get Ez library directory.");

		// Print directories we're working from.
		Console.WriteLine($"Ez directory: '{ezLibraryDir}'");
		Console.WriteLine($"Working directory: '{workingDir}'");

		// Compile from current direction with main-module name.
		Compiler.setDirectory(workingDir, buildFiles);
		var libPackage = Compiler.addPackage(ezLibraryDir);
		var mainPackage = Compiler.addPackage(workingDir);

		Compiler.parse();

		if (!parseOnly)
		{
			Compiler.setupLibraryPackage(libPackage);
			Compiler.setupMainPackage(mainPackage, mainModuleName);

			Compiler.injectPreResolve();
			Compiler.resolveStructure();

			Compiler.injectPostResolve();
			Compiler.injectAllSetup();

			Compiler.resolveStatements();

			Compiler.build(mainModuleLang, cStandard, buildMode, writeFiles, buildFiles, useParallel);

			if (runProgram)
			{
				Compiler.run();
			}
		}
	}
}