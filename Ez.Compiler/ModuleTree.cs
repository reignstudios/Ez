namespace Ez;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

// What `tree.ini` holds about one source file that has been parsed.
internal sealed class TreeFile
{
	internal string path = "";
	internal DateTime time;
	internal long size;
	internal string module = "";   // The module the file is part of.
	internal string embedded = ""; // The `module Name { }` blocks it declares, with their nesting: `A, A.B`.
	internal bool entry;           // True when it declares `init main()`.
	internal bool hasConfig;       // The `.ini` beside it, if any.
	internal DateTime configTime;
	internal long configSize;
}

internal sealed class TreeFolder
{
	internal string path = "";
	internal DateTime stamp; // The newest time of the source and `.ini` files in it and below it.
}

// The module directory of a working folder, kept in `cache/tree.ini`.
//
// It records the source files that have been parsed, with the time and size they had, and for every folder a stamp
// that is raised to the newest time below it. A file is unchanged when its time and size are both equal to the
// record, so a restored older file counts as changed. An editor changes neither the time of the folder a file is
// in nor of the folders above, which is why the stamps are computed here.
//
// Today the records answer one question without opening files: which top-level module declares the entry point.
// The stamps are what a later cache of parsed or resolved modules will be keyed on.
internal static class ModuleTree
{
	internal const string fileName = "tree.ini";
	private const string formatLine = "format=1";

	private const string packageKind = "package";
	private const string folderKind = "folder";
	private const string fileKind = "file";

	private static string loadedPath = "";
	private static readonly Dictionary<string, DateTime> packages = new(ModuleLoader.pathComparer); // Path -> stamp.
	private static readonly Dictionary<string, TreeFolder> folders = new(ModuleLoader.pathComparer);
	private static readonly Dictionary<string, TreeFile> files = new(ModuleLoader.pathComparer);

	private static string timeText(DateTime time)
	{
		return time.ToString("O", CultureInfo.InvariantCulture);
	}

	private static DateTime parseTime(string text)
	{
		return DateTime.ParseExact(text, "O", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
	}

	internal static void clear()
	{
		loadedPath = "";
		packages.Clear();
		folders.Clear();
		files.Clear();
	}

	// Reads `path`. A missing file, another format number or any line that does not parse gives an empty tree,
	// which the build then fills again.
	internal static void load(string path)
	{
		if (loadedPath.Length != 0 && ModuleLoader.pathComparer.Equals(loadedPath, path)) return;

		clear();
		loadedPath = path;

		string[] lines;
		try { lines = File.ReadAllLines(path); }
		catch (IOException) { return; }
		catch (UnauthorizedAccessException) { return; }

		try
		{
			if (!read(lines)) clear();
		}
		catch (FormatException) { clear(); }
		catch (OverflowException) { clear(); }
		loadedPath = path;
	}

	private static bool read(string[] lines)
	{
		if (lines.Length == 0 || lines[0].Trim() != formatLine) return false;

		string kind = "";
		string key = "";
		TreeFolder? folder = null;
		TreeFile? file = null;

		for (var i = 1; i < lines.Length; ++i)
		{
			var line = lines[i].Trim();
			if (line.Length == 0) continue;

			if (line[0] == '[')
			{
				var space = line.IndexOf(' ');
				if (space < 0 || line[line.Length - 1] != ']') return false;
				kind = line.Substring(1, space - 1);
				key = line.Substring(space + 1, line.Length - space - 2);
				if (key.Length == 0) return false;

				folder = null;
				file = null;
				switch (kind)
				{
					case packageKind: packages[key] = default; break;
					case folderKind:
						folder = new TreeFolder { path = key };
						folders[key] = folder;
						break;
					case fileKind:
						file = new TreeFile { path = key };
						files[key] = file;
						break;
					default: return false;
				}
				continue;
			}

			var equal = line.IndexOf('=');
			if (equal <= 0 || kind.Length == 0) return false;
			var name = line.Substring(0, equal);
			var value = line.Substring(equal + 1);

			if (kind == packageKind)
			{
				if (name != "stamp") return false;
				packages[key] = parseTime(value);
			}
			else if (folder != null)
			{
				if (name != "stamp") return false;
				folder.stamp = parseTime(value);
			}
			else if (file != null)
			{
				switch (name)
				{
					case "time": file.time = parseTime(value); break;
					case "size": file.size = long.Parse(value, CultureInfo.InvariantCulture); break;
					case "module": file.module = value; break;
					case "embedded": file.embedded = value; break;
					case "entry":
						if (value != "yes" && value != "no") return false;
						file.entry = value == "yes";
						break;
					case "config":
						var space = value.IndexOf(' ');
						if (space < 0) return false;
						file.hasConfig = true;
						file.configTime = parseTime(value.Substring(0, space));
						file.configSize = long.Parse(value.Substring(space + 1), CultureInfo.InvariantCulture);
						break;
					default: return false;
				}
			}
		}
		return true;
	}

	// The record of a source file, when the file still has the time and size it was parsed with.
	internal static TreeFile? findUnchanged(FolderEntry source)
	{
		if (!files.TryGetValue(source.path, out var file)) return null;
		if (file.time != source.time || file.size != source.size) return null;
		return file;
	}

	// Records a source file that has just been parsed.
	internal static void record(FolderEntry source, string module, string embedded, bool entry, FolderEntry? config)
	{
		var file = new TreeFile
		{
			path = source.path,
			time = source.time,
			size = source.size,
			module = module,
			embedded = embedded,
			entry = entry
		};
		if (config != null)
		{
			file.hasConfig = true;
			file.configTime = config.time;
			file.configSize = config.size;
		}
		files[source.path] = file;
	}

	// Brings the tree in line with the folders that were listed in this run: drops the records of files that
	// changed or are gone, and raises the stamps of the listed folders and of their packages.
	internal static void update(Dictionary<string, FolderListing> listings, List<Package> registered)
	{
		var roots = new HashSet<string>(ModuleLoader.pathComparer);
		foreach (var package in registered)
		{
			roots.Add(package.path);
		}

		// A package that is not part of this run stays, unless its folder is gone.
		var goneRoots = new List<string>();
		foreach (var root in packages.Keys)
		{
			if (!roots.Contains(root) && !Directory.Exists(root)) goneRoots.Add(root);
		}
		foreach (var root in goneRoots)
		{
			packages.Remove(root);
		}
		var known = new HashSet<string>(packages.Keys, ModuleLoader.pathComparer);
		foreach (var root in roots)
		{
			known.Add(root);
		}

		// True when `path` is a folder that a listing of its parent, or of a folder above, no longer shows,
		// or that is not inside any package.
		bool isGone(string path)
		{
			for (string? current = path; current != null; )
			{
				if (known.Contains(current)) return false;
				var parent = Path.GetDirectoryName(current);
				if (parent != null && listings.TryGetValue(parent, out var listing))
				{
					var found = false;
					foreach (var child in listing.folders)
					{
						if (ModuleLoader.pathComparer.Equals(child.path, current)) found = true;
					}
					if (!found) return true;
				}
				current = parent;
			}
			return true;
		}

		var dropped = new List<string>();
		foreach (var file in files.Values)
		{
			var folder = Path.GetDirectoryName(file.path);
			if (folder == null || isGone(folder))
			{
				dropped.Add(file.path);
				continue;
			}
			if (!listings.TryGetValue(folder, out var listing)) continue; // Not looked at in this run.

			var unchanged = false;
			foreach (var source in listing.sources)
			{
				if (ModuleLoader.pathComparer.Equals(source.path, file.path) && source.time == file.time && source.size == file.size)
					unchanged = true;
			}
			if (!unchanged) dropped.Add(file.path);
		}
		foreach (var path in dropped)
		{
			files.Remove(path);
		}

		dropped.Clear();
		foreach (var folder in folders.Keys)
		{
			if (isGone(folder)) dropped.Add(folder);
		}
		foreach (var path in dropped)
		{
			folders.Remove(path);
		}

		// Raise the stamps, the deepest folders first, so a folder sees the new stamps of the folders in it.
		var listed = new List<FolderListing>(listings.Values);
		listed.Sort((a, b) => b.path.Length.CompareTo(a.path.Length));
		foreach (var listing in listed)
		{
			if (isGone(listing.path)) continue;

			DateTime stamp = default;
			foreach (var source in listing.sources)
			{
				if (source.time > stamp) stamp = source.time;
			}
			foreach (var config in listing.configs.Values)
			{
				if (config.time > stamp) stamp = config.time;
			}
			foreach (var child in listing.folders)
			{
				if (folders.TryGetValue(child.path, out var below) && below.stamp > stamp) stamp = below.stamp;
			}

			folders[listing.path] = new TreeFolder { path = listing.path, stamp = stamp };
		}

		foreach (var root in roots)
		{
			DateTime stamp = default;
			if (folders.TryGetValue(root, out var folder)) stamp = folder.stamp;
			packages[root] = stamp;
		}
	}

	// Writes the tree to `path`, in a fixed order, and only when the file would change.
	internal static void save(string path)
	{
		var text = new StringBuilder();
		text.Append(formatLine).Append('\n');

		var paths = new List<string>(packages.Keys);
		paths.Sort(StringComparer.Ordinal);
		foreach (var key in paths)
		{
			text.Append("\n[").Append(packageKind).Append(' ').Append(key).Append("]\n");
			text.Append("stamp=").Append(timeText(packages[key])).Append('\n');
		}

		paths = new List<string>(folders.Keys);
		paths.Sort(StringComparer.Ordinal);
		foreach (var key in paths)
		{
			var folder = folders[key];
			text.Append("\n[").Append(folderKind).Append(' ').Append(key).Append("]\n");
			text.Append("stamp=").Append(timeText(folder.stamp)).Append('\n');
		}

		paths = new List<string>(files.Keys);
		paths.Sort(StringComparer.Ordinal);
		foreach (var key in paths)
		{
			var file = files[key];
			text.Append("\n[").Append(fileKind).Append(' ').Append(key).Append("]\n");
			text.Append("time=").Append(timeText(file.time)).Append('\n');
			text.Append("size=").Append(file.size.ToString(CultureInfo.InvariantCulture)).Append('\n');
			text.Append("module=").Append(file.module).Append('\n');
			if (file.embedded.Length != 0) text.Append("embedded=").Append(file.embedded).Append('\n');
			text.Append("entry=").Append(file.entry ? "yes" : "no").Append('\n');
			if (file.hasConfig)
				text.Append("config=").Append(timeText(file.configTime)).Append(' ').Append(file.configSize.ToString(CultureInfo.InvariantCulture)).Append('\n');
		}

		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		BuildPlan.writeTextIfChanged(path, text.ToString());
	}
}
