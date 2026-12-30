namespace Ez;

using System;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;

public enum FixedAllocator
{
	Ez, C
}

public enum CCompiler
{
	GCC, Clang, MSVC
}

public enum CStandard
{
	Default,
	C90, C99, C11, C17, C23
}

public enum BuildMode
{
	Default,
	O0, O1, O2, O3,
	fast,
	safe,
	debug,
}

public enum ArchMode
{
	Default,
	Native,
	MMX,
	SSE2,
	AVX,
	AVX2,
	AVX512,
}

public static class Builder_C_CC
{
	private static readonly object ConsoleLock = new object();

	private static readonly string commonArgs = "";

	// `[C]` `InlineLimit` of the entry module: the size up to which the C compiler inlines a function. 0 leaves its own limit.
	internal static int inlineLimit;

	// `-fast`: the small settings for speed that change nothing in what a program computes. Today that is one,
	// an inline limit of `fastInlineLimit` where no configuration file gives one. The level is chosen by the driver.
	public static bool fast;
	internal const int fastInlineLimit = 4000;

	private static readonly string C90Arg = "-std=c90 -pedantic";
	private static readonly string C99Arg = "-std=c99 -pedantic";
	private static readonly string C11Arg = "-std=c11 -pedantic";
	private static readonly string C17Arg = "-std=c17 -pedantic";
	private static readonly string C23Arg = "-std=c23 -pedantic";

	private static readonly string O0Args     = " -s -flto -O0";
	private static readonly string O1Args     = " -s -flto -O1";
	private static readonly string O2Args     = " -s -flto -O2";
	private static readonly string O3Args     = " -s -flto -O3";
	private static readonly string fastArgs   = " -s -flto -Ofast"; // -fno-stack-protector
	private static readonly string safeArgs   = " -fno-strict-aliasing";
	private static readonly string debugArgs  = " -Og";

	//private static readonly string noExceptArgs  = " -fomit-frame-pointer -fno-exceptions -fno-unwind-tables -fno-asynchronous-unwind-tables";

	private static readonly string Native   = " -march=native";
	private static readonly string MMX      = " -mmmx";
	private static readonly string SSE2     = " -msse2";
	private static readonly string AVX      = " -mavx";
	private static readonly string AVX2     = " -mavx2";
	private static readonly string AVX512   = " -mavx512";
	private static readonly string AVX512f  = " -mavx512f";
	private static readonly string AVX512bw = " -mavx512bw";

	// NOTE - Look into the follow GCC args for Fast mode:
	// -fno-stack-protector
	// -faggressive-loop-optimizations
	// -fno-allow-store-data-races
	// -favoid-store-forwarding
	// -fno-protect-parens
	// -fearly-inlining
	// -fmodulo-sched
	// -fmodulo-sched-allow-regmoves
	// -march=native

	// -ffast-math
	// ├── -fno-math-errno
	// ├── -funsafe-math-optimizations
	// │   ├── -fno-signed-zeros        ← No -0.0 floats.
	// │   ├── -fno-trapping-math
	// │   ├── -fassociative-math
	// │   └── -freciprocal-math
	// ├── -ffinite-math-only           ← No NaN floats.
	// ├── -fno-rounding-math
	// ├── -fno-signaling-nans
	// ├── -fcx-limited-range
	// └── -fexcess-precision=fast

	// NOTE - These will allow GCC to strip more used things away:
	// -ffunction-sections -fdata-sections -Wl,--gc-sections

	// NOTE: -Ofast enables `-ffast-math` but also enables `-fno-protect-parens` which allows re-ordering of floating-pointer parenthesis!
	// This effectively means that many programs wont run correctly with `-Ofast` but we can probably get the benefits of it with just:
	// 
	// -O3 -ffast-math -fallow-store-data-races
	// 

	private static string getStdCArgument(CStandard cstd)
	{
		switch (cstd)
		{
			case CStandard.C90: return C90Arg;
			case CStandard.C99: return C99Arg;
			case CStandard.C11: return C11Arg;
			case CStandard.C17: return C17Arg;
			case CStandard.C23: return C23Arg;
			default: return C99Arg; // Default to C99
		}
	}

	private static string getBuildArguments(BuildMode mode)
	{
		switch (mode)
		{
			case BuildMode.O0:    return O0Args;
			case BuildMode.O1:    return O1Args;
			case BuildMode.O2:    return O2Args;
			case BuildMode.O3:    return O3Args;
			case BuildMode.fast:  return fastArgs;
			case BuildMode.safe:  return safeArgs;
			case BuildMode.debug: return debugArgs;
			default: return "";
		}
	}

	private static string getBuildConfigArguments(Module module, bool msvc)
	{
		if (module.configFiles == null) return "";

		var configArgs = "";

		foreach (var configFile in module.configFiles)
		{
			var moduleCIncludeExtras = configFile.getValueList("C", "IncludeExtras");
			if (moduleCIncludeExtras != null)
			{
				foreach (var includeExtra in moduleCIncludeExtras)
				{
					configArgs += $" {includeExtra}";
				}
			}
		}

		foreach (var configFile in module.configFiles)
		{
			var moduleCIncludePaths = configFile.getValueList("C", "IncludePaths");
			if (moduleCIncludePaths != null)
			{
				foreach (var includePath in moduleCIncludePaths)
				{
					configArgs += $" {(msvc ? "/I" : "-I")}\"{configFile.resolvePath(includePath)}\"";
				}
			}
		}

		return configArgs;
	}

	private static string getLinkConfigArguments(List<Module> modules, bool msvc)
	{
		var configArgs = "";

		foreach (var module in modules)
		{
			if (module.configFiles == null) continue;

			foreach (var configFile in module.configFiles)
			{
				var moduleCLibraryExtras = configFile.getValueList("C", "LibraryExtras");
				if (moduleCLibraryExtras != null)
				{
					foreach (var libraryExtra in moduleCLibraryExtras)
					{
						configArgs += $" {libraryExtra}";
					}
				}
			}

			foreach (var configFile in module.configFiles)
			{
				var moduleCLibraryPaths = configFile.getValueList("C", "LibraryPaths");
				if (moduleCLibraryPaths != null)
				{
					foreach (var libraryPath in moduleCLibraryPaths)
					{
						configArgs += $" {(msvc ? "/LIBPATH:" : "-L")}\"{configFile.resolvePath(libraryPath)}\"";
					}
				}
			}

			foreach (var configFile in module.configFiles)
			{
				var moduleCLibraryNames = configFile.getValueList("C", "LibraryNames");
				if (moduleCLibraryNames != null)
				{
					foreach (var libraryName in moduleCLibraryNames)
					{
						configArgs += msvc ? $" \"{libraryName}.lib\"" : $" -l{libraryName}";
					}
				}
			}
		}

		return configArgs;
	}

	private static string executableName(CCompiler compiler) => compiler switch
	{
		CCompiler.Clang => "clang",
		CCompiler.MSVC => "cl",
		_ => "gcc"
	};

	private static void run(string target, string arguments, CCompiler compiler)
	{
		var executable = executableName(compiler);

		using var process = new Process
		{
			StartInfo = new ProcessStartInfo
			{
				FileName = executable,
				Arguments = arguments,
				UseShellExecute = false,
				RedirectStandardOutput = true,
				RedirectStandardError = true,
				CreateNoWindow = true
			}
		};
		
		void writeOutput(object sender, DataReceivedEventArgs e)
		{
			if (e.Data != null) lock (ConsoleLock) Console.WriteLine(e.Data);
		}
		
		process.OutputDataReceived += writeOutput;
		process.ErrorDataReceived += writeOutput;
		
		try { process.Start(); }
		catch (System.ComponentModel.Win32Exception ex)
		{
			throw new Compiler.Error($"{compiler} - Could not start '{executable}': {ex.Message}");
		}
		
		process.BeginOutputReadLine();
		process.BeginErrorReadLine();
		process.WaitForExit();
		
		if (process.ExitCode != 0) throw new Compiler.Error($"{compiler} - FAILURE: {target}");
	}

	private static void log(string target, bool cached)
	{
		var cachedToken = cached ? "╟─:" : "╠═>";
		lock (ConsoleLock)
		{
			Console.Write($"║ {cachedToken} {target}");
			Console.WriteLine();
		}
	}

	internal static ModuleBuild planModule(string cachePath, Module module, CStandard cstd, BuildMode mode, string runtimePath, FixedAllocator allocator, CCompiler compiler, BuildPlan plan)
	{
		var isMSVC = (compiler == CCompiler.MSVC);
		var source = Builder_C.pathToSource(cachePath, module);
		var output = Builder_C.pathToObject(cachePath, module, compiler);
		var define = (allocator == FixedAllocator.C) ? (isMSVC ? " /DEZ_FIXED_USE_MALLOC" : " -DEZ_FIXED_USE_MALLOC") : "";
		var config = getBuildConfigArguments(module, isMSVC);
		var platform = OperatingSystem.IsLinux() ? " -D_DEFAULT_SOURCE" : "";
		var arguments = isMSVC
			? $"{Builder_C_MSVC.compileOptions(cstd, mode)} /I\"{runtimePath}\"{define}{config} /c \"{source}\" /Fo\"{output}\""
			: $"\"{source}\" {getStdCArgument(cstd)}{getDriverOptions(mode, compiler, false)}{config}{commonArgs} -I \"{runtimePath}\"{define}{platform} -c -o \"{output}\"";
		
		var key = module.textPath();
		var command = BuildPlan.command(executableName(compiler), arguments);
		if (module.entryPoint != null) command += ",entry";
		
		var sourceTime = File.GetLastWriteTimeUtc(source);
		var objectTime = File.GetLastWriteTimeUtc(output);
		var cached = File.Exists(source) && File.Exists(output) && plan.matches(key, command, output) &&
			sourceTime > module.latestSourceWriteUtc && objectTime > module.latestSourceWriteUtc &&
			objectTime >= sourceTime && objectTime >= File.GetLastWriteTimeUtc(Path.Combine(runtimePath, "Ez.h"));
		
		var build = new ModuleBuild(key, command, source, output, arguments, cached);
		if (cached) build.objectStamp = BuildPlan.objectStamp(objectTime);
		return build;
	}

	internal static void buildModuleLibrary(ModuleBuild module, CCompiler compiler)
	{
		var target = Path.GetFileName(module.source);
		try
		{
			if (module.cached)
			{
				log(target, true);
			}
			else
			{
				File.Delete(module.output);
				run(target, module.arguments, compiler);
				log(target, false);
				module.objectStamp = BuildPlan.objectStamp(File.GetLastWriteTimeUtc(module.output));
			}
		}
		catch (Exception failure)
		{
			module.failure = failure;
		}
	}

	internal static void linkModulesToExecutable(string cachePath, string output, List<Module> modules, List<Module> linkedModules, CStandard cstd, BuildMode mode, CCompiler compiler, BuildPlan plan)
	{
		var paths = "";
		foreach (var module in modules)
		{
			paths += $" \"{Builder_C.pathToObject(cachePath, module, compiler)}\"";
		}

		var isMSVC = (compiler == CCompiler.MSVC);
		var config = getLinkConfigArguments(linkedModules, isMSVC);
		var arguments = isMSVC
			? $"/nologo /Fe\"{output}\"{paths} /link{Builder_C_MSVC.linkOptions(mode)}{config}"
			: $"{paths} {getStdCArgument(cstd)}{getDriverOptions(mode, compiler, true)}{config}{commonArgs} -o \"{output}\"";
		
		var command = BuildPlan.command(executableName(compiler), arguments);
		var target = Path.GetFileName(output);
		var cached = plan.linkMatches(command, output);
		
		if (!cached) run(target, arguments, compiler);
		
		plan.linkCommand = command;
		plan.linkStamp = BuildPlan.objectStamp(File.GetLastWriteTimeUtc(output));
		
		log(target, cached);
	}

	private static string getDriverOptions(BuildMode mode, CCompiler compiler, bool linking)
	{
		var options = getBuildArguments(mode);
		var windowsClang = compiler == CCompiler.Clang && OperatingSystem.IsWindows();
		
		if (!linking || windowsClang) options = options.Replace(" -s", "");
		if (linking && windowsClang) options += " -fuse-ld=lld"; // LLVM bitcode must be linked by an LLVM-aware linker on Windows.

		// GCC splits a large program into parts at the link and compiles them at once only through `make`, which a machine
		// may not have: it then compiles them one after another and warns "using serial compilation of N LTRANS jobs",
		// whatever number `-flto=` names. One part needs no `make`, says nothing, and is optimized as a whole.
		if (linking && compiler == CCompiler.GCC && options.Contains(" -flto")) options += " -flto-partition=one";

		// A C math function does not set `errno`. With it, Clang keeps a call to `sqrtf` for a negative argument inside a loop
		// and spills around it. It goes to every module and to the link: GCC does not inline between modules that differ in it.
		options += " -fno-math-errno";

		// The limit goes to every module and to the link, where `-flto` does the inlining between modules.
		if (inlineLimit > 0)
		{
			if (compiler == CCompiler.GCC) options += $" --param max-inline-insns-single={inlineLimit} --param max-inline-insns-auto={inlineLimit}";
			else if (!linking) options += $" -mllvm -inline-threshold={inlineLimit}";
			else if (windowsClang) options += $" -Xlinker /mllvm:-inline-threshold={inlineLimit}";
			else options += $" -Wl,-plugin-opt=-inline-threshold={inlineLimit}";
		}
		
		return options;
	}
}
