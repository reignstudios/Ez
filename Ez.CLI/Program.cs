namespace Ez;

using System;
using System.Diagnostics;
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
		Console.WriteLine("   $ ez <Module> [Arguments..]");
		Console.WriteLine();
		Console.WriteLine("  Output:");
		Console.WriteLine("   -C      -- Build to C");
		Console.WriteLine("   -Ez     -- Build to Ez");
		Console.WriteLine();
		Console.WriteLine("  Compilers:");
		Console.WriteLine("   -GCC    -- Build via GCC");
		Console.WriteLine("   -MSVC   -- Build via MSVC");
		Console.WriteLine("   -Clang  -- Build via Clang");
		Console.WriteLine("   -LLVM   -- Build via LLVM");
		Console.WriteLine();
		Console.WriteLine("  Build Params:");
		Console.WriteLine("   -O0     -- Compile with -O0 optimization.");
		Console.WriteLine("   -O1     -- Compile with -O1 optimization.");
		Console.WriteLine("   -O2     -- Compile with -O2 optimization.");
		Console.WriteLine("   -O3     -- Compile with -O3 optimization.");
		Console.WriteLine("   -fast   -- Compile with -Ofast optimization.");
		Console.WriteLine("   -safe   -- Compile for sanity checking.");
		Console.WriteLine("   -debug  -- Compile for debugging.");
		Console.WriteLine();
		Console.WriteLine("   -run    -- Run program with normal console IO.");
		Console.WriteLine("   -test   -- Run program and treat stderr or a nonzero exit code as a test failure.");
		Console.WriteLine("   -single -- Build without multi-threading.");
		Console.WriteLine();
		Console.WriteLine("  Build Params:");
		Console.WriteLine("   -allocC  -- Use C allocator (malloc/free).");
		Console.WriteLine("   -allocEz -- Use Ez allocators (default).");
		Console.WriteLine();
		Console.WriteLine("  Build Commands:");
		Console.WriteLine("   -parse   -- Parse ONLY (no symbol resolve).");
		Console.WriteLine("   -check   -- Check ONLY (no write or build).");
		Console.WriteLine("   -noWrite -- Do NOT write output files.");
		Console.WriteLine("   -noBuild -- Do NOT build output files.");
		Console.WriteLine();
		Console.WriteLine("   -build PATH -- Place the executable in PATH.");
		Console.WriteLine("   -cache PATH -- Place the .ez cache directory inside PATH.");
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
		var testProgram = false;

		var cStandard = CStandard.Default;
		var allocator = FixedAllocator.Ez;
		var cCompiler = CCompiler.GCC;
		var buildMode = BuildMode.Default;
		string? buildDirectory = null;
		string? cacheDirectory = null;

		// Parse arguments for language, main, etc..
		for (var i = 0; i < args.Length; ++i)
		{
			var arg = args[i];
			switch (arg)
			{
				case "-C": mainModuleLang = Compiler.Language.C; break;
				case "-Ez": mainModuleLang = Compiler.Language.Ez; break;

				case "-C90": cStandard = CStandard.C90; break;
				case "-C99": cStandard = CStandard.C99; break;
				case "-C11": cStandard = CStandard.C11; break;
				case "-C17": cStandard = CStandard.C17; break;
				case "-C23": cStandard = CStandard.C23; break;
				
				case "-GCC": cCompiler = CCompiler.GCC; break;
				case "-Clang": cCompiler = CCompiler.Clang; break;
				case "-MSVC": cCompiler = CCompiler.MSVC; break;

				case "-O0": buildMode = BuildMode.O0; break;
				case "-O1": buildMode = BuildMode.O1; break;
				case "-O2": buildMode = BuildMode.O2; break;
				case "-O3": buildMode = BuildMode.O3; break;
				case "-fast": buildMode = BuildMode.fast; break;
				case "-safe": buildMode = BuildMode.safe; break;
				case "-debug": buildMode = BuildMode.debug; break;

				case "-run": runProgram = true; break;
				case "-test": testProgram = true; break;
				case "-single": useParallel = false; break;

				case "-allocC": allocator = FixedAllocator.C; break;
				case "-allocEz": allocator = FixedAllocator.Ez; break;

				case "-build":
					if (i + 1 >= args.Length || string.IsNullOrWhiteSpace(args[i + 1]) || args[i + 1].StartsWith('-'))
						throw new Exception("-build requires an output directory.");
					buildDirectory = args[++i];
					break;

				case "-cache":
					if (i + 1 >= args.Length || string.IsNullOrWhiteSpace(args[i + 1]) || args[i + 1].StartsWith('-'))
						throw new Exception("-cache requires a cache parent directory.");
					cacheDirectory = args[++i];
					break;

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
		Compiler.setDirectory(workingDir);
		var libPackage = Compiler.addPackage(ezLibraryDir);
		var mainPackage = Compiler.addPackage(workingDir);

		timePass("Parsing", Compiler.parse);

		if (!parseOnly)
		{
			Compiler.setupLibraryPackage(libPackage);
			Compiler.setupMainPackage(mainPackage, mainModuleName, buildDirectory, cacheDirectory);

			Compiler.setTargetCompiler(cCompiler);
			timePass("Pre-resolve injection", Compiler.injectPreResolve);
			timePass("Structure resolution", Compiler.resolveStructure);

			timePass("Post-resolve injection", Compiler.injectPostResolve);
			timePass("All-setup injection", Compiler.injectAllSetup);

			timePass("Statement resolution", Compiler.resolveStatements);

			Compiler.build(mainModuleLang, cStandard, buildMode, writeFiles, buildFiles, useParallel, allocator, cCompiler);

			if (runProgram || testProgram)
			{
				Environment.ExitCode = Compiler.run(testProgram);
			}
		}
	}

	static void timePass(string name, Action pass)
	{
		var timer = Stopwatch.StartNew();
		pass();
		Console.WriteLine(FormattableString.Invariant($"- {name} completed in {timer.Elapsed.TotalSeconds:F2}s"));
	}
}
