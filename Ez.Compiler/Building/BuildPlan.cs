namespace Ez;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

internal sealed class BuildPlan
{
	private readonly string path;
	private readonly ConfigFile previous;
	private readonly bool rebuild;
	private readonly string[] previousLines;
	// One `build.ini` serves every backend of an entry module, so each backend has its own pair of sections.
	private readonly string lastKeyName;
	private readonly string modulesKeyName;
	internal readonly List<ModuleBuild> modules = new();
	internal string? linkCommand;
	internal string? linkStamp;

	internal bool linkMatches(string command, string output)
	{
		if (this.rebuild || !File.Exists(output) || this.previous.getValue(lastKeyName, "link") != command)
			return false;
		var outputTime = File.GetLastWriteTimeUtc(output);
		if (this.previous.getValue(lastKeyName, "linkStamp") != objectStamp(outputTime)) return false;
		foreach (var module in this.modules)
		{
			if (!module.cached || File.GetLastWriteTimeUtc(module.output) > outputTime) return false;
		}
		return true;
	}

	internal BuildPlan(string directory, string backend, bool rebuild)
	{
		this.path = Path.Combine(directory, "build.ini");
		this.rebuild = rebuild;
		// Without a space: the reader skips a section whose name has one, as a tool's.
		this.lastKeyName = backend + "-last";
		this.modulesKeyName = backend + "-modules";
		string[] lines;
		try { lines = File.ReadAllLines(this.path); }
		catch (FileNotFoundException) { lines = []; }
		catch (DirectoryNotFoundException) { lines = []; }
		this.previousLines = lines;
		this.previous = new ConfigFile(lines, directory);
	}

	internal bool matches(string key, string command, string output) => !this.rebuild &&
		this.previous.getValue(lastKeyName, key) == command &&
		this.previous.getValue(modulesKeyName, key) == objectStamp(File.GetLastWriteTimeUtc(output));

	internal static string objectStamp(DateTime modified) =>
		modified.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture);

	internal static string command(string executable, string arguments) =>
		"\"" + (executable + " " + arguments).Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n") + "\"";

	// The file is rewritten only when its content changes, so a build that changes nothing writes nothing.
	internal void save()
	{
		var ordered = this.modules.OrderBy(module => module.key, StringComparer.Ordinal).ToArray();
		var text = new System.Text.StringBuilder();

		// The sections of the other backends are kept as they are.
		var isOwnSection = false;
		foreach (var line in this.previousLines)
		{
			var trimmed = line.Trim();
			if (trimmed.StartsWith('[') && trimmed.EndsWith(']'))
			{
				var section = trimmed.Substring(1, trimmed.Length - 2).Trim();
				isOwnSection = section == this.lastKeyName || section == this.modulesKeyName;
			}
			if (!isOwnSection) text.Append(line).Append('\n');
		}

		writeKey(text, this.lastKeyName);
		foreach (var module in ordered)
		{
			text.Append($"{module.key}={module.command}{(module.failure != null ? ",fail" : "")}\n");
		}
		if (this.linkCommand != null)
		{
			text.Append($"link={this.linkCommand}\n");
			text.Append($"linkStamp={this.linkStamp}\n");
		}

		writeKey(text, this.modulesKeyName);
		foreach (var module in ordered)
		{
			if (module.objectStamp != null)
			{
				text.Append($"{module.key}={module.objectStamp}\n");
			}
		}

		writeTextIfChanged(this.path, text.ToString());
	}

	// Writes through a temporary file and a move, so a reader never sees half a file.
	internal static void writeTextIfChanged(string path, string text)
	{
		try
		{
			if (File.ReadAllText(path) == text) return;
		}
		catch (FileNotFoundException) { }
		catch (DirectoryNotFoundException) { }

		var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
		try
		{
			File.WriteAllText(temporary, text);
			File.Move(temporary, path, true);
		}
		finally
		{
			File.Delete(temporary);
		}
	}

	private static void writeKey(System.Text.StringBuilder text, string key)
	{
		text.Append('[').Append(key).Append("]\n");
	}
}

internal sealed class ModuleBuild(string key, string command, string source, string output, string arguments, bool cached)
{
	internal readonly string key = key;
	internal readonly string command = command;
	internal readonly string source = source;
	internal readonly string output = output;
	internal readonly string arguments = arguments;
	internal readonly bool cached = cached;
	internal Exception? failure;
	internal string? objectStamp;
}
