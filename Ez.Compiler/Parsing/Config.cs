namespace Ez;

using System;
using System.IO;
using System.Collections.Generic;

// One `.ini` file. A section header is a name, and after it the options the section is for: `[C]`, `[C.Linux]`,
// `[C.Linux.X64]`. A section applies when all its options are on (`Target.isOn`), so a key is asked for by the
// name of its section alone, and comes from whichever applying section holds it.
public class ConfigFile
{
	private sealed class Section
	{
		internal string header = "";
		internal string name = "";
		internal string[] options = [];
		internal Dictionary<string, string> values = new(StringComparer.OrdinalIgnoreCase);
	}

	private readonly List<Section> sections = new();
	private readonly string directory;
	internal readonly string where; // For messages.

	public ConfigFile(string[] lines, string directory, string? path = null)
	{
		this.directory = directory;
		this.where = path ?? directory;
		parse(lines);
	}

	public string resolvePath(string path)
	{
		return Path.GetFullPath(path.Trim('"').Replace('\\', Path.DirectorySeparatorChar), this.directory);
	}

	private void parse(string[] lines)
	{
		Section? current = null;

		foreach (string rawLine in lines)
		{
			string line = rawLine.Trim();
			if (string.IsNullOrEmpty(line)) continue;
			if (line.StartsWith('#')) continue; // A comment.

			// Section header: [Name] or [Name.Option.Option]
			if (line.StartsWith('[') && line.EndsWith(']'))
			{
				var header = line.Substring(1, line.Length - 2).Trim();

				// A name with a space is not a section of Ez: it belongs to a tool that keeps its data in the same
				// file (`[Node panel.start]` of the Rain editor), so a dot in it is not an option. Its keys are skipped.
				if (header.Contains(' '))
				{
					current = null;
					continue;
				}
				current = this.findSection(header);
				if (current == null)
				{
					current = new Section { header = header };
					var parts = header.Split('.');
					current.name = parts[0].Trim();
					current.options = new string[parts.Length - 1];
					for (var i = 1; i < parts.Length; ++i)
					{
						var option = parts[i].Trim();
						if (!Target.isOptionName(option))
							throw new Compiler.Error($"The section `[{header}]` in '{this.where}' names `{option}` after its name: an option is an UpperCase word, as in `[C.Linux]`.");
						current.options[i - 1] = option;
						Target.note(option, this.where);
					}
					this.sections.Add(current);
				}
				continue;
			}

			// Key = value
			if (current != null)
			{
				int eqIndex = line.IndexOf('=');
				if (eqIndex > 0)
				{
					string key = line.Substring(0, eqIndex).TrimEnd();
					string value = line.Substring(eqIndex + 1).TrimStart();
					if (current.values.ContainsKey(key))
						throw new Compiler.Error($"The key `{key}` is given twice in `[{current.header}]` of '{this.where}'.");
					current.values[key] = value;
				}
			}
		}

		// The options this file declares.
		var declared = this.getValueList("Ez", "Options");
		if (declared != null)
		{
			foreach (var option in declared) Target.declare(option, this.where);
		}
		foreach (var section in this.sections)
		{
			if (section.name == "Ez" && section.options.Length != 0 && section.values.ContainsKey("Options"))
				throw new Compiler.Error($"`Options` in `[{section.header}]` of '{this.where}': options are declared in `[Ez]`, for every target.");
			if (section.name == "Defs")
			{
				foreach (var key in section.values.Keys)
				{
					if (!Target.isOptionName(key))
						throw new Compiler.Error($"`{key}` in `[{section.header}]` of '{this.where}': a name in `[Defs]` is an UpperCase word, written `${key}` in the source.");
				}
			}
			if (section.name == "Ez" && section.options.Length == 0 && section.values.ContainsKey("Claims"))
				throw new Compiler.Error($"`Claims` in `[Ez]` of '{this.where}' claims nothing: a file is claimed by a section for options, as in `[Ez.Linux]`. A file that nothing claims is always part of its module.");
		}
	}

	// The files this configuration claims: each name in a `Claims` list of an `[Ez.Option]` section, with whether
	// that section applies to this build. A file may be claimed by several sections.
	internal void collectClaims(List<(string file, bool applies, string where)> claims)
	{
		foreach (var section in this.sections)
		{
			if (section.name != "Ez" || section.options.Length == 0) continue;
			if (!section.values.TryGetValue("Claims", out var text)) continue;
			foreach (var part in text.Split(','))
			{
				var file = part.Trim().Trim('"');
				if (file.Length > 0) claims.Add((file, applies(section), $"`[{section.header}]` of '{this.where}'"));
			}
		}
	}

	private Section? findSection(string header)
	{
		foreach (var section in this.sections)
		{
			if (section.header == header) return section;
		}
		return null;
	}

	private static bool applies(Section section)
	{
		foreach (var option in section.options)
		{
			if (!Target.isOn(option)) return false;
		}
		return true;
	}

	// The value of `key` in the section `section` that applies to this build. A key in two sections that both apply
	// is an error: nothing is merged, and neither wins.
	public string? getValue(string section, string key)
	{
		Section? found = null;
		foreach (var candidate in this.sections)
		{
			if (candidate.name != section || !candidate.values.ContainsKey(key) || !applies(candidate)) continue;
			if (found != null)
				throw new Compiler.Error($"The key `{key}` is given in `[{found.header}]` and in `[{candidate.header}]` of '{this.where}', and both apply to this build ({Target.name}). Give it in one of them.");
			found = candidate;
		}
		return found == null ? null : found.values[key];
	}

	public List<string>? getValueList(string section, string key)
	{
		var rawValue = this.getValue(section, key);
		if (string.IsNullOrEmpty(rawValue)) return null;

		var result = new List<string>();
		foreach (var part in rawValue.Split(','))
		{
			var item = part.Trim();
			if (item.Length > 0) result.Add(item);
		}
		return result;
	}
}
