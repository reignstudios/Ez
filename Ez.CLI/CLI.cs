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
			if (package.modules != null)
			{
				foreach (var module in package.modules)
				{
					if (module.nameToken.isText(mainName))
					{
						mainModule = module;
						break;
					}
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
		var module = context.modules?.FirstOrDefault(m => m.nameToken.isText(moduleName));
		if (module == null)
		{
			var moduleNameSource = new NameSource(moduleName);
			var moduleNameToken = new Token(moduleNameSource);
			moduleNameToken.kind = Token.Kind.UpperCaseWord; // TODO: Detect lower-case/upper-case.
			moduleNameToken.last = moduleName.Length;
			module = new Module(null, null, moduleNameToken);
			context.add(module);
		}

		var nextSegmentIndex = pathSegmentIndex + 1;
		if (nextSegmentIndex >= pathSegments.Length)
		{
			var source = new CodeSource(filePath, File.ReadAllText(filePath), module);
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
			Console.WriteLine(package.name);
			if (package.modules != null)
			{
				foreach (var module in package.modules)
				{
					parseDefineSources(module);
				}
			}
		}

		Console.WriteLine("!!!");
	}

	private static void parseDefineSources(SourceDefine define)
	{
		Console.Write("  ");
		define.nameToken.write();
		Console.WriteLine();

		// Parse all sources.
		foreach (var source in define.sources)
		{
			Console.WriteLine($"    `{source.path}`");
			
			var parser = new Parser(source);
			//var statements = new List<Statement>();
			while (!parser.isDone)
			{
				var statement = parseStatement(ref parser);
				if (statement != null) { define.add(statement); }
			}
			//define.setStatements(statements);
		}

		// Recursively parse sub modules.
		if (define.modules != null)
		{
			foreach (var module in define.modules)
			{
				parseDefineSources(module);
			}
		}
	}

	// ---

	private static void parseDebug(ref Parser parser)
	{
		parseError(ref parser, "<--------------------------------- DEBUG", false);
	}

	private static void parseError(ref Parser parser, string message, bool skipToken = true)
	{
		Console.Write($"ERROR - '{parser.source.name}' line {parser.line} - `");
		parser.token.write();
		Console.WriteLine($"`: {message}");

		if (skipToken) parser.readNextToken();
	}

	// ---

	private static Statement? parseStatement(ref Parser parser, bool inSequence = false)
	{
		Statement? statement;

		switch (parser.token.kind)
		{
			//case Token.Kind.MeKeyword: statement = parseMeKeyword(ref parser); break;

			case Token.Kind.DefKeyword: statement = parseDefKeyword(ref parser); break;
			case Token.Kind.VarKeyword: statement = parseVarKeyword(ref parser); break;
			case Token.Kind.TypeKeyword: statement = parseTypeKeyword(ref parser); break;
			//case Token.Kind.EnumKeyword: statement = parseEnumKeyword(ref parser); break;
			case Token.Kind.FuncKeyword: statement = parseFuncKeyword(ref parser); break;

			case Token.Kind.IfKeyword: statement = parseIfAction(ref parser); break;
			case Token.Kind.ElseKeyword: statement = parseElseAction(ref parser); break;

			case Token.Kind.LowerCaseWord:
			case Token.Kind.UpperCaseWord:
				statement = parseWordOrSequence(ref parser, null, inSequence);
				break;

			//case Token.Kind.OpenBrace:
			//case Token.Kind.OpenBracket:
			//case Token.Kind.OpenParameter:
			//	return parseParameters(ref parser);

			case Token.Kind.NoneLiteral:
			case Token.Kind.TrueLiteral:
			case Token.Kind.FalseLiteral:
			case Token.Kind.NumberLiteral:
			case Token.Kind.TextLiteral:
				statement = parseLiteral(ref parser);
				break;

			default:
				parser.readNextToken();
				statement = null;
				break;
		}

		if (!inSequence && statement != null)
		{
			switch (parser.token.kind)
			{
				case Token.Kind.EqualOperator:
				case Token.Kind.PlusOperator:
				case Token.Kind.MinusOperator:
				case Token.Kind.MultiplyOperator:
				case Token.Kind.DivideOperator:
					var operation = parseOperator(ref parser, statement);
					if (operation != null) { statement = operation; }
					break;
			}
		}

		return statement;
	}

	private static Statement? parseSequence(ref Parser parser, Statement firstStatement)
	{
		var sequence = new Sequence()
		{
			items = {
				new Sequence.Item { statement = firstStatement }
			}
		};

		while (!parser.isDone && parser.token.kind == Token.Kind.DotOperator)
		{
			var separatorToken = parser.token;

			parser.readNextToken();

			var nextStatement = parseStatement(ref parser, true);
			if (nextStatement == null) break;

			sequence.items.Add(new Sequence.Item
			{
				token = separatorToken,
				statement = nextStatement
			});
		}

		return sequence;
	}

	private static void parseEnclosure(Context context, ref Parser parser)
	{
		if (parser.token.kind != Token.Kind.OpenBrace)
		{
			//parseError(ref parser, "ICE - Invalid enclosure token.");
			return;
		}

		parser.readNextToken();

		while (!parser.isDone && parser.token.kind != Token.Kind.CloseBrace)
		{
			var statement = parseStatement(ref parser);
			if (statement != null) { context.add(statement); }
		}

		parser.readNextToken();
	}

	private static void parseTypeNameParameters(TypeName typeName, ref Parser parser)
	{
		if (parser.token.kind != Token.Kind.OpenBracket)
		{
			//parseError(ref parser, "ICE - Invalid enclosure token.");
			return;
		}

		parser.readNextToken();

		while (!parser.isDone && parser.token.kind != Token.Kind.CloseBracket)
		{
			var parameter = parseTypeNameParameter(ref parser);
			if (parameter != null) { typeName.addParameter(parameter); }
		}

		parser.readNextToken();
	}

	private static void parseFuncDefParameters(FuncDef funcDef, ref Parser parser)
	{
		if (parser.token.kind != Token.Kind.OpenParameter)
		{
			//parseError(ref parser, "ICE - Invalid enclosure token.");
			return;
		}

		parser.readNextToken();

		while (!parser.isDone && parser.token.kind != Token.Kind.CloseParameter)
		{
			var parameter = parseParameter(ref parser);
			if (parameter != null) { funcDef.addParameter(parameter); }
		}

		parser.readNextToken();
	}

	private static void parseFuncCallParameters(FuncCall funcCall, ref Parser parser)
	{
		if (parser.token.kind != Token.Kind.OpenParameter)
		{
			//parseError(ref parser, "ICE - Invalid enclosure token.");
			return;
		}

		parser.readNextToken();

		while (!parser.isDone && parser.token.kind != Token.Kind.CloseParameter)
		{
			var statement = parseStatement(ref parser);
			if (statement != null) { funcCall.addParameter(statement); }
		}

		parser.readNextToken();
	}

	// ---

	private static ParamDef? parseParameter(ref Parser parser)
	{
		switch (parser.token.kind)
		{
			case Token.Kind.LowerCaseWord:
			case Token.Kind.UpperCaseWord:
				break;

			default:
				parseError(ref parser, "ICE - Unexpected parameter token.");
				return null;
		}

		var nameToken = parser.token;

		parser.readNextToken();

		var typeName = parseTypeName(ref parser);
		var parameter = new ParamDef(nameToken, typeName);

		if (parser.token.kind == Token.Kind.CommaOpeartor)
		{
			parser.readNextToken(); // Skip `,` operator for next parameter.
		}

		return parameter;
	}

	private static TypeName? parseTypeNameParameter(ref Parser parser)
	{
		if (parser.token.kind != Token.Kind.UpperCaseWord)
		{
			parseError(ref parser, "ICE - Unexpected parameter token.");
			return null;
		}

		var parameter = parseTypeName(ref parser);

		if (parser.token.kind == Token.Kind.CommaOpeartor)
		{
			parser.readNextToken(); // Skip `,` operator for next parameter.
		}

		return parameter;
	}

	// ---

	private static Statement? parseWordOrSequence(ref Parser parser, Token? meToken, bool inSequence)
	{
		Statement? statement;
		switch (parser.token.kind)
		{
			case Token.Kind.LowerCaseWord: statement = parseNameOrCall(ref parser); break;
			case Token.Kind.UpperCaseWord: statement = parseTypeName(ref parser); break;
			default: statement = null; break;
		}

		if (statement == null)
		{
			parseError(ref parser, "ICE - Unexpected word kind.");
			return null;
		}

		if (!inSequence && parser.token.kind == Token.Kind.DotOperator)
		{
			var sequence = parseSequence(ref parser, statement);
			if (sequence != null) { statement = sequence; }
		}

		return statement;
	}

	private static Token? parseDefMeToken(ref Parser parser)
	{
		if (parser.token.kind != Token.Kind.MeKeyword)
		{
			//parseError(ref parser, "ICE - Expected `me` keyword.");
			return null;
		}

		var meToken = parser.token;
		
		parser.readNextToken();

		if (parser.token.kind == Token.Kind.DotOperator)
		{
			parser.readNextToken();
		}
		else
		{
			parseError(ref parser, "Expected `.` after `me` keyword.");
		}

		return meToken;
	}

	private static Statement? parseAssignment(ref Parser parser)
	{
		if (parser.token.kind == Token.Kind.EqualOperator)
		{
			parser.readNextToken();
			return parseStatement(ref parser);
		}
		
		return null;
	}

	// ---

	private static Module? parseDefKeyword(ref Parser parser)
	{
		var keyToken = parser.token;
		if (keyToken.kind != Token.Kind.DefKeyword)
		{
			parseError(ref parser, "ICE - Invalid keyword token.");
			return null;
		}

		parser.readNextToken();

		var meToken = parseDefMeToken(ref parser);
		var nameToken = parser.token;

		switch (nameToken.kind)
		{
			case Token.Kind.LowerCaseWord:
			case Token.Kind.UpperCaseWord:
				break;

			default:
				parseError(ref parser, "Unexpected token after definition.");
				return null;
		}

		//var existingModule = parser.source.context.modules?.FirstOrDefault(m => m.nameToken.isToken(nameToken));
		//var module = (existingModule != null) ? existingModule : new Module(keyToken, meToken, nameToken);
		var module = new Module(keyToken, meToken, nameToken);

		//var typeName = (parser.token.kind == Token.Kind.UpperCaseWord) ? parseTypeName(ref parser) : null;
		//var assignment = (parser.token.kind == Token.Kind.EqualOperator) ? parseAssignment(ref parser) : null;

		parser.readNextToken();

		switch (parser.token.kind)
		{
			case Token.Kind.OpenBrace: parseEnclosure(module, ref parser); break;
			//case Token.Kind.EqualOperator: parseAssignment(module, ref parser); break;
		}

		return module;
	}

	private static VarDef? parseVarKeyword(ref Parser parser)
	{
		var keyToken = parser.token;
		if (keyToken.kind != Token.Kind.VarKeyword)
		{
			parseError(ref parser, "ICE - Invalid keyword token.");
			return null;
		}

		parser.readNextToken();

		var meToken = parseDefMeToken(ref parser);
		var nameToken = parser.token;

		if (nameToken.kind != Token.Kind.LowerCaseWord)
		{
			parseError(ref parser, "Expected type name after variable definition.");
			return null;
		}

		parser.readNextToken();

		var typeName = parseTypeName(ref parser);
		var assignment = parseAssignment(ref parser);

		return new VarDef(keyToken, meToken, nameToken, typeName, assignment);
	}

	private static TypeDef? parseTypeKeyword(ref Parser parser)
	{
		var keyToken = parser.token;
		if (keyToken.kind != Token.Kind.TypeKeyword)
		{
			parseError(ref parser, "ICE - Invalid keyword token.");
			return null;
		}

		parser.readNextToken();

		var nameToken = parser.token;
		if (nameToken.kind != Token.Kind.UpperCaseWord)
		{
			parseError(ref parser, "Expected type name after type definition.");
			return null;
		}

		parser.readNextToken();

		var typeName = parseTypeName(ref parser);
		var typeDef = new TypeDef(keyToken, null, nameToken, typeName);

		switch (parser.token.kind)
		{
			case Token.Kind.OpenBrace: parseEnclosure(typeDef, ref parser); break;
			//case Token.Kind.OpenBracket: parseEnclosure(typeDef, ref parser); break;
		}

		return typeDef;
	}

	private static Statement? parseFuncKeyword(ref Parser parser)
	{
		var keyToken = parser.token;
		if (keyToken.kind != Token.Kind.FuncKeyword)
		{
			parseError(ref parser, "ICE - Invalid keyword token.");
			return null;
		}

		parser.readNextToken();

		var meToken = parseDefMeToken(ref parser);
		var nameToken = parser.token;

		if (nameToken.kind != Token.Kind.LowerCaseWord)
		{
			parseError(ref parser, "Expected type name after variable definition.");
			return null;
		}

		parser.readNextToken();

		var funcDef = new FuncDef(keyToken, meToken, nameToken);

		parseFuncDefParameters(funcDef, ref parser);
		funcDef.typeName = parseTypeName(ref parser);
		parseEnclosure(funcDef, ref parser);

		return funcDef;
	}

	private static Statement? parseNameOrCall(ref Parser parser)
	{
		switch (parser.token.kind)
		{
			case Token.Kind.LowerCaseWord:
			case Token.Kind.UpperCaseWord:
				break;

			default:
				parseError(ref parser, "ICE - Invalid call.");
				return null;
		}

		var wordToken = parser.token;

		parser.readNextToken();

		if (parser.token.kind == Token.Kind.OpenParameter)
		{
			var funcCall = new FuncCall(wordToken);
			parseFuncCallParameters(funcCall, ref parser);
			return funcCall;
		}
		else
		{
			var name = new Name(wordToken);
			return name;
		}
	}

	private static TypeName? parseTypeName(ref Parser parser)
	{
		if (parser.token.kind != Token.Kind.UpperCaseWord)
		{
			//parseError(ref parser, "Expected type name after variable definition.");
			return null;
		}

		var typeName = new TypeName(parser.token);

		parser.readNextToken();
		parseTypeNameParameters(typeName, ref parser);
		
		switch (parser.token.kind)
		{
			case Token.Kind.MultiplyOperator:
			case Token.Kind.QuestionMark:
			case Token.Kind.ExclamationMark:
				typeName.typeMarkToken = parser.token;
				parser.readNextToken();
				break;
		}

		return typeName;
	}

	// ---

	private static Statement? parseIfAction(ref Parser parser)
	{
		var ifAction = new IfAction(parser.token);

		parser.readNextToken();

		var condition = parseStatement(ref parser);
		if (condition != null)
		{
			condition.context = ifAction;
			ifAction.condition = condition;
		}
		else
		{
			parseError(ref parser, "Expected condition after `if` keyword.");
		}

		if (parser.token.kind == Token.Kind.OpenBrace)
		{
			parseEnclosure(ifAction, ref parser);
		}

		return ifAction;
	}

	private static Statement? parseElseAction(ref Parser parser)
	{
		var elseAction = new ElseAction(parser.token);

		parser.readNextToken();

		var condition = parseStatement(ref parser);
		if (condition != null)
		{
			condition.context = elseAction;
			elseAction.condition = condition;
		}

		if (parser.token.kind == Token.Kind.OpenBrace)
		{
			parseEnclosure(elseAction, ref parser);
		}

		return elseAction;
	}

	// ---

	private static Operator? parseOperator(ref Parser parser, Statement statementA)
	{
		var operatorToken = parser.token;

		parser.readNextToken();

		var statementB = parseStatement(ref parser);
		if (statementB == null)
		{
			parseError(ref parser, "Invalid statement after operator.");
			return null;
		}

		return new Operator(operatorToken, statementA, statementB);
	}

	private static Literal parseLiteral(ref Parser parser)
	{
		var literal = new Literal(parser.token);
		parser.readNextToken();
		return literal;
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

	public static void printTabs(int tabCount)
	{
		for (int i = 0; i < tabCount; i++)
		{
			//Console.Write('\t');
			Console.Write("    ");
		}
	}
}

// ---

public struct Token
{
	public enum Kind
	{
		Invalid,
		
		// Literals
		NoneLiteral,
		TrueLiteral,
		FalseLiteral,
		
		IntegerLiteral,
		NumberLiteral,

		CharLiteral,
		TextLiteral,

		// Keywords
		MeKeyword,

		DefKeyword,
		VarKeyword,
		TypeKeyword,
		EnumKeyword,
		FuncKeyword,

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
		Kind.MeKeyword,

		Kind.DefKeyword,
		Kind.VarKeyword,
		Kind.TypeKeyword,
		Kind.EnumKeyword,
		Kind.FuncKeyword,
		//Kind.procKeyword,

		Kind.InKeyword,
		Kind.OutKeyword,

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

	public bool isToken(Token token)
	{
		//if (this.source != token.source) { return false; }
		//if (this.index != token.index) { return false; }
		//if (this.last != token.last) { return false; }
		if (this.length != token.length) { return false; }

		var thisSpan = this.source.text.AsSpan(this.index, this.length);
		var tokenSpan = token.source.text.AsSpan(token.index, token.length);
		for (int i = 0; i < tokenSpan.Length; ++i)
		{
			if (thisSpan[i] != tokenSpan[i]) { return false; }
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
	public CodeSource source; // !
	public Token token;
	public int index;
	public int line;

	public bool isDone { get; private set; }

	// ---

	public Parser(CodeSource source)
	{
		this.source = source;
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

	public void readNextToken()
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
			if (currentChar == '#') this.skipComment();
			else if (inCharacterSet(currentChar, NewLineChars)) this.readNewLine(currentChar);
			else if (inCharacterSet(currentChar, WhiteSpaceChars)) this.readWhitespace();
			else if (inCharacterSet(currentChar, NumberStartChars)) this.readNumberLiteral();
			else if (inCharacterSet(currentChar, TextLiteralChars)) this.readTextLiteral(currentChar);
			else if (inCharacterSet(currentChar, OperatorChars)) this.readOperator(currentChar);
			else if (inCharacterSet(currentChar, LowerCaseWordChars)) this.readLowerCaseWord();
			else if (inCharacterSet(currentChar, UpperCaseWordChars)) this.readUpperCaseWord();
			else if (inCharacterSet(currentChar, ScopeChars)) this.readScope(currentChar);
			else this.readUnknownCharacter();

		} while (this.token.kind == Token.Kind.Invalid);
	}

	// ---

	private bool incrementIndex()
	{
		this.index++;
		
		if (this.index >= this.source.text.Length)
		{
			this.isDone = true;
			return false;
		}

		return true;
	}

	// ---

	private void skipWhile(char[] characterSet)
	{
		var currentChar = this.source.text[this.index];
		while (inCharacterSet(currentChar, characterSet))
		{
			if (!this.incrementIndex()) { return; }
			currentChar = this.source.text[this.index];
		}
	}

	private void skipUntil(char character)
	{
		var currentChar = this.source.text[this.index];
		while (currentChar != character)
		{
			if (!this.incrementIndex()) { return; }
			currentChar = this.source.text[this.index];
		}
	}

	private void skipUntil(char[] characterSet)
	{
		var currentChar = this.source.text[this.index];
		while (!inCharacterSet(currentChar, characterSet))
		{
			if (!this.incrementIndex()) { return; }
			currentChar = this.source.text[this.index];
		}
	}

	private void readWhile(char[] characterSet)
	{
		this.token.index = this.index;

		var currentChar = this.source.text[this.index];
		while (inCharacterSet(currentChar, characterSet))
		{
			if (!this.incrementIndex())
			{
				this.token.last = this.index;
				return;
			}

			currentChar = this.source.text[this.index];
		}

		this.token.last = this.index;
	}

	private void readUntil(char character, bool includeChar = false)
	{
		this.token.index = this.index;

		var currentChar = this.source.text[this.index];
		while (currentChar != character)
		{
			if (!this.incrementIndex())
			{
				this.token.last = this.index;
				return;
			}

			currentChar = this.source.text[this.index];
		}

		if (includeChar) { this.incrementIndex(); }
		this.token.last = this.index;
	}

	private void readUntil(char[] characterSet)
	{
		this.token.index = this.index;

		var currentChar = this.source.text[this.index];
		while (!inCharacterSet(currentChar, characterSet))
		{
			if (!this.incrementIndex())
			{
				this.token.last = this.index;
				return;
			}

			currentChar = this.source.text[this.index];
		}

		this.token.last = this.index;
	}

	private void readSingle()
	{
		this.token.index = this.index;
		this.token.last = this.index + 1;

		this.incrementIndex();
	}

	// ---

	private void skipComment()
	{
		this.skipUntil(NewLineChars);
		this.token.kind = Token.Kind.Invalid;
	}

	private void readNewLine(char currentChar)
	{
		this.token.kind = Token.Kind.Invalid;

		if (currentChar == '\r')
		{
			this.line++;
			if (this.incrementIndex())
			{
				// Handle Windows line format "\r\n" correctly.
				if (this.source.text[this.index] == '\n')
				{
					this.incrementIndex(); // Skip extra `\n` character.
				}
			}
		}
		else if (currentChar == '\n')
		{
			this.line++;
			this.incrementIndex();
		}
	}

	private void readWhitespace()
	{
		this.token.kind = Token.Kind.Invalid;
		this.skipWhile(WhiteSpaceChars);
	}

	private void readOperator(char currentChar)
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

		this.readSingle();
	}

	private void readScope(char currentChar)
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

		this.readSingle();
	}

	private void readNumberLiteral()
	{
		this.readWhile(NumberChars);
		this.token.kind = Token.Kind.NumberLiteral; // TODO: Detect if number literal is Integer or Floating-Point.
	}

	private void readTextLiteral(char currentChar)
	{
		this.incrementIndex(); // Skip open quote.

		switch (currentChar)
		{
			case '\'':
				this.token.kind = Token.Kind.CharLiteral;
				this.readUntil('\'', true);
				break;

			case '\"':
				this.token.kind = Token.Kind.TextLiteral;
				this.readUntil('\"', true);
				break;
		}

		this.token.index--; // Decrement to include open quote (skipped above).
	}

	private void readLowerCaseWord()
	{
		this.readWhile(WordChars);

		//var word = this.source.getTokenSpan(this.token);

		if (this.token.isText("me")) { this.token.kind = Token.Kind.MeKeyword; }

		else if (this.token.isText("def")) { this.token.kind = Token.Kind.DefKeyword; }
		else if (this.token.isText("var")) { this.token.kind = Token.Kind.VarKeyword; }
		else if (this.token.isText("type")) { this.token.kind = Token.Kind.TypeKeyword; }
		else if (this.token.isText("enum")) { this.token.kind = Token.Kind.EnumKeyword; }
		else if (this.token.isText("func")) { this.token.kind = Token.Kind.FuncKeyword; }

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

		else if (this.token.isText("nil")) { this.token.kind = Token.Kind.NoneLiteral; }
		else if (this.token.isText("none")) { this.token.kind = Token.Kind.NoneLiteral; }
		else if (this.token.isText("yes")) { this.token.kind = Token.Kind.TrueLiteral; }
		else if (this.token.isText("true")) { this.token.kind = Token.Kind.TrueLiteral; }
		else if (this.token.isText("no")) { this.token.kind = Token.Kind.FalseLiteral; }
		else if (this.token.isText("false")) { this.token.kind = Token.Kind.FalseLiteral; }

		else { this.token.kind = Token.Kind.LowerCaseWord; }
	}

	private void readUpperCaseWord()
	{
		this.readWhile(WordChars);
		this.token.kind = Token.Kind.UpperCaseWord;
	}

	private void readUnknownCharacter()
	{
		Console.WriteLine($"ERROR - Unknown character on line {this.line}: `{this.source.text[this.index]}`");
		this.token.kind = Token.Kind.Invalid;
		this.incrementIndex();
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

	public SourceContext context;

	public CodeSource(string path, string text, SourceContext context) : base(text)
	{
		this.path = path;
		this.name = Path.GetFileName(path);
		//this.text = File.ReadAllText(path);
		this.context = context;
	}
}

// ---

public interface HasModules
{
	public List<Module>? modules { get; } // !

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
}

public abstract class Context : Statement, HasModules
{
	public List<Statement>? statements { get; private set; }
	public List<Module>? modules { get; private set; } // !
	public List<TypeDef>? typeDefs { get; private set; } // !
	public List<FuncDef>? funcDefs { get; private set; } // !
	public List<VarDef>? varDefs { get; private set; } // !

	public Context() : base()
	{
	}

	public void add(Statement statement)
	{
		this.addStatement(statement);

		if (statement is Module module) { this.addModule(module); }
		else if (statement is TypeDef typeDef) { this.addTypeDef(typeDef); }
		else if (statement is FuncDef funcDef) { this.addFuncDef(funcDef); }
		else if (statement is VarDef varDef) { this.addVarDef(varDef); }
	}

	private void addStatement(Statement statement)
	{
		if (this.statements == null) this.statements = new List<Statement>();

		statement.index = this.statements.Count;
		statement.context = this;

		this.statements.Add(statement);
	}

	private void addModule(Module module)
	{
		if (this.modules == null) this.modules = new List<Module>();
		this.modules.Add(module);
	}

	private void addTypeDef(TypeDef typeDef)
	{
		if (this.typeDefs == null) this.typeDefs = new List<TypeDef>();
		this.typeDefs.Add(typeDef);
	}

	private void addFuncDef(FuncDef funcDef)
	{
		if (this.funcDefs == null) this.funcDefs = new List<FuncDef>();
		this.funcDefs.Add(funcDef);
	}
	private void addVarDef(VarDef varDef)
	{
		if (this.varDefs == null) this.varDefs = new List<VarDef>();
		this.varDefs.Add(varDef);
	}

	public override void print(int tabCount = 0)
	{
		if (this.statements != null)
		{
			tabCount++;
			foreach (var statement in this.statements)
			{
				Compiler.printTabs(tabCount);
				statement.print(tabCount);
				Console.WriteLine();
			}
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
	public Token? keyToken { get; }
	public Token? meToken { get; }
	public Token nameToken { get; }
}

public abstract class Define : Statement, IDefine
{
	public Token? keyToken { get; private set; }
	public Token? meToken { get; private set; }
	public Token nameToken { get; private set; }

	public Define(Token? keyToken, Token? meToken, Token nameToken) : base()
	{
		this.keyToken = keyToken;
		this.meToken = meToken;
		this.nameToken = nameToken;
	}
}

public abstract class ContextDefine : Context, IDefine
{
	public Token? keyToken { get; private set; }
	public Token? meToken { get; private set; }
	public Token nameToken { get; private set; }

	public ContextDefine(Token? keyToken, Token? meToken, Token nameToken) : base()
	{
		this.keyToken = keyToken;
		this.meToken = meToken;
		this.nameToken = nameToken;
	}
}

public abstract class SourceDefine : SourceContext, IDefine
{
	public Token? keyToken { get; private set; }
	public Token? meToken { get; private set; }
	public Token nameToken { get; private set; }

	public SourceDefine(Token? keyToken, Token? meToken, Token nameToken) : base()
	{
		this.keyToken = keyToken;
		this.meToken = meToken;
		this.nameToken = nameToken;
	}

	public override void print(int tabCount = 0)
	{
		if (this.sources.Count > 0)
		{
			foreach (var s in this.sources)
			{
				Compiler.printTabs(tabCount + 1);
				Console.Write("# ");
				Console.WriteLine(s.name);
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

		if (this.modules != null)
		{
			tabCount++;
			foreach (var module in this.modules)
			{
				Compiler.printTabs(tabCount);
				module.print(tabCount);
				Console.WriteLine();
			}
		}

		Console.WriteLine('}');
	}

	public void add(Statement statement)
	{
		if (statement is Module module)
		{
			this.modules.Add(module);
		}
		else
		{
			Console.WriteLine("ERROR - Can only add Modules to a Package!");
		}
	}
}

// ---

public class Module : SourceDefine
{
	public Module(Token? keyToken, Token? meToken, Token nameToken) : base(keyToken, meToken, nameToken)
	{ }

	public override void print(int tabCount = 0)
	{
		Console.Write("def ");
		if (this.meToken != null) Console.Write("me.");
		this.nameToken.write();
		Console.WriteLine(" {");
		
		base.print(tabCount);

		Compiler.printTabs(tabCount);
		Console.Write('}');
	}
}

public class TypeDef : SourceDefine
{
	public TypeName? typeName;

	public TypeDef(Token? keyToken, Token? meToken, Token nameToken, TypeName? TypeName) : base(keyToken, meToken, nameToken)
	{
		this.typeName = TypeName;
	}

	public override void print(int tabCount = 0)
	{
		Console.Write("type ");
		if (this.meToken != null) Console.Write("me.");
		this.nameToken.write();
		if (this.typeName != null)
		{
			//Console.Write(' ');
			Console.Write(": ");
			this.typeName?.print();
		}
		Console.WriteLine(" {");

		base.print(tabCount);

		Compiler.printTabs(tabCount);
		Console.Write('}');
	}
}

public class FuncDef : ContextDefine
{
	public List<ParamDef>? parameters;
	public TypeName? typeName;

	public FuncDef(Token? keyToken, Token? meToken, Token nameToken) : base(keyToken, meToken, nameToken)
	{
	}

	public void addParameter(ParamDef statement)
	{
		if (this.parameters == null) this.parameters = new List<ParamDef>();

		statement.context = this;
		statement.index = parameters.Count;

		this.parameters.Add(statement);
	}

	public override void print(int tabCount = 0)
	{
		Console.Write("func ");
		if (this.meToken != null) Console.Write("me.");
		this.nameToken.write();
		Console.Write('(');
		if (this.parameters != null)
		{
			for (int i = 0; i < this.parameters.Count; ++i)
			{
				if (i != 0) Console.Write(", ");
				this.parameters[i].print();
			}
		}
		Console.Write(')');
		if (this.typeName != null)
		{
			//Console.Write(' ');
			Console.Write(": ");
			this.typeName.print();
		}
		Console.WriteLine(" {");

		base.print(tabCount);

		Compiler.printTabs(tabCount);
		Console.Write('}');
	}
}

public class VarDef : Define
{
	public TypeName? typeName;
	public Statement? assignment; // TODO: Make all Definitions have an `assignment` Statement which replaces the current `statements` design.

	public VarDef(Token? keyToken, Token? meToken, Token nameToken, TypeName? TypeName, Statement? assignment) : base(keyToken, meToken, nameToken)
	{
		this.typeName = TypeName;
		this.assignment = assignment;
	}

	public override void print(int tabCount = 0)
	{
		Console.Write("var ");
		
		if (this.meToken != null) Console.Write("me.");
		this.nameToken.write();

		//Console.Write(' ');
		Console.Write(": ");
		this.typeName?.print();
		
		if (this.assignment != null)
		{
			Console.Write(" = ");
			this.assignment.print();
		}
	}
}

// ---

public class Name : Statement
{
	public Token token;

	public Name(Token token) : base()
	{
		this.token = token;
	}
	
	public override void print(int tabCount = 0)
	{
		this.token.write();
	}
}

public class ParamDef : Name
{
	public TypeName? typeName;
	//public Statement? assignment; // TODO: Default assignments.

	public ParamDef(Token nameToken, TypeName? typeName) : base(nameToken)
	{
		this.typeName = typeName;
	}

	public override void print(int tabCount = 0)
	{
		base.print(tabCount);

		if (this.typeName != null)
		{
			//Console.Write(' ');
			Console.Write(": ");
			this.typeName.print();
		}
	}
}

public class TypeName : Name
{
	public List<TypeName>? parameters;
	public Token? typeMarkToken;

	public TypeName(Token token) : base(token)
	{
	}

	public void addParameter(TypeName parameter)
	{
		if (this.parameters == null) this.parameters = new List<TypeName>();

		//parameter.context = null;
		parameter.index = this.parameters.Count;
		this.parameters.Add(parameter);
	}

	public override void print(int tabCount = 0)
	{
		base.print(tabCount);

		if (this.parameters != null)
		{
			Console.Write('[');
			for (int i = 0; i < this.parameters.Count; ++i)
			{
				if (i != 0) Console.Write(", ");
				this.parameters[i].print();
			}
			Console.Write(']');
		}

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

public class FuncCall : Name//, INamed
{
	//public Word name { get; private set; }
	public List<Statement>? parameters;

	public FuncCall(Token token) : base(token)
	{
		//this.name = new Word(name, nameToken);
	}

	public void addParameter(Statement statement)
	{
		if (this.parameters == null) this.parameters = new List<Statement>();

		//statement.context = this;
		//statement.index = this.parameters.Count;

		this.parameters.Add(statement);
	}

	public override void print(int tabCount = 0)
	{
		base.print(tabCount);
		Console.Write('(');
		if (this.parameters != null)
		{
			for (int i = 0; i < this.parameters.Count; ++i)
			{
				if (i != 0) Console.Write(", ");
				this.parameters[i].print();
			}
		}
		Console.Write(')');
	}
}

// ---

public class Operator : Statement
{
	public Token token;
	public Statement statementA;
	public Statement statementB;

	public Operator(Token token, Statement statementA, Statement statementB) : base()
	{
		this.token = token;
		this.statementA = statementA;
		this.statementB = statementB;
	}

	public override void print(int tabCount = 0)
	{
		this.statementA.print();
		Console.Write(' ');
		this.token.write();
		Console.Write(' ');
		this.statementB.print();
	}
}

public class Literal : Statement
{
	public Token token;

	public Literal(Token token) : base()
	{
		this.token = token;
	}

	public override void print(int tabCount = 0)
	{
		this.token.write();
	}
}

// ---

public class Sequence : Statement
{
	public struct Item
	{
		public Token? token;
		public Statement statement;
	}

	public List<Item> items;

	public Sequence() : base()
	{
		this.items = new List<Item>();
	}

	public override void print(int tabCount = 0)
	{
		//Console.Write('`');
		foreach (var item in this.items)
		{
			if (item.token != null)
			{
				switch (item.token?.kind)
				{
					case Token.Kind.DotOperator: Console.Write('.'); break;
					case Token.Kind.CommaOpeartor: Console.Write(','); break;
				}
			}
			item.statement.print();
		}
		//Console.Write('`');
	}
}

//public class Enclosure : Sequence
//{
//	public Token openToken;
//	public Token closeToken;

//	public Enclosure() : base()
//	{
//	}

//	public override void print(int tabCount = 0)
//	{
//		switch (this.openToken.kind)
//		{
//			case Token.Kind.OpenBrace: Console.Write('{'); break;
//			case Token.Kind.OpenBracket: Console.Write('['); break;
//			case Token.Kind.OpenParameter: Console.Write('('); break;
//		}

//		base.print(tabCount);

//		switch (this.closeToken.kind)
//		{
//			case Token.Kind.OpenBrace: Console.Write('}'); break;
//			case Token.Kind.OpenBracket: Console.Write(']'); break;
//			case Token.Kind.OpenParameter: Console.Write(')'); break;
//		}
//	}
//}

// ---

public interface IConditionAction
{
	public Statement? condition { get; }
}

public abstract class Keyword : Context
{
	public Token token { get; private set; }

	public Keyword(Token token) : base()
	{
		this.token = token;
	}
}

public class IfAction : Keyword, IConditionAction
{
	public Statement? condition { get; set; }

	public IfAction(Token keywordToken) : base(keywordToken)
	{
	}

	public override void print(int tabCount = 0)
	{
		Console.Write("if ");
		if (condition != null)
		{
			condition.print();
			Console.Write(' ');
		}
		Console.WriteLine('{');
		
		base.print(tabCount);

		Compiler.printTabs(tabCount);
		Console.Write('}');
	}
}

public class ElseAction : Keyword, IConditionAction
{
	public Statement? condition { get; set; }

	public ElseAction(Token keywordToken) : base(keywordToken)
	{
	}

	public override void print(int tabCount = 0)
	{
		Console.Write("else ");
		if (condition != null)
		{
			condition.print();
			Console.Write(' ');
		}
		Console.WriteLine('{');

		base.print(tabCount);

		Compiler.printTabs(tabCount);
		Console.Write('}');
	}
}
