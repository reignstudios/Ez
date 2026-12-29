namespace Ez;

using System;
using System.Collections.Generic;
using System.IO;

// One file or sub-folder of a listed folder.
internal sealed class FolderEntry
{
	internal string name = "";
	internal string path = "";
	internal string[] segments = []; // The module names the entry's name stands for: `A.B-x.z` is `A`, `B`.
	internal DateTime time;
	internal long size;
}

// What one folder holds, read with a single listing call.
internal sealed class FolderListing
{
	internal string path = "";
	internal readonly List<FolderEntry> sources = new(); // `.z` files, in name order.
	internal readonly List<FolderEntry> folders = new(); // Sub-folders that can hold modules, in name order.
	internal readonly Dictionary<string, FolderEntry> configs = new(ModuleLoader.pathComparer); // `.ini` files by name.
}

// Finds the files of a module and loads modules the first time something can name them.
//
// A module is loaded whole: all its files are read and parsed, its `.ini` files are read, and every UpperCase word
// in its source is noted. A child of a loaded module is loaded once a word with its name has been noted anywhere,
// so a module that no loaded module can name is never read. With `loadAll` every module of every package is loaded.
internal static class ModuleLoader
{
	// Folders that hold build output by default; they are never searched for modules.
	// The cache can hold generated `.z` files, which must not be read back as source.
	internal const string defaultBuildName = "bin";
	internal const string defaultCacheName = "cache";

	private const string sourceExtension = ".z";
	private const string configExtension = ".ini";

	internal static readonly StringComparer pathComparer =
		OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

	internal static bool loadAll;

	private static readonly Dictionary<string, FolderListing> listings = new(pathComparer);
	private static readonly List<Package> registered = new(); // In the order they were registered.
	private static readonly HashSet<string> seenWords = new();
	private static readonly Dictionary<string, List<Module>> candidateOwners = new(); // Child name -> loaded modules with an unloaded child of that name.
	private static readonly Queue<PendingChild> pending = new();

	private struct PendingChild
	{
		internal Module owner;
		internal string name;
	}

	// --- Names

	// A module name is an UpperCase word: an upper-case letter, then letters, digits and `_`.
	internal static bool isModuleName(string name)
	{
		if (name.Length == 0 || !Lexer.inCharacterSet(name[0], Lexer.UpperCaseWordChars)) return false;
		for (var i = 1; i < name.Length; ++i)
		{
			if (!Lexer.inCharacterSet(name[i], Lexer.WordChars)) return false;
		}
		return true;
	}

	// The module names a file or folder name stands for, or null when one of them is not a module name.
	// A `.` splits the name, and the text after the first `-` of a part is not part of the module name.
	private static string[]? moduleSegments(string name)
	{
		var segments = name.Split('.');
		for (var i = 0; i < segments.Length; ++i)
		{
			var cut = segments[i].IndexOf('-');
			if (cut >= 0) segments[i] = segments[i].Substring(0, cut);
			if (!isModuleName(segments[i])) return null;
		}
		return segments;
	}

	// The order files are read in and modules are kept in, the same on every file system.
	internal static int compareNames(string a, string b)
	{
		var result = string.CompareOrdinal(a.ToUpperInvariant(), b.ToUpperInvariant());
		if (result != 0) return result;
		return string.CompareOrdinal(a, b);
	}

	// True when `path[index..]` starts with `segments`.
	private static bool startsWith(string[] path, int index, string[] segments)
	{
		if (segments.Length > path.Length - index) return false;
		for (var i = 0; i < segments.Length; ++i)
		{
			if (path[index + i] != segments[i]) return false;
		}
		return true;
	}

	// True when `segments` starts with `path[index..]`.
	private static bool continues(string[] path, int index, string[] segments)
	{
		var remaining = path.Length - index;
		if (segments.Length < remaining) return false;
		for (var i = 0; i < remaining; ++i)
		{
			if (path[index + i] != segments[i]) return false;
		}
		return true;
	}

	// --- Folders

	internal static FolderListing list(string path)
	{
		if (listings.TryGetValue(path, out var known)) return known;

		var listing = new FolderListing { path = path };
		foreach (var info in new DirectoryInfo(path).EnumerateFileSystemInfos())
		{
			var name = info.Name;
			if ((info.Attributes & FileAttributes.Directory) != 0)
			{
				// A folder that cannot name a module is never searched; `bin` and `cache` are two such folders.
				var segments = moduleSegments(name);
				if (segments == null) continue;
				listing.folders.Add(new FolderEntry { name = name, path = info.FullName, segments = segments, time = info.LastWriteTimeUtc });
			}
			else if (name.EndsWith(sourceExtension, StringComparison.Ordinal))
			{
				var segments = moduleSegments(name.Substring(0, name.Length - sourceExtension.Length));
				if (segments == null)
					throw new Compiler.Error($"A module name must be an UpperCase word, which the name of this file does not give: '{info.FullName}'\n - The text after a `-` in a file name is free; the text before it names the module.");
				listing.sources.Add(new FolderEntry { name = name, path = info.FullName, segments = segments, time = info.LastWriteTimeUtc, size = ((FileInfo)info).Length });
			}
			else if (name.EndsWith(configExtension, StringComparison.Ordinal))
			{
				listing.configs[name] = new FolderEntry { name = name, path = info.FullName, time = info.LastWriteTimeUtc, size = ((FileInfo)info).Length };
			}
		}

		listing.sources.Sort((a, b) => compareNames(a.name, b.name));
		listing.folders.Sort((a, b) => compareNames(a.name, b.name));
		listings[path] = listing;
		return listing;
	}

	private static bool folderHasSources(string path)
	{
		var listing = list(path);
		if (listing.sources.Count != 0) return true;
		foreach (var folder in listing.folders)
		{
			if (folderHasSources(folder.path)) return true;
		}
		return false;
	}

	// The files of module `path`, searched from `folder` where `path[index..]` is still to be matched.
	// A module's files can sit at any depth: `A.B.z`, `A/B.z` and `A/B-x.z` are all module `A.B`.
	private static void collectModuleFiles(string folder, string[] path, int index, List<FolderEntry> files)
	{
		var listing = list(folder);
		var remaining = path.Length - index;
		foreach (var source in listing.sources)
		{
			if (source.segments.Length == remaining && startsWith(path, index, source.segments)) files.Add(source);
		}
		foreach (var child in listing.folders)
		{
			if (child.segments.Length < remaining && startsWith(path, index, child.segments))
				collectModuleFiles(child.path, path, index + child.segments.Length, files);
		}
	}

	// The names of the child modules of module `path` that files and folders can give.
	// A name that only a folder gives is a child only when that folder holds a source file (see `moduleHasContent`).
	private static void collectChildNames(string folder, string[] path, int index, HashSet<string> names)
	{
		var listing = list(folder);
		var remaining = path.Length - index;
		foreach (var source in listing.sources)
		{
			if (source.segments.Length > remaining && continues(path, index, source.segments)) names.Add(source.segments[remaining]);
		}
		foreach (var child in listing.folders)
		{
			if (child.segments.Length > remaining)
			{
				if (continues(path, index, child.segments)) names.Add(child.segments[remaining]);
			}
			else if (startsWith(path, index, child.segments))
			{
				collectChildNames(child.path, path, index + child.segments.Length, names);
			}
		}
	}

	// True when a source file belongs to module `path` or to a module inside it.
	private static bool moduleHasContent(string folder, string[] path, int index)
	{
		var listing = list(folder);
		var remaining = path.Length - index;
		foreach (var source in listing.sources)
		{
			if (continues(path, index, source.segments)) return true;
		}
		foreach (var child in listing.folders)
		{
			if (child.segments.Length >= remaining)
			{
				if (continues(path, index, child.segments) && folderHasSources(child.path)) return true;
			}
			else if (startsWith(path, index, child.segments))
			{
				if (moduleHasContent(child.path, path, index + child.segments.Length)) return true;
			}
		}
		return false;
	}

	// Every module path that a source file below `folder` gives.
	private static void collectAllModulePaths(string folder, string[] prefix, List<string[]> paths)
	{
		var listing = list(folder);
		foreach (var source in listing.sources)
		{
			paths.Add(join(prefix, source.segments));
		}
		foreach (var child in listing.folders)
		{
			collectAllModulePaths(child.path, join(prefix, child.segments), paths);
		}
	}

	private static string[] join(string[] a, string[] b)
	{
		var result = new string[a.Length + b.Length];
		a.CopyTo(result, 0);
		b.CopyTo(result, a.Length);
		return result;
	}

	// --- Packages

	private static Token newNameToken(string name)
	{
		return Token.TypeName(new Source(name));
	}

	// Registers the package folder `path`, once. Only its root folder is listed; no file is read.
	// `dependent` is the package whose `.ini` named it: a package goes before the packages that use it.
	internal static Package registerPackage(string path, Package? dependent)
	{
		path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
		foreach (var known in registered)
		{
			if (pathComparer.Equals(known.path, path)) return known;
		}

		Console.Write("║ ├ ");
		Console.WriteLine(path);

		if (!Directory.Exists(path))
		{
			var dir = Directory.GetCurrentDirectory();
			throw new Compiler.Error($"Failed to add package: Path must be a directory\n - find '{path}'\n - from '{dir}'");
		}

		var pathName = Path.GetFileNameWithoutExtension(path);
		if (string.IsNullOrEmpty(pathName))
		{
			throw new Compiler.Error("Failed to add package: Path name is invalid.");
		}

		var package = new Package(newNameToken("package"), newNameToken(pathName), path);
		package.setDefinition(new CodeScope());
		package.filePath = [];

		// A top-level module name belongs to one package.
		var names = new HashSet<string>();
		collectChildNames(path, package.filePath, 0, names);
		foreach (var other in registered)
		{
			foreach (var name in names)
			{
				if (!other.rootNames.Contains(name)) continue;
				string[] modulePath = [name];
				if (moduleHasContent(path, modulePath, 0) && moduleHasContent(other.path, modulePath, 0))
					throw new Compiler.Error($"The top-level module `{name}` is found in two packages; a top-level module name belongs to one package.\n - '{other.path}'\n - '{path}'");
			}
		}
		package.rootNames = names;

		var packages = new List<Package>(Compiler.packages);
		var position = (dependent == null) ? -1 : packages.IndexOf(dependent);
		if (position < 0) packages.Add(package);
		else packages.Insert(position, package);
		Compiler.packages = packages.ToArray();

		registered.Add(package);
		addChildCandidates(package, names);
		return package;
	}

	// --- Loading

	private static Package packageOf(Module module)
	{
		if (module is Package package) return package;
		return module.ownPackage!;
	}

	private static void addChildCandidates(Module module, HashSet<string> names)
	{
		if (loadAll) return; // Every module is loaded by path.

		foreach (var name in names)
		{
			if (seenWords.Contains(name))
			{
				pending.Enqueue(new PendingChild { owner = module, name = name });
			}
			else
			{
				if (!candidateOwners.TryGetValue(name, out var owners))
				{
					owners = new List<Module>();
					candidateOwners[name] = owners;
				}
				owners.Add(module);
			}
		}
	}

	private static void noteWord(string word)
	{
		if (!seenWords.Add(word)) return;
		if (!candidateOwners.Remove(word, out var owners)) return;
		foreach (var owner in owners)
		{
			pending.Enqueue(new PendingChild { owner = owner, name = word });
		}
	}

	// Loads everything the noted words can name, until nothing new is named.
	internal static void loadPending()
	{
		while (pending.Count != 0)
		{
			var child = pending.Dequeue();
			loadChild(child.owner, child.name);
		}
	}

	// Loads the module at `path` in `package`, and with it every module that encloses it.
	internal static Module? loadPath(Package package, string[] path)
	{
		Module owner = package;
		foreach (var name in path)
		{
			var child = loadChild(owner, name);
			if (child == null) return null;
			owner = child;
		}
		return owner;
	}

	// Applies the claims of a module's configuration files to its files. A file that a section for options claims
	// (`Claims = Window-Linux.z` in `[Ez.Linux]`) is part of the module only when a section that claims it applies:
	// the others are taken out of `files`. A file that nothing claims always stays.
	private static void applyClaims(List<FolderEntry> files)
	{
		var claims = new List<(string file, bool applies, string where)>();
		foreach (var file in files)
		{
			var folder = list(Path.GetDirectoryName(file.path)!);
			if (!folder.configs.TryGetValue(Path.ChangeExtension(file.name, configExtension), out var config)) continue;
			var lines = File.ReadAllLines(config.path);
			if (lines.Length == 0) continue;
			new ConfigFile(lines, folder.path, config.path).collectClaims(claims);
		}
		if (claims.Count == 0) return;

		var claimed = new HashSet<string>(pathComparer);
		var kept = new HashSet<string>(pathComparer);
		foreach (var claim in claims)
		{
			var found = false;
			foreach (var file in files)
			{
				if (pathComparer.Equals(file.name, claim.file)) found = true;
			}
			if (!found)
				throw new Compiler.Error($"`Claims` in {claim.where} names '{claim.file}', which is not a file of the module. A claim is the name of one of the module's own source files.");

			claimed.Add(claim.file);
			if (claim.applies) kept.Add(claim.file);
		}

		for (var i = files.Count - 1; i >= 0; --i)
		{
			if (claimed.Contains(files[i].name) && !kept.Contains(files[i].name)) files.RemoveAt(i);
		}
	}

	// Loads the child module `name` of the loaded module `owner`, or returns null when no source file gives one.
	private static Module? loadChild(Module owner, string name)
	{
		if (owner.filePath == null) return null; // A `module Name { }` block has no modules in files.
		if (owner.definition is not CodeScope ownerScope) throw new Compiler.Error("loadChild: Definition is NOT a scope.");

		var package = packageOf(owner);
		string[] child = [name];
		var path = join(owner.filePath, child);

		Module? existing = null;
		if (ownerScope.modules != null)
		{
			foreach (var module in ownerScope.modules)
			{
				if (module.nameToken.isText(name)) existing = module;
			}
		}
		if (existing != null && existing.filePath != null) return existing;
		if (!moduleHasContent(package.path, path, 0)) return null;

		var files = new List<FolderEntry>();
		collectModuleFiles(package.path, path, 0, files);
		applyClaims(files);

		if (existing != null)
		{
			var where = (files.Count != 0) ? files[0].path : package.path;
			throw new Compiler.Error($"Duplicate module definition: {existing.nameToken.toError()} is also given by files ('{where}').");
		}

		var created = new Module(package, owner, owner, ownerScope, newNameToken("module"), null, newNameToken(name), null);
		var scope = new SourceScope();
		created.setDefinition(scope);
		created.filePath = path;
		ownerScope.insertFileModule(created);

		Console.Write("║ ├─ ");
		Console.WriteLine(created.textPath());

		// Read the sources and the `.ini` beside each. A package named there is registered before the words are noted,
		// so its top-level modules can be named by this module.
		foreach (var file in files)
		{
			var source = new SourceFile(file.path, File.ReadAllText(file.path), scope, file.time);
			if (source.lastWriteUtc > created.latestSourceWriteUtc) created.latestSourceWriteUtc = source.lastWriteUtc;
			scope.addSource(source);
		}
		foreach (var file in files)
		{
			var folder = list(Path.GetDirectoryName(file.path)!);
			var configName = Path.ChangeExtension(file.name, configExtension);
			if (!folder.configs.TryGetValue(configName, out var config)) continue;

			var configLines = File.ReadAllLines(config.path);
			if (configLines.Length == 0) continue; // Ignore empty config files.
			created.addConfig(new ConfigFile(configLines, folder.path, config.path));
		}

		for (var i = 0; i < files.Count; ++i)
		{
			parseSource(package, created, scope, scope.sourceFiles[i], files[i]);
		}
		foreach (var source in scope.sourceFiles)
		{
			foreach (var word in source.upperWords)
			{
				noteWord(word);
			}
		}

		var names = new HashSet<string>();
		collectChildNames(package.path, path, 0, names);
		addChildCandidates(created, names);
		return created;
	}

	// Parses one file of `module` and records what it declares in the module tree.
	private static void parseSource(Package package, Module module, SourceScope scope, SourceFile source, FolderEntry file)
	{
		var hadEntry = module.entryPoint != null;
		var moduleCount = (scope.modules == null) ? 0 : scope.modules.Length;

		scope.injectParsedSource(package, module, module, source, scope);

		var embedded = new List<string>();
		if (scope.modules != null)
		{
			for (var i = moduleCount; i < scope.modules.Length; ++i)
			{
				collectEmbeddedNames(scope.modules[i], "", embedded);
			}
		}

		var folder = list(Path.GetDirectoryName(file.path)!);
		folder.configs.TryGetValue(Path.ChangeExtension(file.name, configExtension), out var config);
		ModuleTree.record(file, module.textPath(), string.Join(", ", embedded), !hadEntry && module.entryPoint != null, config);
	}

	private static void collectEmbeddedNames(Module module, string prefix, List<string> names)
	{
		var name = prefix + module.nameToken.toText();
		names.Add(name);
		if (module.definition is CodeScope scope && scope.modules != null)
		{
			foreach (var child in scope.modules)
			{
				collectEmbeddedNames(child, name + ".", names);
			}
		}
	}

	// Loads every module of every package, the packages their `.ini` files name included.
	internal static void loadEverything()
	{
		for (var i = 0; i < registered.Count; ++i)
		{
			var package = registered[i];
			var paths = new List<string[]>();
			collectAllModulePaths(package.path, package.filePath!, paths);
			foreach (var path in paths)
			{
				loadPath(package, path);
			}
		}
	}

	// As `loadEverything`, for the commands that look a program up (`NameIndex`): a module that does not parse is
	// added to `problems`, and the others are still loaded.
	internal static void loadEverythingReadable(List<string> problems)
	{
		for (var i = 0; i < registered.Count; ++i)
		{
			var package = registered[i];
			var paths = new List<string[]>();
			collectReadableModulePaths(package.path, package.filePath!, paths, problems);
			foreach (var path in paths)
			{
				try { loadPath(package, path); }
				catch (Compiler.Error error) { problems.Add($"{string.Join(".", path)}: {error.Message.Trim()}"); }
			}
		}
	}

	// As `collectAllModulePaths`, but a folder that cannot be listed is a problem and the others are still read.
	private static void collectReadableModulePaths(string folder, string[] prefix, List<string[]> paths, List<string> problems)
	{
		FolderListing listing;
		try { listing = list(folder); }
		catch (Compiler.Error error)
		{
			problems.Add($"'{folder}': {error.Message.Trim()}");
			return;
		}
		foreach (var source in listing.sources)
		{
			paths.Add(join(prefix, source.segments));
		}
		foreach (var child in listing.folders)
		{
			collectReadableModulePaths(child.path, join(prefix, child.segments), paths, problems);
		}
	}

	// --- Entry module

	// The name of the one top-level module of `package` that declares an entry point.
	// A top-level module whose files are unchanged since they were last parsed is answered by the module tree.
	// The others are parsed for this alone; only the chosen module is loaded.
	internal static string findEntryName(Package package)
	{
		var listing = list(package.path);
		var names = new List<string>();
		foreach (var source in listing.sources)
		{
			if (source.segments.Length == 1 && !names.Contains(source.segments[0])) names.Add(source.segments[0]);
		}

		string? entry = null;
		foreach (var name in names)
		{
			if (!declaresEntry(package, name)) continue;
			if (entry != null)
				throw new Compiler.Error($"Multiple entry modules ({entry}, {name}); specify a module name.");
			entry = name;
		}

		if (entry == null) throw new Compiler.Error("No top-level module declares an `init main()` entry point." + Compiler.guide("entryPoint"));
		return entry;
	}

	private static bool declaresEntry(Package package, string name)
	{
		string[] path = [name];
		var files = new List<FolderEntry>();
		collectModuleFiles(package.path, path, 0, files);
		applyClaims(files);

		var unchanged = true;
		var declares = false;
		foreach (var file in files)
		{
			var known = ModuleTree.findUnchanged(file);
			if (known == null) unchanged = false;
			else if (known.entry) declares = true;
		}
		if (unchanged) return declares;

		// Parsed into a module that is never added to the package, and dropped afterwards.
		var packageScope = (CodeScope)package.definition!;
		var probe = new Module(package, package, package, packageScope, newNameToken("module"), null, newNameToken(name), null);
		var scope = new SourceScope();
		probe.setDefinition(scope);

		// The configuration files, for a `$Name` in the source.
		foreach (var file in files)
		{
			var folder = list(Path.GetDirectoryName(file.path)!);
			if (!folder.configs.TryGetValue(Path.ChangeExtension(file.name, configExtension), out var config)) continue;
			var configLines = File.ReadAllLines(config.path);
			if (configLines.Length != 0) probe.addConfig(new ConfigFile(configLines, folder.path, config.path), false);
		}

		var entities = Compiler.entityDefines;
		foreach (var file in files)
		{
			var source = new SourceFile(file.path, File.ReadAllText(file.path), scope, file.time);
			parseSource(package, probe, scope, source, file);
		}
		Compiler.entityDefines = entities;

		return probe.entryPoint != null;
	}

	// --- Module tree

	// The `.ini` files of the top-level module `name`, read before the module is loaded: they can move the cache,
	// and the module tree is read from the cache before anything is loaded.
	internal static ConfigFile[] readConfigs(Package package, string name)
	{
		string[] path = [name];
		var files = new List<FolderEntry>();
		collectModuleFiles(package.path, path, 0, files);
		applyClaims(files);

		var configs = new List<ConfigFile>();
		foreach (var file in files)
		{
			var folder = list(Path.GetDirectoryName(file.path)!);
			if (!folder.configs.TryGetValue(Path.ChangeExtension(file.name, configExtension), out var config)) continue;
			configs.Add(new ConfigFile(File.ReadAllLines(config.path), folder.path, config.path));
		}
		return configs.ToArray();
	}

	// Updates the module tree with what this run listed and parsed, and writes it to `path` if it changed.
	internal static void saveTree(string path)
	{
		ModuleTree.update(listings, registered);
		ModuleTree.save(path);
	}

	// --- Diagnostics

	// A module that exists in files but was not loaded cannot be named, which is right when no word names it.
	// When a name fails to resolve and such a module has that name, the word was never noted: a name the compiler
	// made itself, or a gap in the rules above.
	internal static void failIfUnloaded(Token nameToken)
	{
		var name = nameToken.toText();
		if (!candidateOwners.TryGetValue(name, out var owners)) return;
		foreach (var owner in owners)
		{
			if (owner.filePath == null) continue;
			string[] child = [name];
			var path = join(owner.filePath, child);
			var package = packageOf(owner);
			if (!moduleHasContent(package.path, path, 0)) continue;

			throw new Compiler.Error($"Internal error: module `{string.Join('.', path)}` in '{package.path}' was not loaded, yet it is named here: {nameToken.toError()}\n - The word `{name}` was not found while loading modules. Build with -reparse to load every module, and report this.");
		}
	}
}
