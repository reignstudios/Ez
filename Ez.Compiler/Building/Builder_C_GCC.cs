namespace Ez;

using System;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;

public enum CStandard
{
	Default,
	C90, C99, C11, C17, C23
}

public enum BuildMode
{
	Default,
	O0, O1, O2, O3, O4,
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

public static class Builder_C_GCC
{
	private static readonly object ConsoleLock = new object();

	// NOTE: We can use `-Wno-incompatible-pointer-types` and/or `-fpermissive` to avoid C pointer conflicts entirely. Currently we do this for object inheritance using base-functions without explicit casting.
	private static readonly string commonArgs = " -Wno-incompatible-pointer-types";

	private static readonly string C90Arg = "-std=c90 -pedantic";
	private static readonly string C99Arg = "-std=c99 -pedantic";
	private static readonly string C11Arg = "-std=c11 -pedantic";
	private static readonly string C17Arg = "-std=c17 -pedantic";
	private static readonly string C23Arg = "-std=c23 -pedantic";

	private static readonly string O0Args     = " -s -flto -O0";
	private static readonly string O1Args     = " -s -flto -O1";
	private static readonly string O2Args     = " -s -flto -O2";
	private static readonly string O3Args     = " -s -flto -O3";
	private static readonly string O4Args     = " -s -flto -O3 -ffast-math"; // -fallow-store-data-races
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
			case BuildMode.O4:    return O4Args;
			case BuildMode.fast:  return fastArgs;
			case BuildMode.safe:  return safeArgs;
			case BuildMode.debug: return debugArgs;
			default: return "";
		}
	}

	private static string getBuildConfigArguments(Module module)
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
					configArgs += $" -I{includePath}";
				}
			}
		}

		return configArgs;
	}

	private static string getLinkConfigArguments(List<Module> modules)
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
						configArgs += $" -L{libraryPath}";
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
						configArgs += $" -l{libraryName}";
					}
				}
			}
		}

		return configArgs;
	}

	private static string getLinkPaths(string cachePath, List<Module> modules)
	{
		var paths = "";

		foreach (var module in modules)
		{
			var objectPath = Builder_C.pathToObject(cachePath, module);
			paths += $" {objectPath}";

			lock (ConsoleLock) Console.WriteLine($"GCC - Link: {Path.GetFileName(objectPath)}");
		}

		return paths;
	}

	public static void buildModuleLibrary(string cachePath, Module module, CStandard cstd, BuildMode mode)
	{
		var cStandard = getStdCArgument(cstd);
		var buildArgs = getBuildArguments(mode);
		var configArgs = getBuildConfigArguments(module);
		var sourcePath = Builder_C.pathToSource(cachePath, module);
		var objectPath = Builder_C.pathToObject(cachePath, module);

		try
		{
			// Start the process.
			using (var process = new Process())
			{
				process.StartInfo = new ProcessStartInfo
				{
					FileName = "gcc",
					Arguments = $"{sourcePath} {cStandard}{buildArgs}{configArgs}{commonArgs} -c -o {objectPath}",
					UseShellExecute = false, // Required for redirecting output.
					RedirectStandardOutput = true, // Capture the output.
					RedirectStandardError = true,  // Capture errors.
					CreateNoWindow = true // Don't show command window.
				};

				//lock (ConsoleLock) Console.WriteLine($"GCC BUILD ARGUMENTS: {process.StartInfo.Arguments}");

				// Event handlers for output (async reading).
				process.OutputDataReceived += (sender, e) =>
				{
					if (e.Data != null)
					{
						lock (ConsoleLock) Console.WriteLine(e.Data);
					}
				};
				process.ErrorDataReceived += (sender, e) =>
				{
					if (e.Data != null)
					{
						//throw new Compiler.Error(e.Data);
						lock (ConsoleLock) Console.WriteLine(e.Data);
					}
				};

				// Start process and begin reading output.
				process.Start();
				process.BeginOutputReadLine();
				process.BeginErrorReadLine();
				process.WaitForExit();

				// Check exit code (0 typically means success).
				if (process.ExitCode != 0)
				{
					throw new Compiler.Error($"GCC - Build FAILURE: {Path.GetFileName(sourcePath)}");
				}

				lock (ConsoleLock) Console.WriteLine($"GCC - Build SUCCESS: {Path.GetFileName(sourcePath)}");
			}
		}
		catch (Exception ex)
		{
			throw new Compiler.Error($"GCC - Build FAILURE:\n {ex.Message}");
		}
	}

	public static void linkModulesToExecutable(string cachePath, string outputPath, List<Module> modules, CStandard cstd, BuildMode mode)
	{
		var cStandard = getStdCArgument(cstd);
		var buildArgs = getBuildArguments(mode);
		var configArgs = getLinkConfigArguments(modules);
		var linkPaths = getLinkPaths(cachePath, modules);

		try
		{
			// Start the process.
			using (var process = new Process())
			{
				process.StartInfo = new ProcessStartInfo
				{
					FileName = "gcc",
					Arguments = $"{linkPaths} {cStandard}{buildArgs}{configArgs}{commonArgs} -o {outputPath}",
					UseShellExecute = false, // Required for redirecting output.
					RedirectStandardOutput = true, // Capture the output.
					RedirectStandardError = true,  // Capture errors.
					CreateNoWindow = true // Don't show command window.
				};

				//lock (ConsoleLock) Console.WriteLine($"GCC LINK ARGUMENTS: {process.StartInfo.Arguments}");

				// Event handlers for output (async reading).
				process.OutputDataReceived += (sender, e) =>
				{
					if (e.Data != null)
					{
						lock (ConsoleLock) Console.WriteLine(e.Data);
					}
				};
				process.ErrorDataReceived += (sender, e) =>
				{
					if (e.Data != null)
					{
						//throw new Compiler.Error(e.Data);
						lock (ConsoleLock) Console.WriteLine(e.Data);
					}
				};

				// Start process and begin reading output.
				process.Start();
				process.BeginOutputReadLine();
				process.BeginErrorReadLine();
				process.WaitForExit();

				// Check exit code (0 typically means success).
				if (process.ExitCode != 0)
				{
					throw new Compiler.Error("GCC - Link FAILURE");
				}

				lock (ConsoleLock) Console.WriteLine($"GCC - Link SUCCESS: {Path.GetFileName(outputPath)}");
			}
		}
		catch (Exception ex)
		{
			throw new Compiler.Error($"GCC - Link FAILURE:\n {ex.Message}");
		}
	}
}