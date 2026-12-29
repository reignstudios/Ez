namespace Ez;

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

// `ez guide <term>`: prints where a term of Ez is explained, specified and handled by the compiler.
//
// The terms are the records of `Ez.Design/Terminology/*.ini` (its README.md has the format). A record holds no
// rule, only references, so all that can be wrong with it is where it points, and `ez guide -check` finds that.
static class Guide
{
	private sealed class Term
	{
		internal string kind = "";
		internal string name = "";
		internal string sign = "";
		internal string desc = "";
		internal string[] also = [];
		internal string[] docs = [];
		internal string[] spec = [];
		internal string[] code = [];
		internal string[] see = [];
		internal string where = ""; // File and line, for messages.
	}

	private static readonly List<Term> terms = new();
	private static string designPath = "";
	private static string repositoryPath = ""; // The folder that holds `Ez.Design`; `Code` is relative to it.

	internal static int run(string[] args)
	{
		var words = new List<string>();
		var check = false;
		var text = false;
		for (var i = 1; i < args.Length; ++i)
		{
			switch (args[i])
			{
				case "-check": check = true; break;
				case "-text": text = true; break;
				case "-h":
				case "-help":
					printHelp();
					return 0;
				default:
					// An option of the driver is looked up as the word it is: `ez guide -reparse`.
					if (args[i].TrimStart('-').Length != 0) words.Add(args[i].TrimStart('-'));
					break;
			}
		}

		findDesign();
		load();

		if (check) return runCheck();
		if (words.Count == 0)
		{
			printList();
			return 0;
		}

		// All the words together are one term (`free scope`); otherwise each word is a term.
		var joined = find(string.Join(" ", words));
		if (joined != null)
		{
			print(joined, text);
			return 0;
		}

		var result = 0;
		for (var i = 0; i < words.Count; ++i)
		{
			if (i != 0) Console.WriteLine();
			var term = find(words[i]);
			if (term != null)
			{
				print(term, text);
				continue;
			}

			Console.WriteLine("Invalid Term");
			Console.WriteLine($"Term = {words[i]}");
			var near = nearTerms(words[i]);
			if (near.Count != 0) Console.WriteLine($"Near = {string.Join(", ", near)}");
			result = 1;
		}
		return result;
	}

	private static void printHelp()
	{
		Console.WriteLine();
		Console.WriteLine("  Prints where a term of Ez is explained, specified and handled by the compiler.");
		Console.WriteLine();
		Console.WriteLine("   $ ez guide <term>..  -- A term is a plain word: struct, weak, autoCast, freeScope.");
		Console.WriteLine("   $ ez guide <term> -text  -- Print the sections of the specification too, so no file needs reading.");
		Console.WriteLine("   $ ez guide           -- List every term.");
		Console.WriteLine("   $ ez guide -check    -- Check every reference of `Ez.Design/Terminology`.");
		Console.WriteLine();
		Console.WriteLine("  Prints `Invalid Term` and exits with 1 when there is no such term.");
		Console.WriteLine();
	}

	// --- Finding and reading the terms ---

	// `Ez.Design` is the folder `EZDESIGN` names, or the one beside the library, or the first above this program.
	private static void findDesign()
	{
		var tried = new StringBuilder();

		var named = Environment.GetEnvironmentVariable("EZDESIGN");
		if (!string.IsNullOrEmpty(named))
		{
			if (useDesign(named)) return;
			tried.Append($"\n  EZDESIGN: '{named}'");
		}

		var library = Environment.GetEnvironmentVariable("EZLIB");
		if (!string.IsNullOrEmpty(library))
		{
			var beside = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(library).TrimEnd('/', '\\')) ?? "", "Ez.Design");
			if (useDesign(beside)) return;
			tried.Append($"\n  beside EZLIB: '{beside}'");
		}

		var folder = new DirectoryInfo(AppContext.BaseDirectory);
		while (folder != null)
		{
			if (useDesign(Path.Combine(folder.FullName, "Ez.Design"))) return;
			folder = folder.Parent;
		}
		tried.Append($"\n  above the compiler: '{AppContext.BaseDirectory}'");

		throw new Exception($"`ez guide` found no `Ez.Design` folder with a `Terminology` folder. Tried:{tried}");
	}

	private static bool useDesign(string path)
	{
		if (!Directory.Exists(Path.Combine(path, "Terminology"))) return false;
		designPath = Path.GetFullPath(path).TrimEnd('/', '\\');
		repositoryPath = Path.GetDirectoryName(designPath) ?? designPath;
		return true;
	}

	private static void load()
	{
		var files = Directory.GetFiles(Path.Combine(designPath, "Terminology"), "*.ini");
		Array.Sort(files, StringComparer.Ordinal);
		foreach (var file in files)
		{
			// The kind of a term is the name of its file without the plural: `Keywords.ini` holds each `Keyword`.
			var kind = Path.GetFileNameWithoutExtension(file);
			if (kind.EndsWith('s')) kind = kind.Substring(0, kind.Length - 1);

			Term? term = null;
			var lines = File.ReadAllLines(file);
			for (var i = 0; i < lines.Length; ++i)
			{
				var line = lines[i].Trim();
				if (line.Length == 0 || line[0] == '#') continue;
				var where = $"{Path.GetFileName(file)}:{i + 1}";

				if (line[0] == '[')
				{
					if (!line.EndsWith(']')) throw new Exception($"{where}: a header is `[name]`.");
					term = new Term { kind = kind, name = line.Substring(1, line.Length - 2).Trim(), where = where };
					terms.Add(term);
					continue;
				}

				var equal = line.IndexOf('=');
				if (equal < 0 || term == null) throw new Exception($"{where}: expected `Key = value` under a `[name]`.");
				var key = line.Substring(0, equal).Trim();
				var value = line.Substring(equal + 1).Trim();
				switch (key)
				{
					case "Sign": term.sign = value; break;
					case "Desc": term.desc = value; break;
					case "Also": term.also = splitList(value); break;
					case "Docs": term.docs = splitList(value); break;
					case "Spec": term.spec = splitList(value); break;
					case "Code": term.code = splitList(value); break;
					case "See": term.see = splitList(value); break;
					default: throw new Exception($"{where}: `{key}` is not a key of a term.");
				}
			}
		}
	}

	private static string[] splitList(string value)
	{
		var parts = value.Split(',');
		var list = new List<string>();
		foreach (var part in parts)
		{
			var item = part.Trim();
			if (item.Length != 0) list.Add(item);
		}
		return list.ToArray();
	}

	// --- Lookup ---

	// By name, then by name without regard to case, then by another name of the term, then by its sign.
	private static Term? find(string word)
	{
		foreach (var term in terms)
		{
			if (term.name == word) return term;
		}
		foreach (var term in terms)
		{
			if (string.Equals(term.name, word, StringComparison.OrdinalIgnoreCase)) return term;
		}
		foreach (var term in terms)
		{
			foreach (var other in term.also)
			{
				if (string.Equals(other, word, StringComparison.OrdinalIgnoreCase)) return term;
			}
		}
		foreach (var term in terms)
		{
			if (term.sign.Length != 0 && term.sign == word) return term;
		}
		return null;
	}

	// Up to five names that are close to a word that is no term.
	private static List<string> nearTerms(string word)
	{
		var lower = word.ToLowerInvariant();
		var found = new List<string>();
		var distances = new List<int>();
		foreach (var term in terms)
		{
			var best = nearness(lower, term.name.ToLowerInvariant());
			foreach (var other in term.also)
			{
				var next = nearness(lower, other.ToLowerInvariant());
				if (next < best) best = next;
			}
			if (best > 2) continue;

			// Kept in order of distance.
			var at = 0;
			while (at < distances.Count && distances[at] <= best) at += 1;
			distances.Insert(at, best);
			found.Insert(at, term.name);
		}
		if (found.Count > 5) found.RemoveRange(5, found.Count - 5);
		return found;
	}

	// 0 to 2 for a near word, more for a far one: the edits between them, and 1 when one starts with the other.
	private static int nearness(string word, string name)
	{
		if (word.Length >= 3 && (name.StartsWith(word, StringComparison.Ordinal) || word.StartsWith(name, StringComparison.Ordinal))) return 1;
		if (word.Length >= 4 && name.Contains(word, StringComparison.Ordinal)) return 2;
		if (Math.Abs(word.Length - name.Length) > 2) return 9;

		var previous = new int[name.Length + 1];
		var current = new int[name.Length + 1];
		for (var j = 0; j <= name.Length; ++j) previous[j] = j;
		for (var i = 1; i <= word.Length; ++i)
		{
			current[0] = i;
			for (var j = 1; j <= name.Length; ++j)
			{
				var cost = word[i - 1] == name[j - 1] ? 0 : 1;
				var value = previous[j - 1] + cost;
				if (previous[j] + 1 < value) value = previous[j] + 1;
				if (current[j - 1] + 1 < value) value = current[j - 1] + 1;
				current[j] = value;
			}
			var swap = previous;
			previous = current;
			current = swap;
		}
		var distance = previous[name.Length];
		// A short word is near only when one letter differs.
		if (word.Length <= 3 && distance > 1) return 9;
		return distance;
	}

	// --- Output ---

	private static void print(Term term, bool withText)
	{
		var sections = new List<string>();
		Console.WriteLine($"[{term.kind}]");
		Console.WriteLine($"Term = {term.name}");
		if (term.sign.Length != 0) Console.WriteLine($"Sign = {term.sign}");
		Console.WriteLine($"Desc = \"{term.desc}\"");
		foreach (var docs in term.docs)
		{
			Console.WriteLine($"Docs = \"{slashes(Path.Combine(designPath, "Documentation", docs))}\"");
		}
		foreach (var spec in term.spec)
		{
			splitAnchor(spec, out var file, out var anchor);
			var path = Path.Combine(designPath, "Specification", file);
			var lines = "";
			// The lines are read from the file now, so they are right whatever was edited since.
			if (anchor.Length != 0 && File.Exists(path))
			{
				var fileLines = File.ReadAllLines(path);
				if (findSection(fileLines, anchor, out var first, out var last))
				{
					lines = $" (lines {first}-{last})";
					if (withText)
					{
						var section = new StringBuilder();
						section.Append($"--- {file}#{anchor} (lines {first}-{last}) ---\n");
						for (var i = first; i <= last; ++i) section.Append(fileLines[i - 1]).Append('\n');
						sections.Add(section.ToString());
					}
				}
			}
			Console.WriteLine($"Spec = \"{slashes(path)}{(anchor.Length != 0 ? "#" + anchor : "")}\"{lines}");
		}
		foreach (var code in term.code)
		{
			// Only where the compiler's source is on this machine.
			var path = Path.Combine(repositoryPath, code);
			if (File.Exists(path)) Console.WriteLine($"Code = \"{slashes(path)}\"");
		}
		if (term.see.Length != 0) Console.WriteLine($"See  = {string.Join(", ", term.see)}");

		// `-text`: the sections themselves, so that no file needs to be read.
		foreach (var section in sections)
		{
			Console.WriteLine();
			Console.Write(section);
		}
	}

	private static void printList()
	{
		var width = 0;
		foreach (var term in terms)
		{
			if (term.name.Length > width) width = term.name.Length;
		}
		foreach (var term in terms)
		{
			var line = $"{term.name.PadRight(width)}  {term.kind.PadRight(9)}";
			if (term.sign.Length != 0) line += "  " + term.sign;
			Console.WriteLine(line.TrimEnd());
		}
	}

	private static string slashes(string path)
	{
		return Path.GetFullPath(path).Replace('\\', '/');
	}

	private static void splitAnchor(string reference, out string file, out string anchor)
	{
		var hash = reference.IndexOf('#');
		if (hash < 0)
		{
			file = reference;
			anchor = "";
			return;
		}
		file = reference.Substring(0, hash);
		anchor = reference.Substring(hash + 1);
	}

	// --- Sections of a Markdown file ---

	// The level of a heading line (`## Name` is 2), or 0 for another line.
	private static int headingLevel(string line)
	{
		var level = 0;
		while (level < line.Length && line[level] == '#') level += 1;
		if (level == 0 || level >= line.Length || line[level] != ' ') return 0;
		return level;
	}

	// The anchor of a heading as the website and the documentation links write it: lower case, letters, digits,
	// `-` and `_` kept, each space a `-`, everything else left out.
	internal static string anchorOf(string heading)
	{
		var text = new StringBuilder();
		foreach (var letter in heading.Trim().ToLowerInvariant())
		{
			if (char.IsLetterOrDigit(letter) || letter == '-' || letter == '_') text.Append(letter);
			else if (letter == ' ') text.Append('-');
		}
		return text.ToString();
	}

	// The lines of the section with this anchor, counted from 1: from its heading to the line before the next
	// heading of the same level or above. Lines inside a code block are not headings.
	private static bool findSection(string[] lines, string anchor, out int first, out int last)
	{
		first = 0;
		last = 0;
		var level = 0;
		var inCode = false;
		for (var i = 0; i < lines.Length; ++i)
		{
			if (lines[i].TrimStart().StartsWith("```", StringComparison.Ordinal)) inCode = !inCode;
			if (inCode) continue;

			var lineLevel = headingLevel(lines[i]);
			if (lineLevel == 0) continue;

			if (first == 0)
			{
				if (anchorOf(lines[i].Substring(lineLevel)) != anchor) continue;
				first = i + 1;
				level = lineLevel;
			}
			else if (lineLevel <= level)
			{
				last = i;
				break;
			}
		}
		if (first == 0) return false;
		if (last == 0) last = lines.Length;
		while (last > first && lines[last - 1].Trim().Length == 0) last -= 1;
		return true;
	}

	// --- `ez guide -check` ---

	private static readonly List<string> problems = new();
	private static readonly Dictionary<string, string[]> fileCache = new();

	private static string[]? readLines(string path)
	{
		if (fileCache.TryGetValue(path, out var lines)) return lines;
		if (!File.Exists(path)) return null;
		lines = File.ReadAllLines(path);
		fileCache[path] = lines;
		return lines;
	}

	// Says what is wrong with a reference into the specification, or null.
	private static string? checkSpec(string reference)
	{
		splitAnchor(reference, out var file, out var anchor);
		var lines = readLines(Path.Combine(designPath, "Specification", file));
		if (lines == null) return $"no file `Specification/{file}`";
		if (anchor.Length != 0 && !findSection(lines, anchor, out _, out _)) return $"no heading `#{anchor}` in `Specification/{file}`";
		return null;
	}

	private static int runCheck()
	{
		var names = new Dictionary<string, Term>(StringComparer.OrdinalIgnoreCase);
		foreach (var term in terms)
		{
			if (term.name.Length == 0) problems.Add($"{term.where}: a term without a name.");
			foreach (var letter in term.name)
			{
				if (!char.IsLetterOrDigit(letter)) { problems.Add($"{term.where}: `{term.name}` is not a plain word. A symbol goes in `Sign`."); break; }
			}
			if (term.desc.Length == 0) problems.Add($"{term.where}: `{term.name}` has no `Desc`.");
			if (term.docs.Length == 0 && term.spec.Length == 0) problems.Add($"{term.where}: `{term.name}` has neither `Docs` nor `Spec`.");

			if (names.TryGetValue(term.name, out var same)) problems.Add($"{term.where}: `{term.name}` is also a term at {same.where}.");
			else names[term.name] = term;
		}
		foreach (var term in terms)
		{
			foreach (var other in term.also)
			{
				if (names.TryGetValue(other, out var same) && same != term) problems.Add($"{term.where}: `{other}` of `{term.name}` is also a name at {same.where}.");
				else names[other] = term;
			}
		}

		var pagesUsed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (var term in terms)
		{
			foreach (var docs in term.docs)
			{
				pagesUsed.Add(docs.Replace('\\', '/'));
				if (!File.Exists(Path.Combine(designPath, "Documentation", docs))) problems.Add($"{term.where}: `{term.name}` names no file `Documentation/{docs}`.");
			}
			foreach (var spec in term.spec)
			{
				var wrong = checkSpec(spec);
				if (wrong != null) problems.Add($"{term.where}: `{term.name}` names {wrong}.");
			}
			foreach (var see in term.see)
			{
				if (find(see) == null) problems.Add($"{term.where}: `See` of `{term.name}` names `{see}`, which is no term.");
			}
		}

		checkIndex("KeywordIndex.md");
		checkIndex("AttributeIndex.md");
		var notes = checkPages(pagesUsed);

		// What needs the compiler's source: skipped on a machine that has only `Ez.Design`.
		var hasSource = Directory.Exists(Path.Combine(repositoryPath, "Ez.Compiler"));
		if (hasSource)
		{
			foreach (var term in terms)
			{
				foreach (var code in term.code)
				{
					if (!File.Exists(Path.Combine(repositoryPath, code))) problems.Add($"{term.where}: `{term.name}` names no file `{code}`.");
				}
			}
			checkKeywords();
			checkErrorGuides();
			checkAgents();
		}

		foreach (var problem in problems) Console.WriteLine(problem);
		foreach (var note in notes) Console.WriteLine($"Note: {note}");
		Console.WriteLine($"=== {terms.Count} terms, {problems.Count} problems{(hasSource ? "" : " (no compiler source here: `Code`, keywords and AGENTS.md not checked)")} ===");
		return problems.Count == 0 ? 0 : 1;
	}

	// Every linked entry of an index page has a term, and the term names the page the entry links to.
	private static void checkIndex(string page)
	{
		var lines = readLines(Path.Combine(designPath, "Documentation", page));
		if (lines == null)
		{
			problems.Add($"No `Documentation/{page}`.");
			return;
		}
		for (var i = 0; i < lines.Length; ++i)
		{
			var line = lines[i];
			if (!line.StartsWith("| [`", StringComparison.Ordinal)) continue;
			var close = line.IndexOf("](", StringComparison.Ordinal);
			var end = close < 0 ? -1 : line.IndexOf(')', close);
			if (end < 0) continue;
			var signs = line.Substring(3, close - 3);
			var link = line.Substring(close + 2, end - close - 2);
			if (!link.EndsWith(".md", StringComparison.Ordinal) || link.StartsWith("..", StringComparison.Ordinal)) continue;

			// `true`, `false` and `T*`, `T[]` are two entries in one cell.
			foreach (var part in signs.Split("`, `"))
			{
				var sign = part.Trim('`', ' ');
				var term = findEntry(sign);
				if (term == null)
				{
					problems.Add($"{page}:{i + 1}: `{sign}` has no term.");
					continue;
				}
				var named = false;
				foreach (var docs in term.docs)
				{
					if (string.Equals(docs.Replace('\\', '/'), link, StringComparison.OrdinalIgnoreCase)) named = true;
				}
				if (!named) problems.Add($"{page}:{i + 1}: `{sign}` links to `{link}`, and the term `{term.name}` ({term.where}) does not name that page.");
			}
		}
	}

	// The term of an index entry: by its sign, by its name, or by the word after `@` (`@autoCast(Target)`).
	private static Term? findEntry(string sign)
	{
		foreach (var term in terms)
		{
			if (term.sign == sign || term.name == sign || term.sign.Trim('`') == sign) return term;
		}
		var at = sign.IndexOf('@');
		if (at < 0) return null;
		var end = at + 1;
		while (end < sign.Length && char.IsLetterOrDigit(sign[end])) end += 1;
		var word = sign.Substring(at + 1, end - at - 1);
		foreach (var term in terms)
		{
			if (term.name == word) return term;
		}
		return null;
	}

	// Every link of a documentation page into the specification leads to a heading. Returns the pages no term names.
	private static List<string> checkPages(HashSet<string> pagesUsed)
	{
		var notes = new List<string>();
		var root = Path.Combine(designPath, "Documentation");
		var pages = Directory.GetFiles(root, "*.md", SearchOption.AllDirectories);
		Array.Sort(pages, StringComparer.Ordinal);
		foreach (var path in pages)
		{
			var relative = Path.GetRelativePath(root, path).Replace('\\', '/');
			var lines = File.ReadAllLines(path);
			for (var i = 0; i < lines.Length; ++i)
			{
				var at = 0;
				while (true)
				{
					at = lines[i].IndexOf("Specification/", at, StringComparison.Ordinal);
					if (at < 0) break;
					var start = at + "Specification/".Length;
					at = start;
					// Only a link target: `](../Specification/File.md#anchor)`.
					var open = lines[i].LastIndexOf("](", start, StringComparison.Ordinal);
					var end = lines[i].IndexOf(')', start);
					if (open < 0 || end < 0 || lines[i].IndexOf(' ', open, start - open) >= 0) continue;
					var reference = lines[i].Substring(start, end - start);
					if (reference.Length == 0) continue;
					var wrong = checkSpec(reference);
					if (wrong != null) problems.Add($"Documentation/{relative}:{i + 1}: a link names {wrong}.");
				}
			}

			var name = Path.GetFileName(path);
			if (name != "index.md" && !pagesUsed.Contains(relative)) notes.Add($"no term names `Documentation/{relative}`.");
		}
		return notes;
	}

	// Every keyword of the lexer (`public const string structKeyword = "struct";`) has a term.
	private static void checkKeywords()
	{
		var lines = readLines(Path.Combine(repositoryPath, "Ez.Compiler", "Syntax", "Lexer.cs"));
		if (lines == null) return;
		foreach (var line in lines)
		{
			var at = line.IndexOf("Keyword = \"", StringComparison.Ordinal);
			if (at < 0) continue;
			var start = at + "Keyword = \"".Length;
			var end = line.IndexOf('"', start);
			if (end < 0) continue;
			var word = line.Substring(start, end - start);
			var found = false;
			foreach (var term in terms)
			{
				if (term.name == word) found = true;
			}
			if (!found) problems.Add($"Lexer.cs: the keyword `{word}` has no term.");
		}
	}

	// Every term a compiler error names (`Compiler.guide("take")`) is a term.
	private static void checkErrorGuides()
	{
		var files = Directory.GetFiles(Path.Combine(repositoryPath, "Ez.Compiler"), "*.cs", SearchOption.AllDirectories);
		foreach (var file in files)
		{
			if (file.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar) || file.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar)) continue;
			var lines = File.ReadAllLines(file);
			for (var i = 0; i < lines.Length; ++i)
			{
				var at = 0;
				while (true)
				{
					at = lines[i].IndexOf("guide(\"", at, StringComparison.Ordinal);
					if (at < 0) break;
					var start = at + "guide(\"".Length;
					at = start;
					var end = lines[i].IndexOf('"', start);
					if (end < 0) break;
					var word = lines[i].Substring(start, end - start);
					var found = false;
					foreach (var term in terms)
					{
						if (term.name == word) found = true;
					}
					if (!found) problems.Add($"{Path.GetFileName(file)}:{i + 1}: an error names `ez guide {word}`, which is no term.");
				}
			}
		}
	}

	// The `AGENTS.md` of the repository holds the block `ez init` writes, word for word.
	private static void checkAgents()
	{
		var path = Path.Combine(repositoryPath, "AGENTS.md");
		if (!File.Exists(path)) return;
		var text = File.ReadAllText(path).Replace("\r\n", "\n");
		if (!text.Contains(Init.block)) problems.Add("AGENTS.md: the block between `<!-- ez:begin -->` and `<!-- ez:end -->` is not the one `ez init` writes. Run `ez init` to print it.");
	}
}
