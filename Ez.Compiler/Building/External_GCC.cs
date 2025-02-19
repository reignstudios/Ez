namespace Ez;

using System;
using System.IO;
using System.Diagnostics;

public static class External_GCC
{
	public static void invoke(string filePath)
	{
		try
		{
			// Create process start info.
			var processInfo = new ProcessStartInfo
			{
				FileName = "gcc",
				Arguments = $"{filePath}.c -o {filePath}.o",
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
			Console.WriteLine($"Error running process: {ex.Message}");
		}
	}
}