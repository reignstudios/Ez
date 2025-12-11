namespace Ez;

using System;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;

public enum BuildMode
{
	Default,
	O0, O1, O2, O3, Of,
	//Native,
	//NoFrame
	//NoExcept
	Og
}

public static class Builder_C_GCC
{
	private static readonly string C89 = "-std=c89 -pedantic";
	private static readonly string C11 = "-std=c11 -pedantic";
	private static readonly string C17 = "-std=c17 -pedantic";
	private static readonly string C23 = "-std=c23 -pedantic";

	private static readonly string O0Args = " -s -O0 -flto";
	private static readonly string O1Args = " -s -O1 -flto";
	private static readonly string O2Args = " -s -O2 -flto";
	private static readonly string O3Args = " -s -O3 -flto";
	private static readonly string OfArgs = " -s -Ofast -flto";
	private static readonly string OnArgs = " -s -Ofast -flto -march=native";
	private static readonly string ObArgs = " -s -Ofast -flto -march=native -fomit-frame-pointer -fno-exceptions -fno-unwind-tables -fno-asynchronous-unwind-tables -finline-aggressive";
	private static readonly string OgArgs = " -Og";

	// NOTE - Look into the follow GCC args for Fast mode:
	// -faggressive-loop-optimizations
	// -favoid-store-forwarding
	// -fearly-inlining
	// -fmodulo-sched
	// -fmodulo-sched-allow-regmoves
	// -march=native

	public static void buildModuleLibrary(string cachePath, Module module, BuildMode mode)
	{
		string arguments;
		switch (mode)
		{
			//case BuildMode.Default: arguments = ""; break;
			case BuildMode.O0: arguments = O0Args; break;
			case BuildMode.O1: arguments = O1Args; break;
			case BuildMode.O2: arguments = O2Args; break;
			case BuildMode.O3: arguments = O3Args; break;
			case BuildMode.Of: arguments = OfArgs; break;
			case BuildMode.Og: arguments = OgArgs; break;
			default: arguments = ""; break;
		}

		var sourcePath = Builder_C.pathToSource(cachePath, module);
		var objectPath = Builder_C.pathToObject(cachePath, module);

		//try
		//{
		// Start the process.
		using (var process = new Process())
		{
			process.StartInfo = new ProcessStartInfo
			{
				FileName = "gcc",
				Arguments = $"{C23}{arguments} {sourcePath} -c -o {objectPath}",
				UseShellExecute = false, // Required for redirecting output.
				RedirectStandardOutput = true, // Capture the output.
				RedirectStandardError = true,  // Capture errors.
				CreateNoWindow = true // Don't show command window.
			};

			// Event handlers for output (async reading).
			process.OutputDataReceived += (sender, e) =>
			{
				if (e.Data != null)
				{
					Console.WriteLine(e.Data);
				}
			};
			process.ErrorDataReceived += (sender, e) =>
			{
				if (e.Data != null)
				{
					throw new Compiler.Error(e.Data);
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
				throw new Compiler.Error($"GCC - Build \"{sourcePath}\": FAILURE");
			}

			Console.Write("GCC - Build SUCCESS: \"");
			Console.Write(sourcePath);
			Console.WriteLine("\"");
		}
		//}
		//catch (Exception ex)
		//{
		//	throw new Compiler.Error($"GCC - Build \"{sourcePath}\":\n {ex.Message}");
		//}
	}

	public static void linkModulesToExecutable(string cachePath, string outputPath, List<Module> modules, BuildMode mode)
	{
		var linkPaths = "";
		foreach (var module in modules)
		{
			var objectPath = Builder_C.pathToObject(cachePath, module);
			linkPaths += $" {objectPath}";

			Console.Write("GCC - Link \"");
			Console.Write(objectPath);
			Console.WriteLine('\"');
		}

		string arguments;
		switch (mode)
		{
			//case BuildMode.Default: arguments = ""; break;
			case BuildMode.O0: arguments = O0Args; break;
			case BuildMode.O1: arguments = O1Args; break;
			case BuildMode.O2: arguments = O2Args; break;
			case BuildMode.O3: arguments = O3Args; break;
			case BuildMode.Of: arguments = OfArgs; break;
			case BuildMode.Og: arguments = OgArgs; break;
			default: arguments = ""; break;
		}

		//try
		//{
		// Start the process.
		using (var process = new Process())
		{
			process.StartInfo = new ProcessStartInfo
			{
				FileName = "gcc",
				Arguments = $"{C23}{arguments} {linkPaths} -o {outputPath}",
				UseShellExecute = false, // Required for redirecting output.
				RedirectStandardOutput = true, // Capture the output.
				RedirectStandardError = true,  // Capture errors.
				CreateNoWindow = true // Don't show command window.
			};

			// Event handlers for output (async reading).
			process.OutputDataReceived += (sender, e) =>
			{
				if (e.Data != null)
				{
					//Console.WriteLine("GCC - Link Output:");
					Console.WriteLine(e.Data);
				}
			};
			process.ErrorDataReceived += (sender, e) =>
			{
				if (e.Data != null)
				{
					throw new Compiler.Error(e.Data);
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

			Console.WriteLine("GCC - Link SUCCESS");
		}
		//}
		//catch (Exception ex)
		//{
		//	throw new Compiler.Error($"GCC - Link:\n {ex.Message}");
		//}
	}
}