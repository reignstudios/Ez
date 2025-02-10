namespace Ez.Compiler;

using System;
using System.IO;
using System.Collections.Generic;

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
			var moduleNameSource = new Source(moduleName);
			var moduleNameToken = new Token(moduleNameSource);
			moduleNameToken.kind = Token.Kind.UpperCaseWord; // TODO: Detect lower-case/upper-case.
			moduleNameToken.last = moduleName.Length;
			module = new Module(null, null, moduleNameToken);
			context.add(module);
		}

		var nextSegmentIndex = pathSegmentIndex + 1;
		if (nextSegmentIndex >= pathSegments.Length)
		{
			var source = new SourceFile(filePath, File.ReadAllText(filePath), module);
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

	private static Node? parseStatement(ref Parser parser, bool inSequence = false)
	{
		Node? node;

		switch (parser.token.kind)
		{
			//case Token.Kind.MeKeyword: statement = parseMeKeyword(ref parser); break;

			case Token.Kind.DefKeyword: node = parseDefKeyword(ref parser); break;
			case Token.Kind.VarKeyword: node = parseVarKeyword(ref parser); break;
			case Token.Kind.TheKeyword: node = parseTheKeyword(ref parser); break;
			case Token.Kind.TypeKeyword: node = parseTypeKeyword(ref parser); break;
			//case Token.Kind.EnumKeyword: statement = parseEnumKeyword(ref parser); break;
			case Token.Kind.FuncKeyword: node = parseFuncKeyword(ref parser); break;

			case Token.Kind.IfKeyword: node = parseIfAction(ref parser); break;
			case Token.Kind.ElseKeyword: node = parseElseAction(ref parser); break;

			case Token.Kind.LowerCaseWord:
			case Token.Kind.UpperCaseWord:
				node = parseWordOrSequence(ref parser, null, inSequence);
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
				node = parseLiteral(ref parser);
				break;

			default:
				parser.readNextToken();
				node = null;
				break;
		}

		if (!inSequence && node != null)
		{
			switch (parser.token.kind)
			{
				case Token.Kind.EqualOperator:
				case Token.Kind.PlusOperator:
				case Token.Kind.MinusOperator:
				case Token.Kind.MultiplyOperator:
				case Token.Kind.DivideOperator:
					var operation = parseOperator(ref parser, node);
					if (operation != null) { node = operation; }
					break;
			}
		}

		return node;
	}

	private static Node? parseSequence(ref Parser parser, Node firstNode)
	{
		var sequence = new Sequence()
		{
			items = {
				new Sequence.Item { node = firstNode }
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
				node = nextStatement
			});
		}

		return sequence;
	}

	private static void parseEnclosure(Scope scope, ref Parser parser)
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
			if (statement != null) { scope.add(statement); }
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

	private static void parseFuncDefParameters(FuncDefine funcDef, ref Parser parser)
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

	private static Parammeter? parseParameter(ref Parser parser)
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
		var parameter = new Parammeter(nameToken, typeName);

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

	private static Node? parseWordOrSequence(ref Parser parser, Token? meToken, bool inSequence)
	{
		Node? node;
		switch (parser.token.kind)
		{
			case Token.Kind.LowerCaseWord: node = parseNameOrCall(ref parser); break;
			case Token.Kind.UpperCaseWord: node = parseTypeName(ref parser); break;
			default: node = null; break;
		}

		if (node == null)
		{
			parseError(ref parser, "ICE - Unexpected word kind.");
			return null;
		}

		if (!inSequence && parser.token.kind == Token.Kind.DotOperator)
		{
			var sequence = parseSequence(ref parser, node);
			if (sequence != null) { node = sequence; }
		}

		return node;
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

	private static Node? parseAssignment(ref Parser parser)
	{
		if (parser.token.kind == Token.Kind.EqualOperator)
		{
			parser.readNextToken();
			return parseStatement(ref parser);
		}

		return null;
	}

	// ---

	private static VarDefine? parseDefKeyword(ref Parser parser)
	{
		return parseVarKeyword(ref parser);
	}

	private static VarDefine? parseVarKeyword(ref Parser parser)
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

		return new VarDefine(keyToken, meToken, nameToken, typeName, assignment);
	}

	private static Module? parseTheKeyword(ref Parser parser)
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

		var existingModule = parser.source.scope.modules?.FirstOrDefault(m => m.nameToken.isToken(nameToken));
		if (existingModule != null)
		{
			parseError(ref parser, $"A definition of `{parser.token.toText()}` already exists.");
		}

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

	private static TypeDefine? parseTypeKeyword(ref Parser parser)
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
		var typeDef = new TypeDefine(keyToken, null, nameToken, typeName);

		switch (parser.token.kind)
		{
			case Token.Kind.OpenBrace: parseEnclosure(typeDef, ref parser); break;
				//case Token.Kind.OpenBracket: parseEnclosure(typeDef, ref parser); break;
		}

		return typeDef;
	}

	private static Node? parseFuncKeyword(ref Parser parser)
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

		var funcDef = new FuncDefine(keyToken, meToken, nameToken);

		parseFuncDefParameters(funcDef, ref parser);
		funcDef.typeName = parseTypeName(ref parser);
		parseEnclosure(funcDef, ref parser);

		return funcDef;
	}

	private static Node? parseNameOrCall(ref Parser parser)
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

	private static Node? parseIfAction(ref Parser parser)
	{
		var ifAction = new IfAction(parser.token);

		parser.readNextToken();

		var condition = parseStatement(ref parser);
		if (condition != null)
		{
			condition.scope = ifAction;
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

	private static Node? parseElseAction(ref Parser parser)
	{
		var elseAction = new ElseAction(parser.token);

		parser.readNextToken();

		var condition = parseStatement(ref parser);
		if (condition != null)
		{
			condition.scope = elseAction;
			elseAction.condition = condition;
		}

		if (parser.token.kind == Token.Kind.OpenBrace)
		{
			parseEnclosure(elseAction, ref parser);
		}

		return elseAction;
	}

	// ---

	private static Operator? parseOperator(ref Parser parser, Node nodeA)
	{
		var operatorToken = parser.token;

		parser.readNextToken();

		var nodeB = parseStatement(ref parser);
		if (nodeB == null)
		{
			parseError(ref parser, "Invalid statement after operator.");
			return null;
		}

		return new Operator(operatorToken, nodeA, nodeB);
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
			var builder = new Builder();
			builder.printPackage(package);
			//package.print();
		}

		if (mainModule != null)
		{
			Console.Write("MainModule is ");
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
