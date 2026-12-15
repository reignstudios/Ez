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

	private const string lastKeyName = "last";
	private const string modulesKeyName = "modules";

	internal BuildPlan(string directory, bool rebuild)
	{
		this.path = Path.Combine(directory, "build.ini");
		this.rebuild = rebuild;
		string[] lines;
		try { lines = File.ReadAllLines(this.path); }
		catch (FileNotFoundException) { lines = []; }
		this.previous = new ConfigFile(lines, directory);
	}

	internal bool matches(string key, string command, string output) => !this.rebuild &&
		this.previous.getValue(lastKeyName, key) == command &&
		this.previous.getValue(modulesKeyName, key) == objectStamp(File.GetLastWriteTimeUtc(output));

	internal static string objectStamp(DateTime modified) =>
		modified.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture);

	internal static string command(string executable, string arguments) =>
		"\"" + (executable + " " + arguments).Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n") + "\"";

	internal void save()
	{
		var temporary = this.path + "." + Guid.NewGuid().ToString("N") + ".tmp";
		try
		{
			var ordered = this.modules.OrderBy(module => module.key, StringComparer.Ordinal).ToArray();
			using (var writer = new StreamWriter(temporary))
			{
				writeKey(writer, lastKeyName);
				foreach (var module in ordered)
				{
					writer.WriteLine($"{module.key}={module.command}{(module.failure != null ? ",fail" : "")}");
				}
				if (this.linkCommand != null)
				{
					writer.WriteLine($"link={this.linkCommand}");
					writer.WriteLine($"linkStamp={this.linkStamp}");
				}

				writeKey(writer, modulesKeyName);
				foreach (var module in ordered)
				{
					if (module.objectStamp != null)
					{
						writer.WriteLine($"{module.key}={module.objectStamp}");
					}
				}
			}
			
			File.Move(temporary, this.path, true);
		}
		finally
		{
			File.Delete(temporary);
		}
	}

	private static void writeKey(StreamWriter writer, string key)
	{
		writer.Write("[");
		writer.Write(key);
		writer.WriteLine("]");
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
