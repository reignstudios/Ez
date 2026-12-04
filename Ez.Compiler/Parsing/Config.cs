namespace Ez;

using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;

public class ConfigFile
{
	private readonly Dictionary<string, Dictionary<string, string>> _sections = new();

	private readonly string directory;

	public ConfigFile(string[] lines, string directory)
	{
		this.directory = directory;
		parse(lines);
	}

	public string resolvePath(string path)
	{
		return Path.GetFullPath(path.Trim('"').Replace('\\', Path.DirectorySeparatorChar), this.directory);
	}

	private void parse(string[] lines)
	{
		string? currentSection = null;

		foreach (string rawLine in lines)
		{
			string line = rawLine.Trim();

			// Skip empty lines.
			if (string.IsNullOrEmpty(line)) continue;

			// Comment (lines starting with ; or #, or after content).
			//int commentIndex = line.IndexOf(';');
			//if (commentIndex == 0) continue; // full line comment with ;
			if (line.StartsWith('#')) continue; // full line comment with #

			//if (commentIndex > 0)
			//{
			//	line = line.Substring(0, commentIndex).TrimEnd();
			//}

			// Section header: [section]
			if (line.StartsWith('[') && line.EndsWith(']'))
			{
				currentSection = line.Substring(1, line.Length - 2).Trim();
				if (!_sections.ContainsKey(currentSection))
				{
					_sections[currentSection] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
				}

				continue;
			}

			// Key=value
			if (currentSection != null)
			{
				int eqIndex = line.IndexOf('=');
				if (eqIndex > 0)
				{
					string key = line.Substring(0, eqIndex).TrimEnd();
					string value = line.Substring(eqIndex + 1).TrimStart();

					// Basic trim of leading/trailing spaces; comments already removed.
					_sections[currentSection][key] = value;
				}
			}
		}
	}

	public bool hasSection(string section)
	{
		return _sections.ContainsKey(section);
	}

	public bool hasKey(string section, string key)
	{
		return _sections.TryGetValue(section, out var sec) && sec.ContainsKey(key);
	}

	public IReadOnlyDictionary<string, string>? getSection(string section)
	{
		return _sections.TryGetValue(section, out var sec) ? sec : null;
	}

	public string? getValue(string section, string key)
	{
		if (_sections.TryGetValue(section, out var sec) && sec.TryGetValue(key, out var value))
		{
			return value;
		}

		return null;
	}

	public List<string>? getValueList(string section, string key)
	{
		var rawValue = this.getValue(section, key);

		if (string.IsNullOrEmpty(rawValue))
		{
			return null;
		}

		return rawValue
			.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
			.Select(s => s.Trim())
			.Where(s => s.Length > 0)
			.ToList();
	}
}

//// Example usage:
//public class Program
//{
//	public static void Main()
//	{
//		string iniContent = @"
//			# Sample INI file.
//			[Database]
//			server=192.168.1.1
//			port=1433

//			[UI]
//			theme = dark
//			fullscreen=true
//		";

//		var config = new Config(iniContent.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries));

//		Console.WriteLine(config.GetValue("Database", "server")); // 192.168.1.1
//		Console.WriteLine(config.GetValue("UI", "fullscreen"));   // true
//		Console.WriteLine(config.GetValue("UI", "missing", "default")); // default
//	}
//}
