using System;
using System.Diagnostics;
using System.IO;

namespace Ez;

// `ExecBeforeBuild` and `ExecAfterBuild` in `[Ez]` of a configuration file in the working folder: a command the
// driver runs before it reads the program, and after it has built it. A package the program uses is not asked,
// so only the folder the person builds in can make the driver run a command.
static class BuildCommands
{
	internal const string beforeKey = "ExecBeforeBuild";
	internal const string afterKey = "ExecAfterBuild";

	// With `quiet`, nothing is printed and what the command prints is dropped: for a command whose output is data.
	internal static void run(string workingDir, string key, bool quiet = false)
	{
		var paths = Directory.GetFiles(workingDir, "*.ini");
		Array.Sort(paths, StringComparer.Ordinal);
		foreach (var path in paths)
		{
			// A file that does not name the key is not read further: a folder may hold `.ini` files that are not Ez's.
			var lines = File.ReadAllLines(path);
			var names = false;
			foreach (var line in lines)
			{
				if (line.Contains(key, StringComparison.OrdinalIgnoreCase)) names = true;
			}
			if (!names) continue;

			var config = new ConfigFile(lines, workingDir, path);
			var command = config.getValue("Ez", key);
			if (command == null) continue;
			command = command.Trim();
			if (command.Length == 0) continue;

			var name = Path.GetFileName(path);
			command = prepare(command, workingDir, key, name);
			if (!quiet) Console.WriteLine($"║ ├ > {command}");

			var info = new ProcessStartInfo();
			info.WorkingDirectory = workingDir;
			info.UseShellExecute = false;
			info.RedirectStandardOutput = quiet;
			info.RedirectStandardError = quiet;
			if (OperatingSystem.IsWindows())
			{
				info.FileName = "cmd.exe";
				info.Arguments = "/d /s /c \"" + command + "\"";
			}
			else
			{
				info.FileName = "/bin/sh";
				info.ArgumentList.Add("-c");
				info.ArgumentList.Add(command);
			}

			int code;
			try
			{
				using var process = Process.Start(info);
				if (process == null) throw new Exception("the command did not start");
				if (quiet)
				{
					process.ErrorDataReceived += (sender, data) => { };
					process.BeginErrorReadLine();
					process.StandardOutput.ReadToEnd();
				}
				process.WaitForExit();
				code = process.ExitCode;
			}
			catch (Exception error)
			{
				throw new Exception($"`{key}` of '{name}' could not be run: {error.Message}\n - {command}");
			}
			if (code != 0) throw new Exception($"`{key}` of '{name}' failed with exit code {code}.\n - {command}");
		}
	}

	// A command that starts with the path of a program (`../Tools/bin/Gen Scene`, a first word with a `/` or `\`
	// in it) is written the same for every system: without `.exe`, and with `/`. The program must be there, since
	// the usual reason it is not is a tool of the project that was not built yet, which the message of a shell
	// does not say. On Windows the path is given to `cmd` with `\` and in quotes, which finds `.exe` by itself.
	private static string prepare(string command, string workingDir, string key, string name)
	{
		string program;
		string rest;
		if (command.StartsWith('"'))
		{
			var end = command.IndexOf('"', 1);
			if (end < 0) return command;
			program = command.Substring(1, end - 1);
			rest = command.Substring(end + 1);
		}
		else
		{
			var end = command.IndexOf(' ');
			if (end < 0) end = command.Length;
			program = command.Substring(0, end);
			rest = command.Substring(end);
		}
		if (program.IndexOf('/') < 0 && program.IndexOf('\\') < 0) return command; // A command of the shell or of the path.

		var isWindows = OperatingSystem.IsWindows();
		var local = isWindows ? program.Replace('/', '\\') : program;
		var full = Path.GetFullPath(Path.Combine(workingDir, local));
		var isThere = File.Exists(full);
		if (!isThere && isWindows)
		{
			var endings = new string[] { ".exe", ".cmd", ".bat" };
			foreach (var ending in endings)
			{
				if (File.Exists(full + ending)) isThere = true;
			}
		}
		if (!isThere)
			throw new Exception($"`{key}` of '{name}' starts a program that is not there: '{program}'. If it is a tool of the project, build it first (`ez build` in its folder).\n - {command}");
		return "\"" + local + "\"" + rest;
	}
}
