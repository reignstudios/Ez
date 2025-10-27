namespace Ez;

using System;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;

public enum BuildMode
{
	Default,
	
	O1,
	O2,
	O3,

	Fast,
	Debug
}

public static class External_GCC
{
	private static readonly string C89 = "--std=c89 -pedantic";
	private static readonly string C11 = "--std=c11 -pedantic";
	private static readonly string C17 = "--std=c17 -pedantic";

	private static readonly string O1Args = " -O1 -flto -s";
	private static readonly string O2Args = " -O2 -flto -s";
	private static readonly string O3Args = " -O3 -flto -s";
	private static readonly string FastArgs = " -Ofast -flto -march=native -s";
	private static readonly string DebugArgs = " -Og";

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
			case BuildMode.O1: arguments = O1Args; break;
			case BuildMode.O2: arguments = O2Args; break;
			case BuildMode.O3: arguments = O3Args; break;
			case BuildMode.Fast: arguments = FastArgs; break;
			case BuildMode.Debug: arguments = DebugArgs; break;
			default: arguments = ""; break;
		}

		try
		{
			var outputFileName = module.textPath('_');
			var outputFilePathC = Path.Combine(cachePath, outputFileName);

			// Start the process.
			using (var process = new Process())
			{
				process.StartInfo = new ProcessStartInfo
				{
					FileName = "gcc",
					Arguments = $"{C17}{arguments} {outputFilePathC}.c -c -o {outputFilePathC}.o",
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
						Console.Write("GCC Build - Output: ");
						Console.WriteLine(e.Data);
					}
				};
				process.ErrorDataReceived += (sender, e) =>
				{
					if (e.Data != null)
					{
						Compiler.startError();
						Compiler.writeErrorLine(e.Data);
					}
				};

				// Start process and begin reading output.
				process.Start();
				process.BeginOutputReadLine();
				process.BeginErrorReadLine();
				process.WaitForExit();

				// Check exit code (0 typically means success).
				Console.Write("GCC - Build Process: ");
				Console.WriteLine((process.ExitCode != 0) ? "FAILURE" : "SUCCESS");
				//Console.WriteLine(processInfo.Arguments);
			}
		}
		catch (Exception ex)
		{
			Compiler.startError();
			Compiler.writeError("GCC build process: ");
			Compiler.writeErrorLine(ex.Message);
		}
	}

	public static void linkModulesToExecutable(string cachePath, string outputPath, List<Module> modules, BuildMode mode)
	{
		var linkPaths = "";
		foreach (var module in modules)
		{
			var outputFileName = module.textPath('_');
			var outputFilePathO = Path.Combine(cachePath, $"{outputFileName}.o");
			linkPaths += $" {outputFilePathO}";

			Console.Write("GCC - Link Module: ");
			module.nameToken.write();
			Console.WriteLine();
		}

		string arguments;
		switch (mode)
		{
			//case BuildMode.Default: arguments = ""; break;
			case BuildMode.O1: arguments = O1Args; break;
			case BuildMode.O2: arguments = O2Args; break;
			case BuildMode.O3: arguments = O3Args; break;
			case BuildMode.Fast: arguments = FastArgs; break;
			case BuildMode.Debug: arguments = DebugArgs; break;
			default: arguments = ""; break;
		}

		try
		{
			// Start the process.
			using (var process = new Process())
			{
				process.StartInfo = new ProcessStartInfo
				{
					FileName = "gcc",
					Arguments = $"{C17}{arguments} {linkPaths} -o {outputPath}",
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
						Console.Write("GCC - Link Output: ");
						Console.WriteLine(e.Data);
					}
				};
				process.ErrorDataReceived += (sender, e) =>
				{
					if (e.Data != null)
					{
						Console.Write("GCC - Link Error: ");
						Console.WriteLine(e.Data);
					}
				};

				// Start process and begin reading output.
				process.Start();
				process.BeginOutputReadLine();
				process.BeginErrorReadLine();
				process.WaitForExit();

				// Check exit code (0 typically means success).
				Console.Write("GCC - Link Process: ");
				Console.WriteLine((process.ExitCode != 0) ? "FAILURE" : "SUCCESS");
				//Console.WriteLine(processInfo.Arguments);
			}
		}
		catch (Exception ex)
		{
			Compiler.startError();
			Compiler.writeError("GCC link process: ");
			Compiler.writeErrorLine(ex.Message);
		}
	}
}