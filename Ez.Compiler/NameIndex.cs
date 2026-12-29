namespace Ez;

using System;
using System.Collections.Generic;
using System.IO;

// The one pass behind the commands that look a program up: `ez find`, `ez search` and `ez describe`.
//
// `load` reads the library, the package of a folder and every package its `.ini` files name, as `ez check` does,
// and resolves their structure; statements are not resolved. It then walks that structure once and keeps one
// record (`Place`) for each definition a user wrote. The commands differ only in which records they ask for and
// how they print them.
public static class NameIndex
{
	public sealed class Place
	{
		public string kind = ""; // Module, Type, Node, Generic, Func, Var, Param or Value.
		public string name = "";
		public string owner = ""; // The path of what holds the definition (`Main.Thing`), or "" at the top.
		public string path = ""; // The source file.
		public int line; // Counted from 1.
		public int column; // Counted from 1.
		public bool inProgram; // The file belongs to the package of the folder that was loaded.
		public int uses; // How many files of the program write the name of what holds the definition.

		// What the declaration says, for `ez describe`. Each is "" when it does not apply.
		public string category = ""; // The keyword: `struct`, `entity`, `trait`, `func`, `init`, `var`, `def`.
		public string type = ""; // The type as written: of a field or a parameter, or what a function returns.
		public string typeCategory = ""; // The keyword of that type, when it resolved: `aspect`, `piece`, `enum`.
		public string baseType = ""; // What a type is declared from.
		public string traits = ""; // The traits a type or a node implements, separated by a space.

		// The path a program writes to reach the definition.
		public string fullPath() { return (this.owner.Length == 0) ? this.name : this.owner + "." + this.name; }
	}

	// Every record, in the order of the walk: a type, then what it holds.
	private static readonly List<Place> places = new();

	// What went wrong, as records with the error as the name and the place the error names: `Skipped` for a
	// module that did not parse (the other modules were still read), and `Stopped` for the error that stopped the
	// compiler after parsing (what it had by then was still walked).
	public static readonly List<Place> problems = new();

	// Every name and every call the compiler makes while this is set, for `defined`. Set by `load` with `statements`.
	internal static List<Name>? uses;
	private static List<Call>? calls;

	internal static void noteUse(Name name) { lock (uses!) uses.Add(name); }
	internal static void noteCall(Call call) { lock (uses!) calls!.Add(call); }

	// Loads and walks, once for a process. `libraryPath` is the folder `EZLIB` names. With `statements` the
	// statements are resolved too, as `ez check` does, and each use of a name is kept for `defined`.
	// `file` is then the file that is asked about: of several programs in the folder, the one it belongs to is the
	// program that is resolved.
	public static void load(string libraryPath, string path, bool statements = false, string file = "")
	{
		Package? program = null;
		var skipped = new List<Compiler.Error>();
		var output = Console.Out;
		Console.SetOut(TextWriter.Null);
		if (statements)
		{
			uses = new List<Name>();
			calls = new List<Call>();
		}
		try
		{
			Compiler.setDirectory(path);
			var library = Compiler.addPackage(libraryPath);
			program = Compiler.addPackage(path);
			Compiler.parseReadable(library, skipped);
			Compiler.setupLibraryPackage(library);
			Compiler.injectPreResolve();
			Compiler.resolveStructure();
			if (statements)
			{
				Compiler.injectPostResolve();
				// A folder with no entry point (a library) has no `main` for the setup of `all` loops to go in.
				if (chooseEntry(program, file)) Compiler.injectAllSetup();
				Compiler.resolveStatements();
			}
		}
		catch (Compiler.Error error) { problems.Add(problemOf("Stopped", error.Message, error.place)); }
		catch (Exception error) when (statements)
		{
			// The compiler is not made to go on in a program with a module left out; what resolved is still used.
			problems.Add(problemOf("Stopped", error.Message, null));
		}
		finally { Console.SetOut(output); }
		foreach (var error in skipped) problems.Insert(0, problemOf("Skipped", error.Message, error.place));

		var words = new Dictionary<string, int>();
		if (program != null) countWords(program, words);

		var walk = new Walk { words = words };
		foreach (var package in Compiler.packages)
		{
			walk.inProgram = package == program;
			collect(package, "", "", walk);
		}
		collectSteps();
	}

	// The steps: each `step name` in a function, and each body written for one. Both are records of the kind
	// `Step` held by the function; the first has `@required` or `@optional` as its type.
	private static void collectSteps()
	{
		var functions = new List<Place>();
		foreach (var place in places)
		{
			if (place.kind == "Func") functions.Add(place);
		}
		var added = new HashSet<string>();
		foreach (var point in StepPoint.filledPoints)
		{
			var function = placeOf(functions, point.function);
			if (function == null) continue;
			addStep(point.nameToken, function, point.isRequired ? "@required" : "@optional", added);
			foreach (var body in StepPoint.filledBodies)
			{
				if (body.nameToken.isText(point.nameToken) && body.names(point.function)) addStep(body.nameToken, function, "", added);
			}
		}
	}

	private static void addStep(Token token, Place function, string type, HashSet<string> added)
	{
		if (token.isGenerated() || token.source is not SourceFile source) return;
		var owner = function.fullPath();
		if (!added.Add(source.path + ":" + token.index + ":" + owner)) return;
		places.Add(new Place { kind = "Step", name = token.toText(), owner = owner, path = source.path, line = token.line, column = columnOf(token), inProgram = function.inProgram, uses = function.uses, category = "step", type = type });
	}

	// The record of a function: the one at its name, or at its keyword when it has no name.
	private static Place? placeOf(List<Place> functions, FuncDefine function)
	{
		var token = function.nameToken;
		if (token.kind != Token.Kind.LowerCaseWord || token.isGenerated()) token = function.keyToken;
		if (token.isGenerated() || token.source is not SourceFile source) return null;
		var column = columnOf(token);
		foreach (var place in functions)
		{
			if (place.line == token.line && place.column == column && place.path == source.path) return place;
		}
		return null;
	}

	// Makes one top-level module of the program its entry module: the one `file` belongs to when that declares an
	// entry point, or else the first that does. False when none does.
	private static bool chooseEntry(Package program, string file)
	{
		if (program.definition is not CodeScope { modules: not null } scope) return false;
		Module? chosen = null;
		foreach (var module in scope.modules)
		{
			if (module.entryPoint == null) continue;
			if (chosen == null) chosen = module;
			if (file.Length != 0 && holdsFile(module, file))
			{
				chosen = module;
				break;
			}
		}
		if (chosen == null) return false;
		Compiler.setupMainPackage(program, chosen.nameToken.toText());
		return true;
	}

	private static bool holdsFile(Module module, string file)
	{
		if (module.definition is SourceScope sources)
		{
			foreach (var source in sources.sourceFiles)
			{
				if (ModuleLoader.pathComparer.Equals(source.path, file)) return true;
			}
		}
		if (module.definition is not CodeScope { modules: not null } scope) return false;
		foreach (var child in scope.modules)
		{
			if (!child.isAlias && holdsFile(child, file)) return true;
		}
		return false;
	}

	// --- What the commands ask for

	// The records named `name`, as it is written, in the order of the walk. A definition that several types hold
	// (a field a trait gives to each type that takes it) is one place, and is given once.
	public static List<Place> named(string name)
	{
		var found = new List<Place>();
		var seen = new HashSet<string>();
		foreach (var place in places)
		{
			if (place.name != name) continue;
			if (seen.Add(place.path + ":" + place.line + ":" + place.column)) found.Add(place);
		}
		return found;
	}

	// The records a path means, and after each everything it holds. A path is a name (`Scene`) or names with `.`
	// between them (`Desk.Scene`, `Rain.GUI`), which must end the path of a record.
	public static List<Place> held(string path)
	{
		var found = new List<Place>();
		var seen = new HashSet<Place>();
		foreach (var place in places)
		{
			var full = place.fullPath();
			if (full != path && !full.EndsWith("." + path, StringComparison.Ordinal)) continue;
			if (place.kind == "Param" || place.kind == "Generic") continue; // Held by what is named, never named itself.
			if (seen.Add(place)) found.Add(place);
			foreach (var inner in places)
			{
				if (inner.owner != full && !inner.owner.StartsWith(full + ".", StringComparison.Ordinal)) continue;
				if (seen.Add(inner)) found.Add(inner);
			}
		}
		return found;
	}

	// The records of what the name at a position of a file resolved to. `line` and `column` count from 1, and the
	// position may be anywhere in the name. Needs `load` with `statements`. Empty when no name is there, or when
	// the name did not resolve.
	public static List<Place> defined(string file, int line, int column)
	{
		var found = new List<Place>();
		var seen = new HashSet<NamedDefine>();
		file = Path.GetFullPath(file);

		// A call knows which function of that name it means.
		foreach (var call in calls!)
		{
			if (call.funcDefine == null || call.isImplicitInitializer || call.funcDefine.isInjectedInit) continue; // An `init` the compiler wrote: the type.
			var callee = call.node.findTail<Name>();
			if (callee == null || !isAt(callee.token, file, line, column)) continue;
			if (seen.Add(call.funcDefine)) addDefined(found, call.funcDefine);
		}
		if (found.Count != 0) return found;

		foreach (var name in uses!)
		{
			if (!isAt(name.token, file, line, column)) continue;
			NamedDefine? define = name.define;
			if (define == null && name is TypeName typeName) define = typeName.typeDefine;
			if (define == null || !seen.Add(define)) continue;
			addDefined(found, define);
		}
		if (found.Count != 0) return found;

		// The position is on a definition itself.
		foreach (var place in places)
		{
			if (ModuleLoader.pathComparer.Equals(place.path, file) && place.line == line && column >= place.column && column < place.column + place.name.Length) found.Add(place);
		}
		return found;
	}

	// The word at a position of a file, or "" when there is none.
	public static string wordAt(string file, int line, int column)
	{
		if (!File.Exists(file)) return "";
		var lines = File.ReadAllText(file).Split('\n');
		if (line < 1 || line > lines.Length) return "";
		var text = lines[line - 1];
		var at = column - 1;
		if (at < 0 || at >= text.Length || !Lexer.inCharacterSet(text[at], Lexer.WordChars)) return "";
		var start = at;
		while (start > 0 && Lexer.inCharacterSet(text[start - 1], Lexer.WordChars)) start--;
		var end = at;
		while (end + 1 < text.Length && Lexer.inCharacterSet(text[end + 1], Lexer.WordChars)) end++;
		return text.Substring(start, end - start + 1);
	}

	private static bool isAt(Token token, string file, int line, int column)
	{
		if (token.isGenerated() || token.line != line || token.source is not SourceFile source) return false;
		if (!ModuleLoader.pathComparer.Equals(source.path, file)) return false;
		var start = columnOf(token);
		return column >= start && column < start + token.length;
	}

	// The record of `define`: the one the walk made at its name, or one made here for a local.
	private static void addDefined(List<Place> found, NamedDefine define)
	{
		// A module made from files has no name in a source: its records are its files.
		if (define is Module { filePath: not null } module)
		{
			var path = pathOf(module);
			foreach (var place in places)
			{
				if (place.kind == "Module" && place.fullPath() == path) found.Add(place);
			}
			return;
		}

		var token = define.nameToken;
		if (token.kind != Token.Kind.LowerCaseWord && token.kind != Token.Kind.UpperCaseWord) token = define.keyToken; // An `init`.
		// A node has a type the compiler named: its place is the field that declares it.
		if (define is TypeDefine { nodeHost: not null, nodeParent: not null, nodeField: not null } node && node.nodeParent.definition is CodeScope { varDefines: not null } parentScope)
		{
			foreach (var field in parentScope.varDefines)
			{
				if (field.nameToken.isText(node.nodeField)) token = field.nameToken;
			}
		}
		if (token.isGenerated() || token.source is not SourceFile source) return; // Written by the compiler.

		var line = token.line;
		var column = columnOf(token);
		foreach (var place in places)
		{
			if (place.line != line || place.column != column || place.path != source.path) continue;
			found.Add(place);
			return;
		}

		var kind = "Var";
		if (define is ParamDefine) kind = "Param";
		else if (define is FuncDefine) kind = "Func";
		else if (define is GenericDefine) kind = "Generic";
		else if (define is TypeDefine) kind = "Type";
		var made = new Place { kind = kind, name = token.toText(), owner = pathOf(define.ownDefine), path = source.path, line = line, column = column };
		if (define is DataDefine data) describeData(made, data);
		found.Add(made);
	}

	// The message of a compiler error on one line, without its frame and its `GUIDE:` line, and its place.
	private static Place problemOf(string kind, string message, Token? token)
	{
		var text = "";
		foreach (var line in message.Replace("--- ---------- ---", "\n").Split('\n'))
		{
			var part = line.Trim();
			if (part.Length == 0 || part.StartsWith("ERROR in ") || part.StartsWith("GUIDE: ")) continue;
			text += (text.Length == 0) ? part : " " + part;
		}
		var place = new Place { kind = kind, name = text.Replace('\t', ' ') };
		if (token != null && !token.Value.isGenerated() && token.Value.source is SourceFile source)
		{
			place.path = source.path;
			place.line = token.Value.line;
			place.column = columnOf(token.Value);
		}
		return place;
	}

	// The error of a failed `ez check`, as a record of the kind `Error`.
	public static Place errorOf(Compiler.Error error) { return problemOf("Error", error.Message, error.place); }

	// The order of the files, then of the lines.
	public static int compareFiles(Place a, Place b)
	{
		var byPath = string.CompareOrdinal(a.path, b.path);
		if (byPath != 0) return byPath;
		if (a.line != b.line) return a.line - b.line;
		return a.column - b.column;
	}

	// The most used by the program first, then as `compareFiles`.
	public static int compareUses(Place a, Place b)
	{
		if (a.uses != b.uses) return b.uses - a.uses;
		return compareFiles(a, b);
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

	// True for names with one `.` between each two: `Scene`, `Desk.Scene`.
	public static bool isPath(string word)
	{
		foreach (var part in word.Split('.'))
		{
			if (!isName(part)) return false;
		}
		return true;
	}

	// --- The walk

	private sealed class Walk
	{
		internal Dictionary<string, int> words = new();
		internal bool inProgram;
		internal readonly HashSet<string> seen = new(); // File, index and owner of each name that has a record.
		internal readonly HashSet<Definition> visited = new();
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

	// Adds the records of everything `owner` holds. `ownerPath` is the path of `owner`, and `ownerWord` the nearest
	// type or module name in it, which is what a program writes to reach a definition here.
	private static void collect(KeyDefine owner, string ownerPath, string ownerWord, Walk walk)
	{
		if (owner.definition == null || !walk.visited.Add(owner.definition)) return;
		walk.words.TryGetValue(ownerWord, out var uses);

		if (owner.definition is EnumScope enumScope)
		{
			if (enumScope.valueDefines == null) return;
			foreach (var value in enumScope.valueDefines) add("Value", value.nameToken, ownerPath, uses, walk);
			return;
		}
		if (owner.definition is not CodeScope scope) return;

		if (scope.modules != null)
		{
			foreach (var module in scope.modules)
			{
				if (module.isAlias) continue;
				var name = module.nameToken.toText();
				walk.words.TryGetValue(name, out var moduleUses);
				if (module.filePath != null && module.definition is SourceScope sources)
				{
					// A module made from files has no name in a source: its place is the first line of each file.
					foreach (var source in sources.sourceFiles)
					{
						if (!walk.seen.Add(source.path + ":module")) continue;
						places.Add(new Place { kind = "Module", name = name, owner = ownerPath, path = source.path, line = 1, column = 1, inProgram = walk.inProgram, uses = moduleUses, category = "module" });
					}
				}
				else
				{
					var place = add("Module", module.nameToken, ownerPath, moduleUses, walk);
					if (place != null) place.category = "module";
				}
				collect(module, join(ownerPath, name), name, walk);
			}
		}

		if (scope.typeDefines != null)
		{
			foreach (var type in scope.typeDefines)
			{
				if (type.nodeHost != null) continue; // A node is walked from the field that declares it.
				var name = type.nameToken.toText();
				var path = join(ownerPath, name);
				walk.words.TryGetValue(name, out var typeUses);
				var place = add((type is GenericDefine) ? "Generic" : "Type", type.nameToken, ownerPath, typeUses, walk);
				if (place != null) describeType(place, type);
				collectTypeParts(type, path, typeUses, walk);
				collect(type, path, name, walk);
			}
		}

		if (scope.funcDefines != null)
		{
			foreach (var function in scope.funcDefines)
			{
				if (function.isInjectedInit) continue; // Written by the compiler.
				Place? place;
				var functionPath = ownerPath;
				if (owner is Module { entryPoint: not null } entryModule && entryModule.entryPoint == function)
				{
					// The entry point has no name of its own: it is `main`, at its `init`.
					place = null;
					if (function.keyToken.source is SourceFile entrySource && walk.seen.Add(entrySource.path + ":" + function.keyToken.index + ":" + ownerPath))
					{
						place = new Place { kind = "Func", name = "main", owner = ownerPath, path = entrySource.path, line = function.keyToken.line, column = columnOf(function.keyToken), inProgram = walk.inProgram, uses = uses };
						places.Add(place);
					}
					functionPath = join(ownerPath, "main");
				}
				else
				{
					place = add("Func", function.nameToken, ownerPath, uses, walk);
					if (function.nameToken.kind == Token.Kind.LowerCaseWord) functionPath = join(ownerPath, function.nameToken.toText());
					else if (function.keyToken.kind == Token.Kind.InitKeyword || function.keyToken.kind == Token.Kind.FiniKeyword)
					{
						// An `init` without a name, and a `fini`, are found by their keyword.
						place = addAt("Func", function.keyToken.toText(), function.keyToken, ownerPath, uses, walk);
						functionPath = join(ownerPath, function.keyToken.toText());
					}
				}
				if (place != null)
				{
					place.category = function.keyToken.isGenerated() ? "" : function.keyToken.toText();
					if (function.returnDefine != null && function.keyToken.kind != Token.Kind.InitKeyword) describeData(place, function.returnDefine);
				}
				if (function.parameters == null) continue;
				foreach (var parameter in function.parameters)
				{
					var parameterPlace = add("Param", parameter.nameToken, functionPath, uses, walk);
					if (parameterPlace != null) describeData(parameterPlace, parameter);
				}
			}
		}

		if (scope.varDefines != null)
		{
			foreach (var variable in scope.varDefines)
			{
				var node = nodeOf(owner, scope, variable);
				var place = add((node == null) ? "Var" : "Node", variable.nameToken, ownerPath, uses, walk);
				if (place != null)
				{
					describeData(place, variable);
					if (node != null)
					{
						place.type = ""; // A node has no type name of its own.
						place.typeCategory = "";
						place.traits = traitsOf(node);
					}
				}
				if (node == null) continue;
				var nodePath = join(ownerPath, variable.nameToken.toText());
				collectTypeParts(node, nodePath, uses, walk);
				collect(node, nodePath, ownerWord, walk);
			}
		}
	}

	// The type parameters and the path names of a type or a node.
	private static void collectTypeParts(TypeDefine type, string path, int uses, Walk walk)
	{
		if (type.genericDefines != null)
		{
			foreach (var generic in type.genericDefines) add("Generic", generic.nameToken, path, uses, walk);
		}
		// A field a trait declares is written once, in the trait; each type that takes the trait has it too.
		foreach (var field in type.traitFields)
		{
			var place = add("Var", field.name, path, uses, walk);
			if (place != null) place.category = "var";
		}
		if (type.pathAliases != null)
		{
			foreach (var alias in type.pathAliases)
			{
				var place = add("Var", alias.name, path, uses, walk);
				if (place == null) continue;
				place.category = "def";
				place.type = "me";
				foreach (var step in alias.path) place.type += "." + step.toText();
			}
		}
	}

	// The node that the field `variable` of `owner` declares (`var me.body { ... }`), or null for another field.
	private static TypeDefine? nodeOf(KeyDefine owner, CodeScope scope, VarDefine variable)
	{
		if (owner is not TypeDefine ownerType || scope.typeDefines == null) return null;
		foreach (var candidate in scope.typeDefines)
		{
			if (candidate.nodeHost != null && candidate.nodeParent == ownerType && candidate.nodeField != null && variable.nameToken.isText(candidate.nodeField)) return candidate;
		}
		return null;
	}

	private static void describeType(Place place, TypeDefine type)
	{
		place.category = type.keyToken.isGenerated() && type.keyToken.kind == Token.Kind.None ? "" : type.keyToken.toText();
		if (type.writtenBaseNode != null) place.baseType = typeText(type.writtenBaseNode);
		if (type.definition is Assignment alias) place.type = typeText(alias.node);
		place.traits = traitsOf(type);
	}

	private static string traitsOf(TypeDefine type)
	{
		var result = "";
		if (type.traitImpls == null) return result;
		foreach (var impl in type.traitImpls)
		{
			var name = join(pathOf(impl.trait.ownDefine), impl.trait.nameToken.toText());
			result = (result.Length == 0) ? name : result + " " + name;
		}
		return result;
	}

	private static void describeData(Place place, DataDefine data)
	{
		if (place.category.Length == 0 && data.keyToken.kind != Token.Kind.None) place.category = data.keyToken.toText();
		if (data.writtenTypeNode != null) place.type = typeText(data.writtenTypeNode);
		TypeDefine? typeDefine = null;
		try { typeDefine = data.getTypeDefine(); }
		catch (Exception) { } // Not resolved: the compiler stopped before it.
		if (typeDefine is GenericDefine) place.typeCategory = "generic";
		else if (typeDefine != null && typeDefine.nodeHost == null && typeDefine.keyToken.kind != Token.Kind.None) place.typeCategory = typeDefine.keyToken.toText();
	}

	// A type as it is written: `Int`, `List<Item>`, `GUI.Button`, `Item?`. "" for what is not a type name.
	private static string typeText(Node node)
	{
		if (node is DotOperator dot)
		{
			var left = typeText(dot.nodeA);
			var right = typeText(dot.nodeB);
			return (left.Length == 0 || right.Length == 0) ? left + right : left + "." + right;
		}
		if (node is not Name name) return "";

		var text = name.token.toText();
		if (node is not TypeName type) return text;
		if (type.pathPrefix != null)
		{
			var prefix = typeText(type.pathPrefix);
			if (prefix.Length != 0) text = prefix + "." + text;
		}
		if (type.genericArgs != null)
		{
			var arguments = "";
			foreach (var argument in type.genericArgs)
			{
				var written = typeText(argument.typeNode);
				arguments = (arguments.Length == 0) ? written : arguments + ", " + written;
			}
			text += "<" + arguments + ">";
		}
		if (type.pointerTokens != null)
		{
			foreach (var pointer in type.pointerTokens) text += pointer.toText();
		}
		if (type.markToken != null) text += type.markToken.Value.toText();
		return text;
	}

	// The path of a module or a type a user named.
	private static string pathOf(KeyDefine? define)
	{
		var result = "";
		while (define != null && define is not Package)
		{
			result = join(define.nameToken.toText(), result);
			define = define.ownDefine;
		}
		return result;
	}

	private static string join(string owner, string name)
	{
		if (owner.Length == 0) return name;
		if (name.Length == 0) return owner;
		return owner + "." + name;
	}

	// Adds the record of a name the user wrote, once. A name the compiler made has no record.
	private static Place? add(string kind, Token token, string owner, int uses, Walk walk)
	{
		if (token.kind != Token.Kind.LowerCaseWord && token.kind != Token.Kind.UpperCaseWord) return null;
		return addAt(kind, token.toText(), token, owner, uses, walk);
	}

	// Adds a record named `name` at the place of `token`.
	private static Place? addAt(string kind, string name, Token token, string owner, int uses, Walk walk)
	{
		if (token.isGenerated() || token.source is not SourceFile source) return null;
		if (!walk.seen.Add(source.path + ":" + token.index + ":" + owner)) return null;
		var place = new Place { kind = kind, name = name, owner = owner, path = source.path, line = token.line, column = columnOf(token), inProgram = walk.inProgram, uses = uses };
		places.Add(place);
		return place;
	}

	private static int columnOf(Token token)
	{
		var text = token.source.text;
		var start = token.index;
		while (start > 0 && text[start - 1] != '\n') start--;
		return token.index - start + 1;
	}
}
