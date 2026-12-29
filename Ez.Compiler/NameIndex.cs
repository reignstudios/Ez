namespace Ez;

using System;
using System.Collections.Generic;
using System.IO;

// From a name to the places that define it, for `ez find` and `ez search`.
//
// `loadResolved` (`ez search`) reads the library and the program as `ez check` does and resolves their structure.
//
// `load` (`ez find`) parses every module of one package folder and nothing else: no library, no package an `.ini` names, and
// no name is resolved. `find` then answers from the definitions the parser made (`NamedDefine`), each with the
// file and the line of its name.
public static class NameIndex
{
	public sealed class Place
	{
		public string kind = ""; // Module, Type, Func, Var, Param, Return, Value or Generic.
		public string name = "";
		public string owner = ""; // The path of what holds the definition (`Main.Thing`), or "" at the top.
		public string path = ""; // The source file.
		public int line; // Counted from 1.
		public int column; // Counted from 1.
		public int uses; // `loadResolved` only: how many files of the program name what holds the definition.
	}

	// Every definition the parser makes while this is set. Set only by `load`.
	internal static List<NamedDefine>? parsed;

	private static readonly List<Place> places = new();

	// The modules that did not parse, each with its error. The definitions read before the error are kept.
	public static readonly List<string> problems = new();

	// Parses the package folder `path`. The parser's progress lines are not printed.
	public static void load(string path)
	{
		var output = Console.Out;
		Console.SetOut(TextWriter.Null);
		parsed = new List<NamedDefine>();
		try
		{
			Compiler.setDirectory(path);
			var package = Compiler.addPackage(path);
			ModuleLoader.loadAll = true;
			ModuleLoader.loadPackage(package, problems);
			collectFileModules(package);
			parseImplBodies(package);
			collectParsed();
		}
		finally
		{
			parsed = null;
			Console.SetOut(output);
		}
	}

	// For `ez search`: loads the library, the package folder `path` and every package its `.ini` files name, as
	// `ez check` does, and resolves their structure. Statements are not resolved. The places are then every
	// definition the resolved structure holds: no parameter and no local. Returns the error that stopped the compiler, or
	// null; what the structure held when it stopped is still collected.
	public static string? loadResolved(string libraryPath, string path)
	{
		string? problem = null;
		Package? program = null;
		var output = Console.Out;
		Console.SetOut(TextWriter.Null);
		try
		{
			Compiler.setDirectory(path);
			var library = Compiler.addPackage(libraryPath);
			program = Compiler.addPackage(path);
			Compiler.parse(library, program, null, true);
			Compiler.setupLibraryPackage(library);
			Compiler.injectPreResolve();
			Compiler.resolveStructure();
		}
		catch (Compiler.Error error) { problem = error.Message.Trim(); }
		finally { Console.SetOut(output); }

		var words = new Dictionary<string, int>();
		if (program != null) countWords(program, words);

		var seen = new HashSet<string>();
		var visited = new HashSet<Definition>();
		foreach (var package in Compiler.packages)
		{
			collectStructure(package, "", "", words, seen, visited);
		}
		places.Sort(compareUses);
		return problem;
	}

	// In how many source files of the program each UpperCase word is written.
	private static void countWords(Module owner, Dictionary<string, int> words)
	{
		if (owner.definition is SourceScope sources)
		{
			foreach (var source in sources.sourceFiles)
			{
				foreach (var word in source.upperWords)
				{
					words.TryGetValue(word, out var count);
					words[word] = count + 1;
				}
			}
		}
		if (owner.definition is not CodeScope scope || scope.modules == null) return;
		foreach (var module in scope.modules)
		{
			if (!module.isAlias) countWords(module, words);
		}
	}

	// The definitions of `owner`, and of everything it holds. `ownerPath` is the path of `owner` and `ownerWord`
	// the nearest type or module name in it, which is what a program writes to reach a definition here.
	private static void collectStructure(KeyDefine owner, string ownerPath, string ownerWord, Dictionary<string, int> words, HashSet<string> seen, HashSet<Definition> visited)
	{
		if (owner.definition == null || !visited.Add(owner.definition)) return;
		words.TryGetValue(ownerWord, out var uses);

		if (owner.definition is EnumScope enumScope)
		{
			if (enumScope.valueDefines == null) return;
			foreach (var value in enumScope.valueDefines) addPlace("Value", value.nameToken, ownerPath, uses, seen);
			return;
		}
		if (owner.definition is not CodeScope scope) return;

		if (scope.modules != null)
		{
			foreach (var module in scope.modules)
			{
				if (module.isAlias) continue;
				var name = module.nameToken.toText();
				var path = (ownerPath.Length == 0) ? name : ownerPath + "." + name;
				words.TryGetValue(name, out var moduleUses);
				if (module.filePath != null && module.definition is SourceScope sources)
				{
					foreach (var source in sources.sourceFiles)
					{
						if (seen.Add(source.path + ":module")) places.Add(new Place { kind = "Module", name = name, owner = ownerPath, path = source.path, line = 1, column = 1, uses = moduleUses });
					}
				}
				else addPlace("Module", module.nameToken, ownerPath, moduleUses, seen);
				collectStructure(module, path, name, words, seen, visited);
			}
		}
		if (scope.typeDefines != null)
		{
			foreach (var type in scope.typeDefines)
			{
				var name = type.nameToken.toText();
				var path = (ownerPath.Length == 0) ? name : ownerPath + "." + name;
				words.TryGetValue(name, out var typeUses);
				addPlace((type is GenericDefine) ? "Generic" : "Type", type.nameToken, ownerPath, typeUses, seen);
				if (type.genericDefines != null)
				{
					foreach (var generic in type.genericDefines) addPlace("Generic", generic.nameToken, path, typeUses, seen);
				}
				if (type.pathAliases != null)
				{
					foreach (var alias in type.pathAliases) addPlace("Var", alias.name, path, typeUses, seen);
				}
				collectStructure(type, path, name, words, seen, visited);
			}
		}
		if (scope.funcDefines != null)
		{
			foreach (var function in scope.funcDefines)
			{
				if (owner is Module { entryPoint: not null } entryModule && entryModule.entryPoint == function)
				{
					if (function.keyToken.source is SourceFile entrySource && seen.Add(entrySource.path + ":" + function.keyToken.index))
						places.Add(new Place { kind = "Func", name = "main", owner = ownerPath, path = entrySource.path, line = function.keyToken.line, column = columnOf(function.keyToken), uses = uses });
					continue;
				}
				addPlace("Func", function.nameToken, ownerPath, uses, seen);
			}
		}
		if (scope.varDefines != null)
		{
			foreach (var variable in scope.varDefines) addPlace("Var", variable.nameToken, ownerPath, uses, seen);
		}
	}

	// Adds the place of a name the user wrote. A name the compiler made has no place.
	private static void addPlace(string kind, Token token, string owner, int uses, HashSet<string> seen)
	{
		if (token.isGenerated() || token.source is not SourceFile source) return;
		if (token.kind != Token.Kind.LowerCaseWord && token.kind != Token.Kind.UpperCaseWord) return;
		if (!seen.Add(source.path + ":" + token.index)) return;
		places.Add(new Place { kind = kind, name = token.toText(), owner = owner, path = source.path, line = token.line, column = columnOf(token), uses = uses });
	}

	// The most used first, then as `comparePlaces`.
	private static int compareUses(Place a, Place b)
	{
		if (a.uses != b.uses) return b.uses - a.uses;
		return comparePlaces(a, b);
	}

	// The places that define `name`, in the order `load` or `loadResolved` left them. The name is matched as it is written.
	public static List<Place> find(string name)
	{
		var found = new List<Place>();
		foreach (var place in places)
		{
			if (place.name == name) found.Add(place);
		}
		return found;
	}

	// True for a word that can name something in a program: letters, digits and `_`, with a letter first.
	public static bool isName(string word)
	{
		if (word.Length == 0) return false;
		if (!Lexer.inCharacterSet(word[0], Lexer.LowerCaseWordChars) && !Lexer.inCharacterSet(word[0], Lexer.UpperCaseWordChars)) return false;
		foreach (var c in word)
		{
			if (!Lexer.inCharacterSet(c, Lexer.WordChars)) return false;
		}
		return true;
	}

	// A module made from files has no name in a source: its place is the first line of each of its files.
	private static void collectFileModules(Module owner)
	{
		if (owner.definition is not CodeScope scope || scope.modules == null) return;
		foreach (var module in scope.modules)
		{
			if (module.filePath == null) continue; // A `module Name { }` block is found by its name token.
			if (module.definition is SourceScope sources)
			{
				foreach (var source in sources.sourceFiles)
				{
					places.Add(new Place { kind = "Module", name = module.nameToken.toText(), owner = ownerPath(module), path = source.path, line = 1, column = 1 });
				}
			}
			collectFileModules(module);
		}
	}

	// The body of an `impl` is read when the block is attached to its type, which `ez find` never does. Each is
	// read here instead, as a body of the type its name means in the package. An `impl` of a type from outside
	// the package is read as a body of some type of the package, and its definitions are shown under the name
	// the `impl` was written with.
	private static void parseImplBodies(Package package)
	{
		var types = new Dictionary<string, TypeDefine>();
		TypeDefine? standIn = null;
		foreach (var define in parsed!)
		{
			if (define is not TypeDefine { definition: CodeScope } type || define is GenericDefine) continue;
			types.TryAdd(type.nameToken.toText(), type);
			if (standIn == null && type.isObject()) standIn = type;
		}
		TypeDefine? findType(Token name)
		{
			types.TryGetValue(name.toText(), out var found);
			return found;
		}

		var blocks = new List<ImplBlock>();
		collectImplBlocks(package, blocks);
		blocks.AddRange(ImplBlock.inTypes);
		ImplBlock.inTypes.Clear();

		// A body may hold more blocks (`impl as Trait { }` in a node), which are added to `inTypes` as it is read.
		for (var i = 0; i < blocks.Count; ++i)
		{
			var first = parsed.Count;
			try
			{
				var written = blocks[i].parseForIndex(findType, standIn);
				if (written != null)
				{
					for (var d = first; d < parsed.Count; ++d)
					{
						if (parsed[d].ownDefine == standIn) writtenOwners[parsed[d]] = written;
					}
				}
			}
			catch (Compiler.Error) { } // What was read before the error is kept.
			blocks.AddRange(ImplBlock.inTypes);
			ImplBlock.inTypes.Clear();
		}

		// An `impl me.node { }` whose node was declared after it.
		for (var i = 0; i < ImplBlock.pendingNodes.Count; ++i)
		{
			var pending = ImplBlock.pendingNodes[i];
			try { pending.parser.parsePendingNodeImpl(pending.module, pending.selfType, pending.scope, pending.keyword, false); }
			catch (Compiler.Error) { }
		}
		ImplBlock.pendingNodes.Clear();
		ImplBlock.inTypes.Clear();
	}

	private static readonly Dictionary<NamedDefine, string> writtenOwners = new();

	private static void collectImplBlocks(Module owner, List<ImplBlock> blocks)
	{
		if (owner.definition is not CodeScope scope) return;
		foreach (var node in scope.nodes)
		{
			if (node is ImplBlock block) blocks.Add(block);
			else if (node is Module module) collectImplBlocks(module, blocks);
		}
	}

	private static void collectParsed()
	{
		// A function's return is made before the function and may carry its name: the function is read first.
		var ordered = new List<NamedDefine>();
		foreach (var define in parsed!)
		{
			if (define is not ReturnDefine) ordered.Add(define);
		}
		foreach (var define in parsed)
		{
			if (define is ReturnDefine) ordered.Add(define);
		}

		var seen = new HashSet<string>();
		foreach (var define in ordered)
		{
			var token = define.nameToken;
			// The entry point has no name of its own: it is found as `main`, at its `init`.
			if (define is FuncDefine && define.ownDefine is Module { entryPoint: not null } entryModule && entryModule.entryPoint == define)
			{
				if (define.keyToken.source is SourceFile entrySource)
					places.Add(new Place { kind = "Func", name = "main", owner = ownerPath(define), path = entrySource.path, line = define.keyToken.line, column = columnOf(define.keyToken) });
				continue;
			}
			if (token.isGenerated() || token.source is not SourceFile source) continue;
			if (token.kind != Token.Kind.LowerCaseWord && token.kind != Token.Kind.UpperCaseWord) continue;
			if (!seen.Add(source.path + ":" + token.index)) continue;

			places.Add(new Place { kind = kindOf(define), name = token.toText(), owner = ownerPath(define), path = source.path, line = token.line, column = columnOf(token) });
		}

		// A path name of a type (`def me.name = me.path`) is kept by the type and is no definition of its own.
		foreach (var define in parsed)
		{
			if (define is not TypeDefine { pathAliases: not null } type) continue;
			foreach (var alias in type.pathAliases)
			{
				if (alias.name.isGenerated() || alias.name.source is not SourceFile source) continue;
				var owner = ownerPath(type);
				owner = (owner.Length == 0) ? type.nameToken.toText() : owner + "." + type.nameToken.toText();
				places.Add(new Place { kind = "Var", name = alias.name.toText(), owner = owner, path = source.path, line = alias.name.line, column = columnOf(alias.name) });
			}
		}

		places.Sort(comparePlaces);
	}

	private static int comparePlaces(Place a, Place b)
	{
		var byPath = string.CompareOrdinal(a.path, b.path);
		if (byPath != 0) return byPath;
		if (a.line != b.line) return a.line - b.line;
		return a.column - b.column;
	}

	private static string kindOf(NamedDefine define)
	{
		if (define is Module) return "Module";
		if (define is GenericDefine) return "Generic";
		if (define is TypeDefine) return "Type";
		if (define is FuncDefine) return "Func";
		if (define is EnumValueDefine) return "Value";
		if (define is ParamDefine) return "Param";
		if (define is ReturnDefine) return "Return";
		return "Var";
	}

	private static string ownerPath(NamedDefine define)
	{
		var result = "";
		var owner = define.ownDefine;
		if (writtenOwners.TryGetValue(define, out var written))
		{
			result = written;
			owner = define.ownModule;
		}
		while (owner != null && owner is not Package)
		{
			var isWord = owner.nameToken.kind == Token.Kind.LowerCaseWord || owner.nameToken.kind == Token.Kind.UpperCaseWord;
			var name = isWord ? owner.nameToken.toText() : "";
			if (owner.ownDefine is Module { entryPoint: not null } entryModule && entryModule.entryPoint == owner) name = "main";
			if (name.Length != 0) result = (result.Length == 0) ? name : name + "." + result;
			owner = owner.ownDefine;
		}
		return result;
	}

	private static int columnOf(Token token)
	{
		var text = token.source.text;
		var start = token.index;
		while (start > 0 && text[start - 1] != '\n') start--;
		return token.index - start + 1;
	}
}
