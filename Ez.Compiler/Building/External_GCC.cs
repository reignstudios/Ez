namespace Ez;

using System;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;

public static class External_GCC
{
	public static void buildModuleLibrary(string cachePath, Module module)
	{
		try
		{
			var outputFileName = module.textPath('_');
			var outputFilePathC = Path.Combine(cachePath, outputFileName);
			
			// Create process start info.
			var processInfo = new ProcessStartInfo
			{
				FileName = "gcc",
				Arguments = $"{outputFilePathC}.c -c -o {outputFilePathC}.o",
				UseShellExecute = false, // Required for redirecting output.
				RedirectStandardOutput = true, // Capture the output.
				RedirectStandardError = true,  // Capture errors.
				CreateNoWindow = true // Don't show command window.
			};

			// Start the process.
			using (var process = new Process())
			{
				process.StartInfo = processInfo;

				// Event handlers for output (async reading).
				process.OutputDataReceived += (sender, e) =>
				{
					if (e.Data != null) Console.WriteLine("Output: " + e.Data);
				};
				process.ErrorDataReceived += (sender, e) =>
				{
					if (e.Data != null) Console.WriteLine("Error: " + e.Data);
				};

				// Start process and begin reading output.
				process.Start();
				process.BeginOutputReadLine();
				process.BeginErrorReadLine();

				// Wait for the process to exit.
				process.WaitForExit();

				// Check exit code (0 typically means success).
				Console.WriteLine($"\nProcess exited with code: {process.ExitCode}");
			}
		}
		catch (Exception ex)
		{
			Console.WriteLine($"Error GCC build process: {ex.Message}");
		}
	}

	public static void linkModulesToExecutable(string cachePath, string outputPath, List<Module> modules)
	{
		var linkPaths = "";
		foreach (var module in modules)
		{
			var outputFileName = module.textPath('_');
			var outputFilePathO = Path.Combine(cachePath, $"{outputFileName}.o");
			linkPaths += $" {outputFilePathO}";
		}

		try
		{
			// Create process start info.
			var processInfo = new ProcessStartInfo
			{
				FileName = "gcc",
				Arguments = $"{linkPaths} -o {outputPath}",
				UseShellExecute = false, // Required for redirecting output.
				RedirectStandardOutput = true, // Capture the output.
				RedirectStandardError = true,  // Capture errors.
				CreateNoWindow = true // Don't show command window.
			};

			// Start the process.
			using (var process = new Process())
			{
				process.StartInfo = processInfo;

				// Event handlers for output (async reading).
				process.OutputDataReceived += (sender, e) =>
				{
					if (e.Data != null) Console.WriteLine("Output: " + e.Data);
				};
				process.ErrorDataReceived += (sender, e) =>
				{
					if (e.Data != null) Console.WriteLine("Error: " + e.Data);
				};

				// Start process and begin reading output.
				process.Start();
				process.BeginOutputReadLine();
				process.BeginErrorReadLine();

				// Wait for the process to exit.
				process.WaitForExit();

				// Check exit code (0 typically means success).
				Console.WriteLine($"\nProcess exited with code: {process.ExitCode}");
			}
		}
		catch (Exception ex)
		{
			Console.WriteLine($"Error GCC link process: {ex.Message}");
		}
	}
}