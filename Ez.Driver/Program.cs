namespace Ez;

using System;
using System.Diagnostics;
using System.IO;
using System.Xml.Linq;

static class Program
{
	enum Command
	{
		//Help,
		Build,
		Run,
		Test,
		Parse,
		Check,
		Write,
	}

	static void printHelpBasic()
	{
		Console.WriteLine();
		Console.WriteLine("Ez Compiler - v0.1");
		Console.WriteLine();
		Console.WriteLine("  Usage:");
		Console.WriteLine("   $ ez <command>");
		Console.WriteLine("   $ ez <command> <Module>? <argument>..");
		Console.WriteLine();
		Console.WriteLine("  Commands:");
		Console.WriteLine("   help   -- Print help.");
		Console.WriteLine("   build  -- Build program.");
		Console.WriteLine("   run    -- Build program and run it.");
		Console.WriteLine("   test   -- Build program and run catching failure.");
		Console.WriteLine("   parse  -- Parse ONLY (no symbol resolve).");
		Console.WriteLine("   check  -- Check ONLY (no write or build).");
		Console.WriteLine("   write  -- Write ONLY (no build or link).");
		Console.WriteLine("   guide  -- Print where a term is documented: `ez guide struct` (`ez guide` lists the terms).");
		Console.WriteLine("   find   -- Print where a name is defined in this folder: `ez find Whatever`.");
		Console.WriteLine("   search -- Print where a name is defined in the program and its libraries: `ez search Whatever`.");
		Console.WriteLine("   describe -- Print what a module, type or node holds, as records: `ez describe Rain.GUI`.");
		Console.WriteLine("   init   -- Write AGENTS.md: how an agent uses `ez guide`.");
		Console.WriteLine();
		Console.WriteLine("   -fast   -- Compile with domain optimization.");
		Console.WriteLine("   -safe   -- Compile with sanity checking.");
		Console.WriteLine("   -debug  -- Compile with debugging.");
		Console.WriteLine("   -records -- Print nothing but the error, as one record with its file, line and column.");
		Console.WriteLine();
	}

	static void printHelpAdvanced()
	{
		printHelpBasic();
		Console.WriteLine();
		Console.WriteLine("  ---");
		Console.WriteLine();
		Console.WriteLine("  Backend:");
		Console.WriteLine("   -C      -- Build to C");
		Console.WriteLine("   -Ez     -- Build to Ez");
		Console.WriteLine("   -GLSL   -- Build to GLSL (planned)");
		Console.WriteLine("   -HLSL   -- Build to HLSL (planned)");
		Console.WriteLine("   -LLVM   -- Build via LLVM (planned)");
		Console.WriteLine();
		Console.WriteLine("   -GCC    -- Build via GCC");
		Console.WriteLine("   -MSVC   -- Build via MSVC");
		Console.WriteLine("   -Clang  -- Build via Clang");
		Console.WriteLine();
		Console.WriteLine("   -O0     -- Compile with -O0 optimization.");
		Console.WriteLine("   -O1     -- Compile with -O1 optimization.");
		Console.WriteLine("   -O2     -- Compile with -O2 optimization.");
		Console.WriteLine("   -O3     -- Compile with -O3 optimization.");
		Console.WriteLine("   -Ofast  -- Compile with -Ofast optimization.");
		Console.WriteLine("   -fast   -- -O3 and an inline limit of 4000. A level given beside it is used in place of -O3.");
		Console.WriteLine();
		Console.WriteLine("  Building:");
		Console.WriteLine("   -single  -- Build single-threaded.");
		Console.WriteLine("   -rebuild -- Recompile all C modules.");
		Console.WriteLine("   -reparse -- Load every module of every package, not only those the entry module reaches.");
		Console.WriteLine("               (`test`, `check` and `parse` always do.)");
		Console.WriteLine("   -flowStats -- Print what the check of weak references costs.");
		Console.WriteLine("   -allocC  -- Use C allocator (malloc/free).");
		Console.WriteLine("   -allocEz -- Use Ez allocators (default).");
		Console.WriteLine();
		Console.WriteLine("   -target NAME -- Build for a system and an architecture, as in Linux.X64 (default: this machine).");
		Console.WriteLine("                   Systems: Windows, Linux, MacOS. Architectures: X64, X86, ARM64, ARM32, RV64, RV32.");
		Console.WriteLine("                   For another machine the C is written and not compiled.");
		Console.WriteLine("   -use NAME    -- Turn on an option that a configuration file declares (`Options = NAME` in `[Ez]`).");
		Console.WriteLine();
		Console.WriteLine("   -build PATH -- Place the executable in PATH (default: bin).");
		Console.WriteLine("   -cache PATH -- Use PATH as the cache directory (default: cache, inside the build directory).");
		Console.WriteLine();
		Console.WriteLine("  Strict rules, for the modules of the program that set none (`Strict`, `Relax` in `[Ez]`):");
		Console.WriteLine("   -strictText -- No automatic copy of a `Text`: `copy` is written.");
		Console.WriteLine("   -strictCopy -- No automatic copy of any `@autoCopy` type, `Text` included.");
		Console.WriteLine("   -strictMove -- No implied `take`: `take` is written.");
		Console.WriteLine("   -strict     -- All three.");
		Console.WriteLine("   -relax, -relaxText, -relaxCopy, -relaxMove -- The opposite, for an argument before it.");
		Console.WriteLine();
		Console.WriteLine("  Compiler development:");
		Console.WriteLine("   $ ez suite <Test>..  -- Run the tests of the Ez repository (`ez suite -help`).");
		Console.WriteLine();
	}

	static void Main(string[] args)
	{
		// An unhandled exception goes through the slow runtime crash path; report it directly instead.
		// `-records`: nothing is printed but the error, as one record (`ez guide describe`).
		records = Array.IndexOf(args, "-records") >= 0 && args.Length > 0 && args[0] != "find" && args[0] != "search" && args[0] != "describe" && args[0] != "define" && args[0] != "errors";
		var output = Console.Out;
		if (records) Console.SetOut(TextWriter.Null);
		try
		{
			run(args);
		}
		catch (Compiler.Error error) when (records)
		{
			Console.SetOut(output);
			Find.printRecord(NameIndex.errorOf(error));
			Environment.ExitCode = 1;
		}
		catch (Exception error)
		{
			if (records)
			{
				Console.SetOut(output);
				Find.printRecord(new NameIndex.Place { kind = "Error", name = error.Message.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ') });
			}
			else Console.Error.WriteLine($"Unhandled exception. {error}");
			Environment.ExitCode = 1;
		}
	}

	static bool records;

	static void run(string[] args)
	{
		// Print error if no arguments.
		if (args.Length < 1)
		{
			printHelpBasic();
			return;
		}

		// Parse command (required).
		var command = Command.Build;
		switch (args[0])
		{
			case "build": command = Command.Build; break;
			case "run": command = Command.Run; break;
			case "test": command = Command.Test; break;
			case "parse": command = Command.Parse; break;
			case "check": command = Command.Check; break;
			case "write": command = Command.Write; break;

			case "suite": // Compiler development: runs the tests of the repository.
				Environment.ExitCode = Suite.run(args);
				return;

			case "guide": // Where a term is explained, specified and handled: needs no program and no library.
				Environment.ExitCode = Guide.run(args);
				return;

			case "find": // Where a name is defined in the working folder.
			case "search": // Where a name is defined in the program and the packages it loads.
			case "describe": // What a module, type or node holds, as records for a program to read.
			case "define": // What the name at a position of a file resolved to, as records.
			case "errors": // The errors of the program a file belongs to, as records.
				Environment.ExitCode = Find.run(args);
				return;

			case "init": // Writes the `AGENTS.md` that tells an agent to use `ez guide`.
				Environment.ExitCode = Init.run(args);
				return;

			case "selftest": // Compiler development: checks the IR printers on hand-built IR.
				IrSelfTest.write(Console.Out, args.Length > 1 && args[1] == "-C");
				return;

			case "-h":
			case "-help":
			case "help":
				printHelpAdvanced();
				return;
			default:
				printHelpBasic();
				return;
		}

		// Parse arguments for language, main, etc..
		string? mainModuleName = null;
		var mainModuleLang = Compiler.Language.C;

		var rebuild = false;
		var reparse = false;
		bool useParallel = true;

		var cStandard = CStandard.Default;
		var allocator = FixedAllocator.Ez;
		var cCompiler = CCompiler.GCC;
		var buildMode = BuildMode.Default;
		Builder_C_CC.fast = false;
		string? buildDirectory = null;
		string? cacheDirectory = null;
		string? targetName = null;

		for (var i = 1; i < args.Length; ++i)
		{
			var arg = args[i];
			switch (arg)
			{
				case "-records": break; // Read in `Main`.
				case "-rebuild": rebuild = true; break;
				case "-reparse": reparse = true; break;
				case "-single": useParallel = false; break;
				case "-flowStats": TakeAction.reportStats = true; break;
				//case "-noWrite": writeFiles = false; break;
				//case "-noBuild": buildFiles = false; break;

				case "-C": mainModuleLang = Compiler.Language.C; break;
				case "-Ez": mainModuleLang = Compiler.Language.Ez; break;

				case "-GCC": cCompiler = CCompiler.GCC; break;
				case "-Clang": cCompiler = CCompiler.Clang; break;
				case "-MSVC": cCompiler = CCompiler.MSVC; break;

				case "-C90": cStandard = CStandard.C90; break;
				case "-C99": cStandard = CStandard.C99; break;
				case "-C11": cStandard = CStandard.C11; break;
				case "-C17": cStandard = CStandard.C17; break;
				case "-C23": cStandard = CStandard.C23; break;

				case "-fast": Builder_C_CC.fast = true; break;
				case "-safe": buildMode = BuildMode.safe; break;
				case "-debug": buildMode = BuildMode.debug; break;
				case "-O0": buildMode = BuildMode.O0; break;
				case "-O1": buildMode = BuildMode.O1; break;
				case "-O2": buildMode = BuildMode.O2; break;
				case "-O3": buildMode = BuildMode.O3; break;
				case "-Ofast": buildMode = BuildMode.fast; break;

				case "-allocC": allocator = FixedAllocator.C; break;
				case "-allocEz": allocator = FixedAllocator.Ez; break;
				case "-build":
					if (i + 1 >= args.Length || string.IsNullOrWhiteSpace(args[i + 1]) || args[i + 1].StartsWith('-'))
						throw new Exception("-build requires an output directory.");
					buildDirectory = args[++i];
					break;

				case "-target":
					if (i + 1 >= args.Length || string.IsNullOrWhiteSpace(args[i + 1]) || args[i + 1].StartsWith('-'))
						throw new Exception("-target requires a system and an architecture, as in `Linux.X64`.");
					targetName = args[++i];
					break;

				case "-use":
					if (i + 1 >= args.Length || string.IsNullOrWhiteSpace(args[i + 1]) || args[i + 1].StartsWith('-'))
						throw new Exception("-use requires the name of an option.");
					Target.enable(args[++i]);
					break;

				case "-cache":
					if (i + 1 >= args.Length || string.IsNullOrWhiteSpace(args[i + 1]) || args[i + 1].StartsWith('-'))
						throw new Exception("-cache requires a cache parent directory.");
					cacheDirectory = args[++i];
					break;

				default:
					if (Strict.tryArgument(arg)) break; // `-strict`, `-strictText`, `-relaxMove` and the like.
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

		// `-fast` is `-O3` and the small settings of `Builder_C_CC.fast`. A level given beside it is the level used.
		if (Builder_C_CC.fast && buildMode == BuildMode.Default) buildMode = BuildMode.O3;

		//var parseOnly = false;
		bool writeFiles = true;
		bool buildFiles = true;
		var runProgram = false;
		var testProgram = false;

		switch (command)
		{
			//case Command.Build: break;
			case Command.Run: runProgram = true; break;
			// `test`, `check` and `parse` cover the whole folder: a file nothing reaches is checked too.
			case Command.Test:
				testProgram = true;
				reparse = true;
				break;
			case Command.Parse: reparse = true; break;
			case Command.Write: buildFiles = false; break;
			case Command.Check:
				writeFiles = false;
				buildFiles = false;
				reparse = true;
				break;
		}

		// The target decides which sections of the configuration files apply, so it is set before any is read.
		if (targetName != null) Target.set(targetName);
		Target.setCompiler(cCompiler);
		if (!Target.isHost && buildFiles)
		{
			// No cross compiler is set up: the C is written for the target and compiled there.
			Console.WriteLine($"Target {Target.name} is not this machine: the C is written and not compiled.");
			buildFiles = false;
			runProgram = false;
			testProgram = false;
		}

		// Get the working directory.
		var workingDir = Directory.GetCurrentDirectory();
		if (workingDir == null) throw new Exception("ERROR - Failed to get working directory.");

		// Get the library directory.
		var ezLibraryDir = Environment.GetEnvironmentVariable("EZLIB", EnvironmentVariableTarget.Process);
		if (ezLibraryDir == null) throw new Exception("ERROR - Failed to get Ez library directory.");

		Target.loadProfile(ezLibraryDir);

		var timer = Stopwatch.StartNew();
		timeStart(timer);

		//// Print directories we're working from.
		//Console.WriteLine($"Ez directory: '{ezLibraryDir}'");
		//Console.WriteLine($"Working directory: '{workingDir}'");

		// A command of the folder that writes sources runs before any source is read.
		BuildCommands.run(workingDir, BuildCommands.beforeKey, records);

		// Compile from current direction with main-module name.
		Compiler.setDirectory(workingDir);
		var libPackage = Compiler.addPackage(ezLibraryDir);
		var mainPackage = Compiler.addPackage(workingDir);

		timePass("├ #", "Parse syntax.", () => { mainModuleName = Compiler.parse(libPackage, mainPackage, mainModuleName, reparse, buildDirectory, cacheDirectory); });

		if (command == Command.Parse)
		{
			timeStop(timer);
		}
		else
		{
			Compiler.setupLibraryPackage(libPackage);
			Compiler.setupMainPackage(mainPackage, mainModuleName, buildDirectory, cacheDirectory);
			if (writeFiles) Compiler.saveModuleTree(); // `check` writes nothing.

			timeParse();

			Compiler.build(mainModuleLang, cStandard, buildMode, writeFiles, buildFiles, useParallel, rebuild, allocator, cCompiler);

			if (buildFiles) BuildCommands.run(workingDir, BuildCommands.afterKey);

			timeStop(timer);

			if (runProgram || testProgram)
			{
				Environment.ExitCode = Compiler.run(testProgram);
			}
		}
	}

	static void timeStart(Stopwatch timer)
	{
		Console.WriteLine("╔═════════════════════╗");
		Console.WriteLine("║    .: PROJECT :.    ║");
		Console.WriteLine("║─┬───────────────────╜");
		//timer.Restart();
	}

	static void timeStop(Stopwatch timer)
	{
		Console.WriteLine("╟─────────────────────╖");
		Console.WriteLine(FormattableString.Invariant($"║ Completed in {timer.Elapsed.TotalSeconds:F3}s ║"));
		Console.WriteLine("╚═════════════════════╝");
	}

	static void timeParse()
	{
		var timer = Stopwatch.StartNew();

		timePass("├ #", "Inject structure.", Compiler.injectPreResolve);
		timePass("├ #", "Resolve structure.", Compiler.resolveStructure);
		timePass("├ #", "Inject statements", Compiler.injectPostResolve);
		timePass("├ #", "Inject all actions.", Compiler.injectAllSetup);
		timePass("├ #", "Resolve statements.", Compiler.resolveStatements);
		
		Console.WriteLine(FormattableString.Invariant($"║ └ # {timer.Elapsed.TotalSeconds:F3}s - Resolve total."));
	}

	static void timePass(string step, string section, Action pass)
	{
		var timer = Stopwatch.StartNew();
		
		pass();
		
		//Console.WriteLine();
		Console.WriteLine(FormattableString.Invariant($"║ {step} {timer.Elapsed.TotalSeconds:F3}s - {section}"));
	}
}
