namespace Ez.ISP;

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

// Jump to definition: from a position in a file to the places of what the name there means.
//
// The compiler is asked, not read: `ez define <File> <line> <column>` runs in the folder of the program, and
// each line it prints is one record with tabs between its eleven fields (`ez guide define -text`).
static class Definition
{
	internal sealed class Place
	{
		internal string path = "";
		internal int line; // Counted from 1, as `ez` gives it.
		internal int column;
		internal int length;
	}

	internal sealed class Problem
	{
		internal string message = "";
		internal string path = "";
		internal int line; // Counted from 1.
		internal int column;
		internal int length;
	}

	// The errors of the program the file belongs to, as `ez errors <File>` gives them: one, since the compiler
	// stops at its first. An error without a place is logged and left out.
	internal static List<Problem> check(string file)
	{
		var problems = new List<Problem>();
		var folder = programFolder(file);
		var arguments = new List<string> { "errors", file };
		foreach (var option in Program.defineOptions)
		{
			if (option == "-noBuildSteps") arguments.Add(option);
		}

		var watch = Stopwatch.StartNew();
		var lines = run(folder, arguments);
		if (lines == null) return problems;
		var notes = "";
		foreach (var text in lines)
		{
			var fields = text.Split('\t');
			if (fields.Length < 11 || fields[0] != "Error" && fields[0] != "Invalid") continue;
			notes += $"\n  {fields[1]}";
			if (!int.TryParse(fields[9], out var line) || !int.TryParse(fields[10], out var column)) continue;
			problems.Add(new Problem { message = fields[1], path = fields[8], line = line, column = column, length = wordLength(fields[8], line, column) });
		}
		Protocol.log($"errors {file} in '{folder}': {problems.Count} shown, {watch.ElapsedMilliseconds} ms{notes}");
		return problems;
	}

	// How many characters the word at a place has, and 1 when there is no word: what gets the underline.
	private static int wordLength(string path, int line, int column)
	{
		try
		{
			var lines = File.ReadAllLines(path);
			if (line < 1 || line > lines.Length) return 1;
			var text = lines[line - 1];
			var end = column - 1;
			while (end < text.Length && (char.IsLetterOrDigit(text[end]) || text[end] == '_')) end++;
			if (end > column - 1) return end - (column - 1);
		}
		catch (Exception) { }
		return 1;
	}

	internal static List<Place> find(string file, int line, int column)
	{
		var places = new List<Place>();
		var folder = programFolder(file);
		var arguments = new List<string> { "define", file, line.ToString(), column.ToString() };
		foreach (var option in Program.defineOptions) arguments.Add(option);

		var watch = Stopwatch.StartNew();
		var lines = run(folder, arguments);
		if (lines == null) return places;

		var notes = "";
		foreach (var text in lines)
		{
			var fields = text.Split('\t');
			if (fields.Length < 11) continue;
			switch (fields[0])
			{
				// What `ez` says about the answer, for the log.
				case "Fallback": notes += $"\n  by name `{fields[1]}`: it did not resolve"; continue;
				case "NotFound": notes += $"\n  no definition of `{fields[1]}`"; continue;
				case "Invalid": notes += $"\n  {fields[1]}"; continue;
				case "Skipped": notes += $"\n  skipped: {fields[1]}{at(fields)}"; continue;
				case "Stopped": notes += $"\n  stopped: {fields[1]}{at(fields)}"; continue;
			}
			if (!int.TryParse(fields[9], out var placeLine) || !int.TryParse(fields[10], out var placeColumn)) continue;
			places.Add(new Place { path = fields[8], line = placeLine, column = placeColumn, length = (fields[0] == "Module") ? 0 : fields[1].Length });
		}
		Protocol.log($"define {file}:{line}:{column} in '{folder}': {places.Count} found, {watch.ElapsedMilliseconds} ms{notes}");
		return places;
	}

	private static string at(string[] fields)
	{
		if (fields[8].Length == 0) return "";
		return $" ({fields[8]}:{fields[9]})";
	}

	// The working folder `ez` gets, which is the folder of the program the file belongs to. A module in a folder
	// has sources in the folder above it, so it is the highest folder reached from the file through folders that
	// hold sources. A configuration file does not mark it: a module may have one of its own.
	private static string programFolder(string file)
	{
		var top = Path.GetDirectoryName(file) ?? "";
		while (true)
		{
			var above = Path.GetDirectoryName(top) ?? "";
			if (above.Length == 0 || !Directory.Exists(above) || Directory.GetFiles(above, "*.z").Length == 0) break;
			top = above;
		}
		return top;
	}

	// Runs `ez` and gives the lines it printed, or null when it could not be run.
	private static List<string>? run(string folder, List<string> arguments)
	{
		var info = new ProcessStartInfo();
		info.FileName = Program.ezPath;
		foreach (var argument in arguments) info.ArgumentList.Add(argument);
		info.WorkingDirectory = folder;
		info.UseShellExecute = false;
		info.CreateNoWindow = true;
		info.RedirectStandardOutput = true;
		info.RedirectStandardError = true;

		try
		{
			using var process = Process.Start(info);
			if (process == null) throw new Exception("the process did not start");
			process.ErrorDataReceived += (sender, data) => { };
			process.BeginErrorReadLine();

			var lines = new List<string>();
			while (true)
			{
				var line = process.StandardOutput.ReadLine();
				if (line == null) break;
				lines.Add(line);
			}
			if (!process.WaitForExit(Program.timeout))
			{
				process.Kill(true);
				Protocol.log($"`{Program.ezPath}` did not answer in {Program.timeout / 1000} seconds and was stopped.");
				return null;
			}
			return lines;
		}
		catch (Exception error)
		{
			Protocol.log($"`{Program.ezPath}` could not be run: {error.Message}");
			return null;
		}
	}
}
