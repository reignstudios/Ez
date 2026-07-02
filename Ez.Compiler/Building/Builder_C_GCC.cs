namespace Ez;

using System;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;

public enum CStandard
{
	Default, C90, C99, C11, C17, C23
}

public enum BuildMode
{
	Default, O0, O1, O2, O3, O4, Of, On, Ob, Og
}

public static class Builder_C_GCC
{
	private static readonly object ConsoleLock = new object();

	// NOTE: We can use `-Wno-incompatible-pointer-types` and/or `-fpermissive` to avoid C pointer conflicts entirely.
	private static readonly string C90Arg = "-std=c90 -pedantic";
	private static readonly string C99Arg = "-std=c99 -pedantic";
	private static readonly string C11Arg = "-std=c11 -pedantic";
	private static readonly string C17Arg = "-std=c17 -pedantic";
	private static readonly string C23Arg = "-std=c23 -pedantic";

	private static readonly string O0Args = " -s -O0 -flto";
	private static readonly string O1Args = " -s -O1 -flto";
	private static readonly string O2Args = " -s -O2 -flto";
	private static readonly string O3Args = " -s -O3 -flto";
	private static readonly string O4Args = " -s -O3 -flto -ffast-math -fallow-store-data-races";
	private static readonly string OfArgs = " -s -Ofast -flto";
	private static readonly string OnArgs = " -s -Ofast -flto -march=native";
	private static readonly string ObArgs = " -s -Ofast -flto -fomit-frame-pointer -fno-exceptions -fno-unwind-tables -fno-asynchronous-unwind-tables";
	private static readonly string OgArgs = " -Og";

	private static readonly string SIMD_SSE2   = " -msse2";
	private static readonly string SIMD_AVX2   = " -mavx2";
	private static readonly string SIMD_AVX512 = " -mavx512";

	// NOTE - Look into the follow GCC args for Fast mode:
	// -faggressive-loop-optimizations
	// -fno-allow-store-data-races
	// -favoid-store-forwarding
	// -fno-protect-parens
	// -fearly-inlining
	// -fmodulo-sched
	// -fmodulo-sched-allow-regmoves
	// -march=native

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
			//case BuildMode.Default: arguments = ""; break;
			case BuildMode.O0: return O0Args;
			case BuildMode.O1: return O1Args;
			case BuildMode.O2: return O2Args;
			case BuildMode.O3: return O3Args;
			case BuildMode.O4: return O4Args;
			case BuildMode.Of: return OfArgs;
			case BuildMode.On: return OnArgs;
			case BuildMode.Ob: return ObArgs;
			case BuildMode.Og: return OgArgs;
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
					Arguments = $"{sourcePath} {cStandard}{buildArgs}{configArgs} -c -o {objectPath}",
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
					Arguments = $"{linkPaths} {cStandard}{buildArgs}{configArgs} -o {outputPath}",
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