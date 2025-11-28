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
	private static readonly string C89 = "-std=c89 -pedantic";
	private static readonly string C11 = "-std=c11 -pedantic";
	private static readonly string C17 = "-std=c17 -pedantic";
	private static readonly string C23 = "-std=c23 -pedantic";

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

		var outputFileName = module.textPath('_');
		var outputFilePath = Path.Combine(cachePath, outputFileName);

		try
		{
			// Start the process.
			using (var process = new Process())
			{
				process.StartInfo = new ProcessStartInfo
				{
					FileName = "gcc",
					Arguments = $"{C23}{arguments} {outputFilePath}.c -c -o {outputFilePath}.o",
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
						//Console.Write("GCC - Build Output \"");
						//Console.Write(outputFilePath);
						//Console.WriteLine(".c\":");
						Console.WriteLine(e.Data);
					}
				};
				process.ErrorDataReceived += (sender, e) =>
				{
					if (e.Data != null)
					{
						Compiler.startError();
						//Compiler.writeErrorLine("GCC - Build Error:");
						Compiler.writeErrorLine(e.Data);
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
					Compiler.startError();
					Compiler.writeError("GCC - Build \"");
					Compiler.writeError(outputFilePath);
					Compiler.writeErrorLine(".c\": FAILURE");
					return;
				}

				Console.Write("GCC - Build SUCCESS: \"");
				Console.Write(outputFilePath);
				Console.WriteLine(".c\"");
			}
		}
		catch (Exception ex)
		{
			Compiler.startError();
			Compiler.writeError("GCC - Build \"");
			Compiler.writeError(outputFilePath);
			Compiler.writeError(".c\": ");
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

			Console.Write("GCC - Link \"");
			Console.Write(outputFilePathO);
			Console.WriteLine('\"');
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
						Compiler.startError();
						//Compiler.writeErrorLine("GCC - Link Error:");
						Compiler.writeErrorLine(e.Data);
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
					Compiler.startError();
					Compiler.writeErrorLine("GCC - Link FAILURE");
					return;
				}

				Console.WriteLine("GCC - Link SUCCESS");
			}
		}
		catch (Exception ex)
		{
			Compiler.startError();
			Compiler.writeError("GCC - Link: ");
			Compiler.writeErrorLine(ex.Message);
		}
	}
}