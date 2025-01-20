namespace Ez.CLI;
//using System.IO;
//using System.Xml;
//using EzCompiler = Ez.Compiler.Compiler;

static class CLI
{
	//static void Main(string[] args)
	//{
	//	foreach (var arg in args) Console.WriteLine(arg);

	//	if (args.Length == 0)
	//	{
	//		Console.WriteLine("Ez Compiler CLI - v1.0");
	//		Console.WriteLine("");
	//		Console.WriteLine("Usage Example:");
	//		Console.WriteLine(" $ Ez <Module> <Arguments>");
	//		Console.WriteLine("");
	//		Console.WriteLine("Available Arguments:");
	//		Console.WriteLine(" -Run			Run after compile");
	//		Console.WriteLine(" -Debug		Compile for debugging");
	//		Console.WriteLine(" -Publish		Compile for release");
	//		Console.WriteLine(" -Optimize	Optimize build (default on publish)");
	//		Console.WriteLine("");
	//		return;
	//	}

	//	var mainModulePath = args[0];
	//	Console.WriteLine($"Compile: {mainModulePath}");

	//	EzCompiler.parseMainModule(mainModulePath);
	//	//EzCompiler.PrintMainModule();
	//	EzCompiler.printAllModules();
	//}

	static void Main(string[] args)
	{
		// Get command-line arguments for Ez source name.
		if (args.Length == 0)
		{
			Console.WriteLine("Please provide a file path.");
			return;
		}

		var argPath = args[0];
		Console.WriteLine($"Name - {argPath}");
		Compiler.compile(argPath);
		Compiler.parse();
		Compiler.print();
	}
}

// --- --- --- //

public static class Compiler
{
	public static List<Package> packages = new List<Package>();
	public static Module? mainModule;

	public static void compile(string mainName)
	{
		try
		{
			var workingDir = Directory.GetCurrentDirectory();
			var workingMainPath = Path.Combine(workingDir, mainName);
			var workingMainName = workingMainPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
			var workingMainFile = $"{workingMainName}.ez";

			if (Directory.Exists(workingMainPath))
			{
				Console.WriteLine("Path - is a directory.");
			}
			else if (File.Exists(workingMainFile))
			{
				Console.WriteLine("Path - is a file.");
			}
			else
			{
				Console.WriteLine($"Path - does not exist.");
				return; // End compilation.
			}

			Console.WriteLine("----------");

			var package = new Package(Path.GetFileName(workingDir));
			var packageFileNames = Directory.GetFiles(workingDir, "*.ez", SearchOption.AllDirectories);
			var packageModuleNames = new List<string>(packageFileNames);

			for (int i = 0; i < packageFileNames.Length; i++)
			{
				var relativePath = Path.GetRelativePath(workingDir, packageFileNames[i]);
				packageModuleNames[i] = Path.ChangeExtension(relativePath, null).Replace('.', Path.DirectorySeparatorChar); // Remove `.ez`	but keep full path.
				Console.WriteLine($">> {packageModuleNames[i]}");
				Console.WriteLine($":: {relativePath}");
				Console.WriteLine("----------");
			}

			for (int i = 0; i < packageFileNames.Length; i++)
			{
				var pathSegments = packageModuleNames[i].Split(Path.DirectorySeparatorChar);
				loadSourceFile(package, packageFileNames[i], pathSegments, 0);
			}

			packages.Add(package);

			// Find main module.
			foreach (var module in package.modules)
			{
				if (module.nameToken.isText(mainName))
				{
					mainModule = module;
					break;
				}
			}
		}
		catch (Exception ex)
		{
			Console.WriteLine($"An error occurred: {ex.Message}");
		}
	}

	private static void loadSourceFile(HasModules context, string filePath, string[] pathSegments, int pathSegmentIndex)
	{
		// Recursively find and create Module definitions per filepath.

		// Find or create the module for this segment.
		var moduleName = pathSegments[pathSegmentIndex].Split('-')[0]; // Namespace by filename text BEFORE hypen.
		var module = context.modules.FirstOrDefault(m => m.nameToken.isText(moduleName));
		if (module == null)
		{
			Console.WriteLine($"NEW MODULE -----------------------------------------> {moduleName}");
			var moduleNameSource = new NameSource(moduleName);
			var moduleNameToken = new Token(moduleNameSource);
			moduleNameToken.kind = Token.Kind.UpperCaseWord; // TODO: Detect lower-case/upper-case.
			moduleNameToken.last = moduleName.Length;
			module = new Module(null, moduleNameToken);
			context.add(module);
		}

		var nextSegmentIndex = pathSegmentIndex + 1;
		if (nextSegmentIndex >= pathSegments.Length)
		{
			var source = new CodeSource(filePath, File.ReadAllText(filePath));
			module.addSource(source);
		}
		else
		{
			// Recursively process the next segment.
			loadSourceFile(module, filePath, pathSegments, nextSegmentIndex);
		}
	}

	// ---

	public static void parse()
	{
		Console.WriteLine("...");

		foreach (var package in packages)
		{
			Console.WriteLine($"Parse Package: {package.name}");
			foreach (var module in package.modules)
			{
				parseDefineSources(module);
			}
		}

		Console.WriteLine("!!!");
	}

	private static void parseDefineSources(SourceDefine define)
	{
		Console.WriteLine($"\n - Module: {define.nameToken}");

		// Parse all sources.
		foreach (var source in define.sources)
		{
			Console.WriteLine($"   - {source.path}");
			
			var parser = new Parser(source);
			while (!parser.isDone)
			{
				var statement = parseNext(source, ref parser);
				if (statement != null) { define.add(statement); }
			}
		}

		// Recursively parse sub modules.
		foreach (var module in define.modules)
		{
			parseDefineSources(module);
		}
	}

	private static Statement? parseNext(CodeSource source, ref Parser parser)
	{
		switch (parser.token.kind)
		{
			case Token.Kind.MeKeyword: return parseMeKeyword(source, ref parser);

			case Token.Kind.IfKeyword: return parseIfAction(source, ref parser);
			case Token.Kind.ElseKeyword: return parseElseAction(source, ref parser);

			case Token.Kind.LowerCaseWord: return parseLowerCaseWord(source, ref parser, null);
			case Token.Kind.UpperCaseWord: return parseUpperCaseWord(source, ref parser, null);
			//case Token.Kind.LowerCaseWord:
			//case Token.Kind.UpperCaseWord:
			//	return parseWord(source, ref parser, null);

			//case Token.Kind.OpenBrace: return parseBraces(source, ref parser);
			//case Token.Kind.OpenBracket: return parseBrackets(source, ref parser);
			//case Token.Kind.OpenParameter: return parseParameters(source, ref parser);

			default:
				parser.readNextToken(source);
				return null;
		}
	}

	private static void parseUntil(Context context, CodeSource source, ref Parser parser, Token.Kind breakKind)
	{
		while (!parser.isDone && parser.token.kind != breakKind)
		{
			var statement = parseNext(source, ref parser);
			if (statement != null) { context.add(statement); }
		}
	}

	private static Statement? parseExpression(CodeSource source, ref Parser parser)
	{
		var statement = parseNext(source, ref parser); // <------------------------------------------------------------------------------------------------------------------------------------------------------------------------ TODO
		return statement;
	}

	private static void parseBraces(Context context, CodeSource source, ref Parser parser)
	{
		//Assert(parser.token.kind == Token.Kind.OpenBrace);
		parser.readNextToken(source);
		parseUntil(context, source, ref parser, Token.Kind.CloseBrace);
		parser.readNextToken(source);
	}

	private static void parseBrackets(Context context, CodeSource source, ref Parser parser)
	{
		//Assert(parser.token.kind == Token.Kind.OpenBracket);
		parser.readNextToken(source);
		parseUntil(context, source, ref parser, Token.Kind.CloseBracket);
		parser.readNextToken(source);
	}

	private static List<Statement> parseParameters(CodeSource source, ref Parser parser)
	{
		var parameters = new List<Statement>();
		//Assert(parser.token.kind == Token.Kind.OpenParameter);
		parser.readNextToken(source);
		//parseUntil(context, source, ref parser, Token.Kind.CloseParameter, isCondition);
		parser.readNextToken(source);
		return parameters;
	}

	// ---

	private static Statement? parseIfAction(CodeSource source, ref Parser parser)
	{
		var ifAction = new IfAction(parser.token);

		parser.readNextToken(source);

		var prevMode = parser.mode;
		parser.mode = Parser.Mode.Condition;

		var condition = parseExpression(source, ref parser);
		if (condition != null)
		{
			condition.context = ifAction;
			ifAction.condition = condition;
		}
		else
		{
			Console.WriteLine($"ERROR - Expected condition after `if` keyword (line {parser.line})");
		}

		if (parser.token.kind == Token.Kind.OpenBrace)
		{
			parseBraces(ifAction, source, ref parser);
		}

		parser.mode = prevMode;
		return ifAction;
	}

	private static Statement? parseElseAction(CodeSource source, ref Parser parser)
	{
		var elseAction = new ElseAction(parser.token);

		parser.readNextToken(source);

		var prevMode = parser.mode;
		parser.mode = Parser.Mode.Condition;
		
		var condition = parseExpression(source, ref parser);
		if (condition != null)
		{
			condition.context = elseAction;
			elseAction.condition = condition;
		}

		if (parser.token.kind == Token.Kind.OpenBrace)
		{
			parseBraces(elseAction, source, ref parser);
		}

		parser.mode = prevMode;
		return elseAction;
	}

	// ---

	private static Statement? parseMeKeyword(CodeSource source, ref Parser parser)
	{
		var meToken = parser.token;

		parser.readNextToken(source);
		if (parser.token.kind == Token.Kind.DotOperator)
		{
			parser.readNextToken(source);
			switch (parser.token.kind)
			{
				case Token.Kind.LowerCaseWord: return parseLowerCaseWord(source, ref parser, meToken);
				case Token.Kind.UpperCaseWord: return parseUpperCaseWord(source, ref parser, meToken);
				//case Token.Kind.LowerCaseWord:
				//case Token.Kind.UpperCaseWord:
				//	return parseWord(source, ref parser, meToken);

				default:
					Console.WriteLine($"ERROR: Expected identifier after `me.` (line {parser.line})");
					return null;
			}
		}

		var meIdent = new Identifier(meToken);
		return meIdent;
	}

	//private static Statement? parseWord(CodeSource source, ref Parser parser, Token? meToken)
	//{
	//	var wordToken = parser.token;
	//	//var wordText = source.getTokenText(wordToken);

	//	parser.readNextToken(source);
	//	switch (parser.token.kind)
	//	{
	//		case Token.Kind.ColonOperator:
	//			parser.readNextToken(source);
	//			switch (wordToken.kind)
	//			{
	//				case Token.Kind.LowerCaseWord: break; // VarDef
	//				case Token.Kind.UpperCaseWord: break; // TypeDef 
	//			}
	//			break;

	//		case Token.Kind.OpenParameter: break; // FuncDef or FuncCall
	//		case Token.Kind.DotOperator:
	//			return parseIdentifier(source, ref parser, wordToken, meToken);
			
	//		case Token.Kind.OpenBrace:
	//			switch (parser.mode)
	//			{
	//				case Parser.Mode.Condition:
	//					// NOTE: For now we're just handling a single word as a FuncCall for `if thing { ... }` syntax.
	//					return new FuncCall(wordToken);

	//				default: return parseModule(source, ref parser, wordToken, meToken);
	//			}
	//	}

	//	return null;
	//}

	//private static Module? parseModule(CodeSource source, ref Parser parser, Token nameToken, Token? meToken)
	//{
	//	var module = new Module(meToken, nameToken);

	//	parseBraces(module, source, ref parser);

	//	return module;
	//}

	//private static Identifier? parseIdentifier(CodeSource source, ref Parser parser, Token nameToken, Token? meToken)
	//{
	//	throw new Exception("TODO - parseIdentifier");
	//}

	//private static VarDef? parseVarDef(CodeSource source, ref Parser parser, Token nameToken, Token? meToken)
	//{
	//	parser.readNextToken(source);
	//	if (parser.token.kind == Token.Kind.UpperCaseWord)
	//	{
	//		var varDef = new VarDef(meToken, nameToken, parser.token);

	//		parser.readNextToken(source);
	//		switch (parser.token.kind)
	//		{
	//			case Token.Kind.MultiplyOperator:
	//			case Token.Kind.QuestionMark:
	//			case Token.Kind.ExclamationMark:
	//				parseVarDefTypeMark(varDef, source, ref parser);
	//				break;
	//		}

	//		return varDef;
	//	}

	//	Console.WriteLine("ERROR - Expected type name after variable definition.");
	//	return null;
	//}

	//private static TypeDef? parseTypeDef(CodeSource source, ref Parser parser, Token nameToken, Token? meToken)
	//{
	//	parser.readNextToken(source);
	//	if (parser.token.kind == Token.Kind.UpperCaseWord)
	//	{
	//		var typeDef = new TypeDef(meToken, nameToken, parser.token);

	//		parser.readNextToken(source);
	//		switch (parser.token.kind)
	//		{
	//			case Token.Kind.OpenBrace: parseBraces(typeDef, source, ref parser); break;
	//			case Token.Kind.OpenBracket: parseBrackets(typeDef, source, ref parser); break;
	//		}

	//		return typeDef;
	//	}

	//	Console.WriteLine("ERROR - Expected type name after variable definition.");
	//	return null;
	//}

	//private static FuncDef? parseFuncDef(CodeSource source, ref Parser parser, Token nameToken, Token? meToken)
	//{
	//	var funcDef = new FuncDef(meToken, nameToken, new Token());

	//	parseBraces(funcDef, source, ref parser);

	//	return funcDef;
	//}

	//private static FuncCall? parseFuncCall(CodeSource source, ref Parser parser, Token token)
	//{
	//	return new FuncCall(token);
	//}

	private static Statement? parseLowerCaseWord(CodeSource source, ref Parser parser, Token? meToken)
	{
		var wordToken = parser.token;
		//var wordText = source.getTokenText(wordToken);

		parser.readNextToken(source);
		if (parser.token.kind == Token.Kind.ColonOperator)
		{
			parser.readNextToken(source);
			if (parser.token.kind == Token.Kind.UpperCaseWord)
			{
				var varTypeToken = parser.token;
				//var varTypeName = source.getTokenText(parser.token);
				var varDef = new VarDef(meToken, wordToken, varTypeToken);

				parser.readNextToken(source);
				switch (parser.token.kind)
				{
					case Token.Kind.MultiplyOperator: parseVarDefTypeMark(varDef, source, ref parser); break;
					case Token.Kind.QuestionMark: parseVarDefTypeMark(varDef, source, ref parser); break;
					case Token.Kind.ExclamationMark: parseVarDefTypeMark(varDef, source, ref parser); break;
				}

				return varDef;
			}
			else
			{
				Console.WriteLine("ERROR - Expected type name after variable definition.");
				return null;
			}
		}
		else if (parser.token.kind == Token.Kind.OpenParameter)
		{
			var funcParams = parseParameters(source, ref parser);

			if (parser.token.kind == Token.Kind.OpenBrace)
			{
				//var funcTypeToken = parser.token;
				//var funcTypeName = source.getTokenText(parser.token);
				var funcDef = new FuncDef(meToken, wordToken, new Token());

				parseBraces(funcDef, source, ref parser);

				return funcDef;
			}
			else
			{
				var funcCall = new FuncCall(wordToken);
				return funcCall;
			}

			//return funcDef;
		}
		else
		{
			if (parser.mode == Parser.Mode.Condition)
			{
				// TODO: Parse condition expression.
				// NOTE: For now we're just handling a single word as a FuncCall for `if thing { ... }` syntax.
				return new FuncCall(wordToken);
			}
			else if (parser.token.kind == Token.Kind.OpenBrace)
			{
				var module = new Module(meToken, wordToken);

				parseBraces(module, source, ref parser);

				return module;
			}
		}

		return null;
	}

	private static Statement? parseUpperCaseWord(CodeSource source, ref Parser parser, Token? meToken)
	{
		var wordToken = parser.token;
		//var wordText = source.getTokenText(wordToken);

		parser.readNextToken(source);
		if (parser.token.kind == Token.Kind.ColonOperator)
		{
			parser.readNextToken(source);
			if (parser.token.kind == Token.Kind.UpperCaseWord)
			{
				var baseTypeToken = parser.token;
				//var baseTypeName = source.getTokenText(parser.token);
				var typeDef = new TypeDef(meToken, wordToken, baseTypeToken);

				parser.readNextToken(source);
				switch (parser.token.kind)
				{
					case Token.Kind.OpenBrace: parseBraces(typeDef, source, ref parser); break;
					case Token.Kind.OpenBracket: parseBrackets(typeDef, source, ref parser); break;
					//case Token.Kind.OpenParameter: parseParameters(typeDef, source, ref parser); break; // TODO: This condition means it's NOT a Type definition but a Const definition who's assignment is an instance of this type.
				}

				return typeDef;
			}
			else
			{
				Console.WriteLine("ERROR - Expected type name after variable definition.");
				return null;
			}
		}
		else if (parser.token.kind == Token.Kind.OpenBrace && parser.mode != Parser.Mode.Condition)
		{
			var module = new Module(meToken, wordToken);
			
			parseBraces(module, source, ref parser);

			return module;
		}

		return null;
	}

	private static void parseVarDefTypeMark(VarDef varDef, CodeSource source, ref Parser parser)
	{
		varDef.typeMarkToken = parser.token;
		parser.readNextToken(source);
	}

	// ---

	public static void print()
	{
		foreach (var package in packages)
		{
			package.print();
		}

		if (mainModule != null)
		{
			Console.Write("MainModule => ");
			mainModule.nameToken.write();
			Console.WriteLine();
		}
	}
}

// ---

public struct Token
{
	public enum Kind
	{
		Invalid,
		
		// Comments
		CommentOperator,

		// Literals
		NoneLiteral,
		BooleanLiteral,
		
		IntegerLiteral,
		NumberLiteral,

		CharLiteral,
		TextLiteral,

		// Keywords
		MeKeyword,

		InKeyword,
		OutKeyword,

		AsKeyword,
		IsKeyword,
		IfKeyword,
		ElseKeyword,
		ForKeyword,
		AndKeyword,
		OrKeyword,

		ReturnKeyword,
		YieldKeyword,

		// Identifiers
		LowerCaseWord,
		UpperCaseWord,

		// Operators
		DotOperator,
		CommaOpeartor,

		ColonOperator,
		EqualOperator,
		NotEqualOperator,

		GreaterThanOperator,
		GreaterThanOrEqualsOperator,
		LessThanOperator,
		LessThanOrEqualsOperator,

		PlusOperator,
		MinusOperator,
		MultiplyOperator,
		DivideOperator,

		PlusEqualsOperator,
		MinusEqualsOperator,
		MultiplyEqualsOperator,
		DivideEqualsOperator,

		QuestionMark,
		ExclamationMark,

		// Scopes
		OpenBrace, CloseBrace,
		OpenBracket, CloseBracket,
		OpenParameter, CloseParameter,
	}

	public TokenSource source { get; private set; }

	public Kind kind;
	public int index;
	public int last;
	public int line;

	public int length { get => last - index; }

	// ---

	public Token(TokenSource source)
	{
		this.source = source;
	}

	// ---

	public static readonly Kind[] AllWords = { 
		// Keywords
		Kind.AsKeyword,
		Kind.IsKeyword,
		Kind.IfKeyword,
		Kind.ElseKeyword,
		Kind.ForKeyword,
		Kind.AndKeyword,
		Kind.OrKeyword,

		// Identifiers
		Kind.LowerCaseWord,
		Kind.UpperCaseWord,
	};

	public static readonly Kind[] ActionKeywords = {
		Kind.AsKeyword,
		Kind.IsKeyword,
		Kind.IfKeyword,
		Kind.ElseKeyword,
		Kind.ForKeyword,
		Kind.AndKeyword,
		Kind.OrKeyword,
	};

	public static readonly Kind[] IdentifierWords = {
		Kind.LowerCaseWord,
		Kind.UpperCaseWord,
	};

	// ---

	public static readonly Kind[] TypeMarks = {
		Kind.MultiplyOperator,
		Kind.QuestionMark,
		Kind.ExclamationMark,
	};

	// ---

	public static readonly Kind[] ConditionOperators = {
		Kind.EqualOperator,
		Kind.NotEqualOperator,

		Kind.GreaterThanOperator,
		Kind.GreaterThanOrEqualsOperator,
		Kind.LessThanOperator,
		Kind.LessThanOrEqualsOperator,
	};

	public static readonly Kind[] ActionOperators = {
		Kind.EqualOperator,

		Kind.PlusOperator,
		Kind.MinusOperator,
		Kind.MultiplyOperator,
		Kind.DivideOperator,

		Kind.PlusEqualsOperator,
		Kind.MinusEqualsOperator,
		Kind.MultiplyEqualsOperator,
		Kind.DivideEqualsOperator,
	};

	// ---

	public static readonly Kind[] ScopeOperators = {
		Kind.OpenBrace,
		Kind.CloseBrace,

		Kind.OpenBracket,
		Kind.CloseBracket,

		Kind.OpenParameter,
		Kind.CloseParameter,
	};

	// ---

	public bool isKindOf(Kind[] kindSet)
	{
		foreach (var k in kindSet)
		{
			if (k == this.kind)
			{
				return true;
			}
		}
		return false;
	}

	public bool isText(string word)
	{
		if (this.length != word.Length) { return false; }

		var tokenSpan = this.source.text.AsSpan(this.index, this.length);
		for (int i = 0; i < tokenSpan.Length; ++i)
		{
			if (tokenSpan[i] != word[i]) { return false; }
		}

		return true;
	}

	public void write()
	{
		var tokenSpan = this.source.text.AsSpan(this.index, this.length);
		foreach (var c in tokenSpan)
		{
			Console.Write(c);
		}
	}
}

public struct Parser
{
	public Token token;
	public int index;
	public int line;

	// ---

	public Mode mode;

	public enum Mode
	{
		Definition,
		Expression,
		Condition
	}

	public bool isDone { get; private set; }

	// ---

	public Parser(TokenSource source)
	{
		this.token = new Token(source);
		this.line = 1;
	}

	// ---

	public static readonly char[] NewLineChars = { '\n', '\r' };
	public static readonly char[] WhiteSpaceChars = { ' ', '\t' };
	public static readonly char[] OperatorChars = { '.', ',', ':', '=', '+', '-', '*', '/', '?', '!' };
	public static readonly char[] ScopeChars = { '{', '}', '[', ']', '(', ')' };
	public static readonly char[] TextLiteralChars = { '\'', '\"' };
	public static readonly char[] NumberStartChars = { '0', '1', '2', '3', '4', '5', '6', '7', '8', '9' };
	public static readonly char[] NumberChars = { '0', '1', '2', '3', '4', '5', '6', '7', '8', '9', '_', '.' };
	public static readonly char[] LowerCaseWordChars = { 'a', 'b', 'c', 'd', 'e', 'f', 'g', 'h', 'i', 'j', 'k', 'l', 'm', 'n', 'o', 'p', 'q', 'r', 's', 't', 'u', 'v', 'w', 'x', 'y', 'z' };
	public static readonly char[] UpperCaseWordChars = { 'A', 'B', 'C', 'D', 'E', 'F', 'G', 'H', 'I', 'J', 'K', 'L', 'M', 'N', 'O', 'P', 'Q', 'R', 'S', 'T', 'U', 'V', 'W', 'X', 'Y', 'Z' };
	public static readonly char[] WordChars = {
		'a', 'b', 'c', 'd', 'e', 'f', 'g', 'h', 'i', 'j', 'k', 'l', 'm', 'n', 'o', 'p', 'q', 'r', 's', 't', 'u', 'v', 'w', 'x', 'y', 'z',
		'A', 'B', 'C', 'D', 'E', 'F', 'G', 'H', 'I', 'J', 'K', 'L', 'M', 'N', 'O', 'P', 'Q', 'R', 'S', 'T', 'U', 'V', 'W', 'X', 'Y', 'Z',
		'0', '1', '2', '3', '4', '5', '6', '7', '8', '9', '_'
	};

	private static bool inCharacterSet(char character, char[] characterSet)
	{
		foreach (var c in characterSet)
		{
			if (c == character)
			{
				return true;
			}
		}
		return false;
	}

	// ---

	public void readNextToken(CodeSource source)
	{
		if (string.IsNullOrWhiteSpace(source.text))
		{
			//Console.WriteLine("INFO: Empty source file.");
			this.token.kind = Token.Kind.Invalid;
			this.isDone = true;
			return;
		}

		do {
			if (this.isDone || this.index >= source.text.Length)
			{
				this.token.kind = Token.Kind.Invalid;
				this.isDone = true;
				return;
			}

			var currentChar = source.text[this.index];
			if (currentChar == '#') this.skipComment(source);
			else if (inCharacterSet(currentChar, NewLineChars)) this.readNewLine(source, currentChar);
			else if (inCharacterSet(currentChar, WhiteSpaceChars)) this.readWhitespace(source);
			else if (inCharacterSet(currentChar, NumberStartChars)) this.readNumberLiteral(source);
			else if (inCharacterSet(currentChar, TextLiteralChars)) this.readTextLiteral(source, currentChar);
			else if (inCharacterSet(currentChar, OperatorChars)) this.readOperator(source, currentChar);
			else if (inCharacterSet(currentChar, LowerCaseWordChars)) this.readLowerCaseWord(source);
			else if (inCharacterSet(currentChar, UpperCaseWordChars)) this.readUpperCaseWord(source);
			else if (inCharacterSet(currentChar, ScopeChars)) this.readScope(source, currentChar);
			else this.readUnknownCharacter(source);

		} while (this.token.kind == Token.Kind.Invalid);
	}

	// ---

	private bool incrementIndex(CodeSource source)
	{
		this.index++;
		
		if (this.index >= source.text.Length)
		{
			this.isDone = true;
			return false;
		}

		return true;
	}

	// ---

	private void skipWhile(CodeSource source, char[] characterSet)
	{
		var currentChar = source.text[this.index];
		while (inCharacterSet(currentChar, characterSet))
		{
			if (!this.incrementIndex(source)) { return; }
			currentChar = source.text[this.index];
		}
	}

	private void skipUntil(CodeSource source, char character)
	{
		var currentChar = source.text[this.index];
		while (currentChar != character)
		{
			if (!this.incrementIndex(source)) { return; }
			currentChar = source.text[this.index];
		}
	}

	private void skipUntil(CodeSource source, char[] characterSet)
	{
		var currentChar = source.text[this.index];
		while (!inCharacterSet(currentChar, characterSet))
		{
			if (!this.incrementIndex(source)) { return; }
			currentChar = source.text[this.index];
		}
	}

	private void readWhile(CodeSource source, char[] characterSet)
	{
		this.token.index = this.index;

		var currentChar = source.text[this.index];
		while (inCharacterSet(currentChar, characterSet))
		{
			if (!this.incrementIndex(source))
			{
				this.token.last = this.index;
				return;
			}

			currentChar = source.text[this.index];
		}

		this.token.last = this.index;
	}

	private void readUntil(CodeSource source, char character, bool includeChar = false)
	{
		this.token.index = this.index;

		var currentChar = source.text[this.index];
		while (currentChar != character)
		{
			if (!this.incrementIndex(source))
			{
				this.token.last = this.index;
				return;
			}

			currentChar = source.text[this.index];
		}

		if (includeChar) { this.incrementIndex(source); }
		this.token.last = this.index;
	}

	private void readUntil(CodeSource source, char[] characterSet)
	{
		this.token.index = this.index;

		var currentChar = source.text[this.index];
		while (!inCharacterSet(currentChar, characterSet))
		{
			if (!this.incrementIndex(source))
			{
				this.token.last = this.index;
				return;
			}

			currentChar = source.text[this.index];
		}

		this.token.last = this.index;
	}

	private void readSingle(CodeSource source)
	{
		this.token.index = this.index;
		this.token.last = this.index + 1;

		this.incrementIndex(source);
	}

	// ---

	private void skipComment(CodeSource source)
	{
		this.skipUntil(source, NewLineChars);
		this.token.kind = Token.Kind.Invalid;
	}

	private void readNewLine(CodeSource source, char currentChar)
	{
		this.token.kind = Token.Kind.Invalid;

		if (currentChar == '\r')
		{
			this.line++;
			if (this.incrementIndex(source))
			{
				// Handle Windows line format "\r\n" correctly.
				if (source.text[this.index] == '\n')
				{
					this.incrementIndex(source); // Skip extra `\n` character.
				}
			}
		}
		else if (currentChar == '\n')
		{
			this.line++;
			this.incrementIndex(source);
		}
	}

	private void readWhitespace(CodeSource source)
	{
		this.token.kind = Token.Kind.Invalid;
		this.skipWhile(source, WhiteSpaceChars);
	}

	private void readOperator(CodeSource source, char currentChar)
	{
		switch (currentChar)
		{
			case '.': this.token.kind = Token.Kind.DotOperator; break;
			case ',': this.token.kind = Token.Kind.ColonOperator; break;

			case ':': this.token.kind = Token.Kind.ColonOperator; break;
			case '=': this.token.kind = Token.Kind.EqualOperator; break;

			case '+': this.token.kind = Token.Kind.PlusOperator; break;
			case '-': this.token.kind = Token.Kind.MinusOperator; break;
			case '*': this.token.kind = Token.Kind.MultiplyOperator; break;
			case '/': this.token.kind = Token.Kind.DivideOperator; break;

			case '?': this.token.kind = Token.Kind.QuestionMark; break;
			case '!': this.token.kind = Token.Kind.ExclamationMark; break;

			default: this.token.kind = Token.Kind.Invalid; break;
		}

		this.readSingle(source);
	}

	private void readScope(CodeSource source, char currentChar)
	{
		switch (currentChar)
		{
			case '{': this.token.kind = Token.Kind.OpenBrace; break;
			case '}': this.token.kind = Token.Kind.CloseBrace; break;

			case '[': this.token.kind = Token.Kind.OpenBracket; break;
			case ']': this.token.kind = Token.Kind.CloseBracket; break;

			case '(': this.token.kind = Token.Kind.OpenParameter; break;
			case ')': this.token.kind = Token.Kind.CloseParameter; break;

			default: this.token.kind = Token.Kind.Invalid; break;
		}

		this.readSingle(source);
	}

	private void readNumberLiteral(CodeSource source)
	{
		this.readWhile(source, NumberChars);
		this.token.kind = Token.Kind.NumberLiteral; // TODO: Detect if number literal is Integer or Floating-Point.
	}

	private void readTextLiteral(CodeSource source, char currentChar)
	{
		this.incrementIndex(source); // Skip open quote.

		switch (currentChar)
		{
			case '\'':
				this.token.kind = Token.Kind.CharLiteral;
				this.readUntil(source, '\'', true);
				break;

			case '\"':
				this.token.kind = Token.Kind.TextLiteral;
				this.readUntil(source, '\"', true);
				break;
		}

		this.token.index--; // Decrement to include open quote (skipped above).
	}

	private void readLowerCaseWord(CodeSource source)
	{
		this.readWhile(source, WordChars);

		//var word = source.getTokenSpan(this.token);

		if (this.token.isText("me")) { this.token.kind = Token.Kind.MeKeyword; }

		else if (this.token.isText("in")) { this.token.kind = Token.Kind.InKeyword; }
		else if (this.token.isText("out")) { this.token.kind = Token.Kind.OutKeyword; }
		
		else if (this.token.isText("as")) { this.token.kind = Token.Kind.AsKeyword; }
		else if (this.token.isText("is")) { this.token.kind = Token.Kind.IsKeyword; }
		else if (this.token.isText("if")) { this.token.kind = Token.Kind.IfKeyword; }
		else if (this.token.isText("else")) { this.token.kind = Token.Kind.ElseKeyword; }
		else if (this.token.isText("for")) { this.token.kind = Token.Kind.ForKeyword; }
		else if (this.token.isText("and")) { this.token.kind = Token.Kind.AndKeyword; }
		else if (this.token.isText("or")) { this.token.kind = Token.Kind.OrKeyword; }
		
		else if (this.token.isText("return")) { this.token.kind = Token.Kind.ReturnKeyword; }
		else if (this.token.isText("yield")) { this.token.kind = Token.Kind.YieldKeyword; }
		
		else { this.token.kind = Token.Kind.LowerCaseWord; }
	}

	private void readUpperCaseWord(CodeSource source)
	{
		this.readWhile(source, WordChars);
		this.token.kind = Token.Kind.UpperCaseWord;
	}

	private void readUnknownCharacter(CodeSource source)
	{
		Console.WriteLine($"ERROR - Unknown character on line {this.line}: `{source.text[this.index]}`");
		this.token.kind = Token.Kind.Invalid;
		this.incrementIndex(source);
	}
}

// --- --- --- //

public abstract class TokenSource
{
	public string text { get; }

	public TokenSource(string text)
	{
		this.text = text;
	}

	//public bool compareToken(Token token, string word)
	//{
	//	if (token.length != word.Length) { return false; }

	//	var tokenSpan = this.text.AsSpan(token.index, token.length);
	//	for (int i = 0; i < tokenSpan.Length; ++i)
	//	{
	//		if (tokenSpan[i] != word[i]) { return false; }
	//	}

	//	return true;
	//}

	//public void writeToken(Token token)
	//{
	//	var tokenSpan = this.text.AsSpan(token.index, token.length);
	//	foreach (var c in tokenSpan) { Console.Write(c); }
	//}
}

public class NameSource : TokenSource
{
	public NameSource(string text) : base(text) { }
}

public class CodeSource : TokenSource
{
	public string path;
	public string name;

	public CodeSource(string path, string text) : base(text)
	{
		this.path = path;
		this.name = Path.GetFileName(path);
		//this.text = File.ReadAllText(path);
	}
}

// ---

public interface HasModules
{
	public List<Module> modules { get; } // !

	public void add(Module module);
}

public interface IContext
{
	public List<Statement> statements { get; }
	public List<Module> modules { get; } // !
	public List<TypeDef> typeDefs { get; } // !
	public List<FuncDef> funcDefs { get; } // !
	public List<VarDef> varDefs { get; } // !

	public void add(Module module);
	public void add(Statement statement);
}

public abstract class Statement
{
	public Context? context { get; set; } // !
	public int index = -1;

	public Statement()
	{
	}

	public abstract void print(int tabCount = 0);

	protected void printTabs(int tabCount)
	{
		for (int i = 0; i < tabCount; i++)
		{
			Console.Write('\t');
		}
	}
}

public abstract class Context : Statement, IContext, HasModules
{
	public List<Statement> statements { get; private set; }
	public List<Module> modules { get; private set; } // !
	public List<TypeDef> typeDefs { get; private set; } // !
	public List<FuncDef> funcDefs { get; private set; } // !
	public List<VarDef> varDefs { get; private set; } // !

	public Context() : base()
	{
		this.statements = new List<Statement>();
		this.modules = new List<Module>();
		this.typeDefs = new List<TypeDef>();
		this.funcDefs = new List<FuncDef>();
		this.varDefs = new List<VarDef>();
	}

	public void add(Module module)
	{
		this.addStatement(module);
		this.modules.Add(module);
	}

	public void add(Statement statement)
	{
		this.addStatement(statement);

		if (statement is Module module) { this.modules.Add(module); }
		else if (statement is TypeDef typeDef) { this.typeDefs.Add(typeDef); }
		else if (statement is FuncDef funcDef) { this.funcDefs.Add(funcDef); }
		else if (statement is VarDef varDef) { this.varDefs.Add(varDef); }
	}

	private void addStatement(Statement statement)
	{
		statement.index = this.statements.Count;
		statement.context = this;
		this.statements.Add(statement);
	}

	//public override void print(int tabCount = 0)
	//{
	//	tabCount++;
	//	foreach (var statement in this.statements)
	//	{
	//		statement.print(tabCount);
	//		Console.WriteLine();
	//	}
	//}

	public override void print(int tabCount = 0)
	{
		tabCount++;
		foreach (var statement in this.statements)
		{
			statement.print(tabCount);
			Console.WriteLine();
		}
	}
}

public abstract class SourceContext : Context
{
	public List<CodeSource> sources { get; private set; }

	public SourceContext() : base()
	{ 
		this.sources = new List<CodeSource>();
	}

	public void addSource(CodeSource source)
	{
		this.sources.Add(source);
	}
}

// ---

interface IDefine
{
	public Token? meToken { get; }
	public Token nameToken { get; }
}

public abstract class Define : Statement, IDefine
{
	public Token? meToken { get; private set; }
	public Token nameToken { get; private set; }

	public Define(Token? meToken, Token nameToken) : base()
	{
		this.meToken = meToken;
		this.nameToken = nameToken;
	}
}

public abstract class ContextDefine : Context, IDefine
{
	public Token? meToken { get; private set; }
	public Token nameToken { get; private set; }

	public ContextDefine(Token? meToken, Token nameToken) : base()
	{
		this.meToken = meToken;
		this.nameToken = nameToken;
	}
}

public abstract class SourceDefine : SourceContext, IDefine
{
	public Token? meToken { get; private set; }
	public Token nameToken { get; private set; }

	public SourceDefine(Token? meToken, Token nameToken) : base()
	{
		this.meToken = meToken;
		this.nameToken = nameToken;
	}

	public override void print(int tabCount = 0)
	{
		if (this.sources.Count > 0)
		{
			foreach (var s in this.sources)
			{
				printTabs(tabCount);
				Console.WriteLine($"\t# {s.name}");
				//Console.WriteLine(source.text);
				//Console.WriteLine("---");
			}
		}
		
		base.print(tabCount);
	}
}

// ---

public class Package : HasModules
{
	public string name;
	public List<Module> modules { get; set; }

	public Package(string name)
	{
		this.name = name;
		this.modules = new List<Module>();
	}

	public void print(int tabCount = 0)
	{
		Console.Write(this.name);
		Console.WriteLine(" {");
		foreach (var module in this.modules)
		{
			module.print();
			//foreach (var source in module.sources)
			//{
			//	module.print(source);
			//}
		}
		Console.Write('}');
	}

	public void add(Module module)
	{
		this.modules.Add(module);
	}
}

// ---

public class Module : SourceDefine
{
	public Module(Token? meToken, Token nameToken) : base(meToken, nameToken)
	{ }

	public override void print(int tabCount = 0)
	{
		printTabs(tabCount);
		if (this.meToken != null) Console.Write("me.");
		this.nameToken.write();
		Console.WriteLine(" {");
		
		base.print(tabCount);

		printTabs(tabCount);
		Console.Write('}');
	}
}

public class TypeDef : SourceDefine
{
	public Token typeToken { get; }

	public TypeDef(Token? meToken, Token nameToken, Token typeToken) : base(meToken, nameToken)
	{
		this.typeToken = typeToken;
	}

	public override void print(int tabCount = 0)
	{
		printTabs(tabCount);
		if (this.meToken != null) Console.Write("me.");
		this.nameToken.write();
		Console.Write(": ");
		this.typeToken.write();
		Console.WriteLine(" {");

		base.print(tabCount);

		printTabs(tabCount);
		Console.Write('}');
	}
}

public class FuncDef : ContextDefine
{
	public List<Statement> parameters;

	public Token typeToken { get; }

	public FuncDef(Token? meToken, Token nameToken, Token typeToken) : base(meToken, nameToken)
	{
		this.parameters = new List<Statement>();
		this.typeToken = typeToken;
	}

	public override void print(int tabCount = 0)
	{
		printTabs(tabCount);
		if (this.meToken != null) Console.Write("me.");
		this.nameToken.write();
		Console.WriteLine("() {");

		base.print(tabCount);

		printTabs(tabCount);
		Console.Write('}');
	}
}

public class VarDef : Define
{
	public Token typeToken { get; }
	public Token? typeMarkToken;

	public VarDef(Token? meToken, Token nameToken, Token typeToken) : base(meToken, nameToken)
	{
		this.typeToken = typeToken;
	}

	public override void print(int tabCount = 0)
	{
		printTabs(tabCount);
		if (this.meToken != null) Console.Write("me.");
		this.nameToken.write();
		Console.Write(": ");
		this.typeToken.write();
		if (this.typeMarkToken != null)
		{
			switch (this.typeMarkToken?.kind)
			{
				case Token.Kind.MultiplyOperator: Console.Write("*"); break;
				case Token.Kind.QuestionMark: Console.Write("?"); break;
				case Token.Kind.ExclamationMark: Console.Write("!"); break;
			}
		}
	}
}

// ---

public class Identifier : Statement
{
	public Token token;

	public Identifier(Token token) : base()
	{
		this.token = token;
	}
	
	public override void print(int tabCount = 0)
	{
		Console.WriteLine("TODO - Identifier.print()");
	}
}

public class FuncCall : Identifier//, INamed
{
	//public Word name { get; private set; }

	public FuncCall(Token token) : base(token)
	{
		//this.name = new Word(name, nameToken);
	}

	public override void print(int tabCount = 0)
	{
		printTabs(tabCount);
		this.token.write();
		Console.Write("()");
	}
}

// ---

public interface IConditionAction
{
	public Statement? condition { get; }
}

public abstract class Action : Context
{
	public Token keywordToken { get; private set; }

	public Action(Token keywordToken) : base()
	{
		this.keywordToken = keywordToken;
	}
}

public class IfAction : Action, IConditionAction
{
	public Statement? condition { get; set; }

	public IfAction(Token keywordToken) : base(keywordToken)
	{
	}

	public override void print(int tabCount = 0)
	{
		printTabs(tabCount);
		Console.Write("if ");
		if (condition != null)
		{
			condition.print(0);
			Console.Write(' ');
		}
		Console.WriteLine('{');
		
		base.print(tabCount);

		printTabs(tabCount);
		Console.Write('}');
	}
}

public class ElseAction : Action, IConditionAction
{
	public Statement? condition { get; set; }

	public ElseAction(Token keywordToken) : base(keywordToken)
	{
	}

	public override void print(int tabCount = 0)
	{
		printTabs(tabCount);
		Console.Write("else ");
		if (condition != null)
		{
			condition.print(0);
			Console.Write(' ');
		}
		Console.WriteLine('{');

		base.print(tabCount);

		printTabs(tabCount);
		Console.Write('}');
	}
}
