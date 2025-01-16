//using System.IO;
//using System.Xml;
//using EzCompiler = Ez.Compiler.Compiler;

namespace Ez.Terminal
{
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

				var package = new Package(null, Path.GetFileName(workingDir));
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
					if (string.Equals(module.name, mainName))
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

		private static void loadSourceFile(SourceDefine define, string filePath, string[] pathSegments, int pathSegmentIndex)
		{
			// Recursively find and create Module definitions per filepath.

			// Find or create the module for this segment.
			var moduleName = pathSegments[pathSegmentIndex].Split('-')[0]; // Namespace by filename text BEFORE hypen.
			var module = define.modules.FirstOrDefault(m => string.Equals(m.name, moduleName));
			if (module == null)
			{
				module = new Module(define, moduleName);
				define.addModule(module);
			}

			var nextSegmentIndex = pathSegmentIndex + 1;
			if (nextSegmentIndex >= pathSegments.Length)
			{
				var source = new Source(module, filePath);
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
				parseDefineSources(package);
			}

			Console.WriteLine("!!!");
		}

		private static void parseDefineSources(SourceDefine define)
		{
			Console.WriteLine($"\n - Module: {define.name}");

			// Parse all sources.
			foreach (var source in define.sources)
			{
				Console.WriteLine($"   - {source.path}");
				
				var parser = new Parser();
				while (!parser.isDone)
				{
					parseStep(define, source, ref parser);
				}
			}

			// Parse all sub modules.
			foreach (var module in define.modules)
			{
				parseDefineSources(module);
			}
		}

		private static void parseStep(Context context, Source source, ref Parser parser)
		{
			switch (parser.token.kind)
			{
				case Token.Kind.LowerCaseWord: parseLowerCaseWord(context, source, ref parser); break;
				case Token.Kind.UpperCaseWord: parseUpperCaseWord(context, source, ref parser); break;
				
				case Token.Kind.OpenBrace: parseBraces(context, source, ref parser); break;
				case Token.Kind.OpenBracket: parseBrackets(context, source, ref parser); break;
				case Token.Kind.OpenParameter: parseParameters(context, source, ref parser); break;

				default: parser.readNextToken(source); break;
			}
		}

		private static void parseUntil(Context context, Source source, ref Parser parser, Token.Kind breakKind)
		{
			while (!parser.isDone && parser.token.kind != breakKind)
			{
				parseStep(context, source, ref parser);
			}
		}

		private static void parseBraces(Context context, Source source, ref Parser parser)
		{
			//Assert(parser.token.kind == Token.Kind.OpenBrace);
			parser.readNextToken(source);
			parseUntil(context, source, ref parser, Token.Kind.CloseBrace);
			parser.readNextToken(source);
		}

		private static void parseBrackets(Context context, Source source, ref Parser parser)
		{
			//Assert(parser.token.kind == Token.Kind.OpenBracket);
			parser.readNextToken(source);
			parseUntil(context, source, ref parser, Token.Kind.CloseBracket);
			parser.readNextToken(source);
		}

		private static void parseParameters(Context context, Source source, ref Parser parser)
		{
			//Assert(parser.token.kind == Token.Kind.OpenParameter);
			parser.readNextToken(source);
			parseUntil(context, source, ref parser, Token.Kind.CloseParameter);
			parser.readNextToken(source);
		}

		private static void parseLowerCaseWord(Context context, Source source, ref Parser parser)
		{
			var wordToken = parser.token;
			var wordText = source.getTokenText(wordToken);

			parser.readNextToken(source);

			if (parser.token.kind == Token.Kind.ColonOperator)
			{
				parser.readNextToken(source);

				if (parser.token.kind == Token.Kind.UpperCaseWord)
				{
					var varTypeToken = parser.token;
					var varTypeName = source.getTokenText(parser.token);

					var varDef = new VarDef(context, wordText, wordToken, varTypeName, varTypeToken);
					context.addVarDef(varDef);

					parser.readNextToken(source);
				}
				else
				{
					Console.WriteLine("ERROR - Expected type name after variable definition.");
				}
			}
			else if (parser.token.kind == Token.Kind.OpenParameter)
			{
				var funcTypeToken = parser.token;
				var funcTypeName = source.getTokenText(parser.token);

				var funcDef = new FuncDef(context, wordText, wordToken, funcTypeName, funcTypeToken);
				context.addFuncDef(funcDef);

				parseParameters(funcDef, source, ref parser);

				if (parser.token.kind == Token.Kind.OpenBrace)
				{
					parseBraces(funcDef, source, ref parser);
				}
			}
			else if (parser.token.kind == Token.Kind.OpenBrace)
			{
				var module = new Module(context, wordText, wordToken);
				context.addModule(module);

				parseBraces(module, source, ref parser);
			}
		}

		private static void parseUpperCaseWord(Context context, Source source, ref Parser parser)
		{
			var wordToken = parser.token;
			var wordText = source.getTokenText(wordToken);

			parser.readNextToken(source);

			if (parser.token.kind == Token.Kind.ColonOperator)
			{
				parser.readNextToken(source);

				if (parser.token.kind == Token.Kind.UpperCaseWord)
				{
					var baseTypeToken = parser.token;
					var baseTypeName = source.getTokenText(parser.token);

					var typeDef = new TypeDef(context, wordText, wordToken, baseTypeName, baseTypeToken);
					context.addTypeDef(typeDef);

					parser.readNextToken(source);

					if (parser.token.kind == Token.Kind.OpenBrace)
					{
						parseBraces(typeDef, source, ref parser);
					}
				}
				else
				{
					Console.WriteLine("ERROR - Expected type name after variable definition.");
				}
			}
			else if (parser.token.kind == Token.Kind.OpenBrace)
			{
				var module = new Module(context, wordText, wordToken);
				context.addModule(module);

				parseBraces(module, source, ref parser);
			}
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
				Console.WriteLine($"MainModule => {mainModule.name}");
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

			QuestionMark,
			ExclamationMark,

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

			// Scopes
			OpenBrace, CloseBrace,
			OpenBracket, CloseBracket,
			OpenParameter, CloseParameter,
		}

		public Kind kind;
		public int startIndex;
		public int stopIndex;
		public int lineNumber;
	}

	public struct Parser
	{
		public Token token;
		public int index;
		public int line;

		public bool isDone { get; private set; }

		// ---

		public Parser()
		{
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

		public void readNextToken(Source source)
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

		private bool incrementIndex(Source source)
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

		private void skipWhile(Source source, char[] characterSet)
		{
			var currentChar = source.text[this.index];
			while (inCharacterSet(currentChar, characterSet))
			{
				if (!this.incrementIndex(source)) { return; }
				currentChar = source.text[this.index];
			}
		}

		private void skipUntil(Source source, char character)
		{
			var currentChar = source.text[this.index];
			while (currentChar != character)
			{
				if (!this.incrementIndex(source)) { return; }
				currentChar = source.text[this.index];
			}
		}

		private void skipUntil(Source source, char[] characterSet)
		{
			var currentChar = source.text[this.index];
			while (!inCharacterSet(currentChar, characterSet))
			{
				if (!this.incrementIndex(source)) { return; }
				currentChar = source.text[this.index];
			}
		}

		private void readWhile(Source source, char[] characterSet)
		{
			this.token.startIndex = this.index;

			var currentChar = source.text[this.index];
			while (inCharacterSet(currentChar, characterSet))
			{
				if (!this.incrementIndex(source))
				{
					this.token.stopIndex = this.index;
					return;
				}

				currentChar = source.text[this.index];
			}

			this.token.stopIndex = this.index;
		}

		private void readUntil(Source source, char character, bool includeChar = false)
		{
			this.token.startIndex = this.index;

			var currentChar = source.text[this.index];
			while (currentChar != character)
			{
				if (!this.incrementIndex(source))
				{
					this.token.stopIndex = this.index;
					return;
				}

				currentChar = source.text[this.index];
			}

			if (includeChar) { this.incrementIndex(source); }
			this.token.stopIndex = this.index;
		}

		private void readUntil(Source source, char[] characterSet)
		{
			this.token.startIndex = this.index;

			var currentChar = source.text[this.index];
			while (!inCharacterSet(currentChar, characterSet))
			{
				if (!this.incrementIndex(source))
				{
					this.token.stopIndex = this.index;
					return;
				}

				currentChar = source.text[this.index];
			}

			this.token.stopIndex = this.index;
		}

		private void readSingle(Source source)
		{
			this.token.startIndex = this.index;
			this.token.stopIndex = this.index + 1;

			this.incrementIndex(source);
		}

		// ---

		private void skipComment(Source source)
		{
			this.skipUntil(source, NewLineChars);
			this.token.kind = Token.Kind.Invalid;
		}

		private void readNewLine(Source source, char currentChar)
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

		private void readWhitespace(Source source)
		{
			this.token.kind = Token.Kind.Invalid;
			this.skipWhile(source, WhiteSpaceChars);
		}

		private void readOperator(Source source, char currentChar)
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

		private void readScope(Source source, char currentChar)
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

		private void readNumberLiteral(Source source)
		{
			this.readWhile(source, NumberChars);
			this.token.kind = Token.Kind.NumberLiteral; // TODO: Detect if number literal is Integer or Floating-Point.
		}

		private void readTextLiteral(Source source, char currentChar)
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

			this.token.startIndex--; // Decrement to include open quote (skipped above).
		}

		private void readLowerCaseWord(Source source)
		{
			this.readWhile(source, WordChars);

			var word = source.getTokenText(this.token);
			if (string.Equals(word, "as")) { this.token.kind = Token.Kind.AsKeyword; }
			else if (string.Equals(word, "is")) { this.token.kind = Token.Kind.IsKeyword; }
			else if (string.Equals(word, "if")) { this.token.kind = Token.Kind.IfKeyword; }
			else if (string.Equals(word, "else")) { this.token.kind = Token.Kind.ElseKeyword; }
			else if (string.Equals(word, "for")) { this.token.kind = Token.Kind.ForKeyword; }
			else if (string.Equals(word, "and")) { this.token.kind = Token.Kind.AndKeyword; }
			else if (string.Equals(word, "or")) { this.token.kind = Token.Kind.OrKeyword; }
			else if (string.Equals(word, "return")) { this.token.kind = Token.Kind.ReturnKeyword; }
			else if (string.Equals(word, "yield")) { this.token.kind = Token.Kind.YieldKeyword; }
			else { this.token.kind = Token.Kind.LowerCaseWord; }
		}

		private void readUpperCaseWord(Source source)
		{
			this.readWhile(source, WordChars);
			this.token.kind = Token.Kind.UpperCaseWord;
		}

		private void readUnknownCharacter(Source source)
		{
			Console.WriteLine($"ERROR - Unknown character on line {this.line}: `{source.text[this.index]}`");
			this.token.kind = Token.Kind.Invalid;
			this.incrementIndex(source);
		}
	}

	// --- --- --- //

	public class Source
	{
		public SourceContext context; // !

		public string path;
		public string name;
		public string text;

		public Source(SourceContext context, string path) : base()
		{
			this.context = context;

			this.path = path;
			this.name = Path.GetFileName(path);
			this.text = File.ReadAllText(path);
		}

		public string getTokenText(Token token)
		{
			var wordLength = token.stopIndex - token.startIndex;
			return this.text.Substring(token.startIndex, wordLength);
		}
	}

	// ---

	public interface IStatement
	{
		public Context? context { get; } // !
	}

	public interface IContext
	{
		public List<Statement> statements { get; }
		public List<Module> modules { get; } // !
		public List<TypeDef> typeDefs { get; } // !
		public List<FuncDef> funcDefs { get; } // !
		public List<VarDef> varDefs { get; } // !
	}

	public abstract class Statement : IStatement
	{
		public Context? context { get; private set; } // !
		public int index = -1;

		public Statement(Context? context)
		{
			this.context = context;
		}

		public abstract void print(string tabStr = "");
	}

	public abstract class Context : Statement, IContext
	{
		public List<Statement> statements { get; private set; }
		public List<Module> modules { get; private set; } // !
		public List<TypeDef> typeDefs { get; private set; } // !
		public List<FuncDef> funcDefs { get; private set; } // !
		public List<VarDef> varDefs { get; private set; } // !

		public Context(Context? context) : base(context)
		{
			this.statements = new List<Statement>();
			this.modules = new List<Module>();
			this.typeDefs = new List<TypeDef>();
			this.funcDefs = new List<FuncDef>();
			this.varDefs = new List<VarDef>();
		}

		public void addStatement(Statement statement)
		{
			statement.index = this.statements.Count;
			this.statements.Add(statement);
		}

		public void addModule(Module module)
		{
			this.addStatement(module);
			this.modules.Add(module);
		}

		public void addTypeDef(TypeDef typeDef)
		{
			this.addStatement(typeDef);
			this.typeDefs.Add(typeDef);
		}

		public void addFuncDef(FuncDef funcDef)
		{
			this.addStatement(funcDef);
			this.funcDefs.Add(funcDef);
		}

		public void addVarDef(VarDef varDef)
		{
			this.addStatement(varDef);
			this.varDefs.Add(varDef);
		}

		public override void print(string tabStr = "")
		{
			var subTabStr = tabStr + '\t';
			foreach (var statement in this.statements)
			{
				statement.print(subTabStr);
			}
		}

		//public Module? findModule(string name)
		//{
		//	foreach (var module in this.modules)
		//	{
		//		if (string.Equals(module.name, name)) return module;
		//	}
		//	return null;
		//}
	}

	public abstract class SourceContext : Context
	{
		public List<Source> sources { get; private set; }

		public SourceContext(Context? context) : base(context)
		{ 
			this.sources = new List<Source>();
		}

		public void addSource(Source source)
		{
			this.sources.Add(source);
		}
	}

	// ---

	interface IDefine
	{
		public string name { get; }
	}

	public abstract class Define : Statement, IDefine
	{
		public string name { get; private set; }
		public Token nameToken { get; private set; }

		public Define(Context? context, string name, Token nameToken = new Token()) : base(context)
		{
			this.name = name;
			this.nameToken = nameToken;
		}
	}

	public abstract class ContextDefine : Context, IDefine
	{
		public string name { get; private set; }
		public Token nameToken { get; private set; }

		public ContextDefine(Context? context, string name, Token nameToken = new Token()) : base(context)
		{
			this.name = name;
			this.nameToken = nameToken;
		}
	}

	public abstract class SourceDefine : SourceContext, IDefine
	{
		public string name { get; private set; }
		public Token? nameToken { get; private set; }

		public SourceDefine(Context? context, string name, Token? nameToken = null) : base(context)
		{
			this.name = name;
			this.nameToken = nameToken;
		}

		public override void print(string tabStr = "")
		{
			if (this.sources.Count > 0)
			{
				foreach (var source in this.sources)
				{
					Console.WriteLine($"{tabStr}\t--- {source.name} ---");
					//Console.WriteLine(source.text);
					//Console.WriteLine("---");
				}
			}

			base.print(tabStr);
		}
	}

	// ---

	public class Module : SourceDefine
	{
		public Module(Context? context, string name, Token? nameToken = null) : base(context, name, nameToken) { }

		public override void print(string tabStr = "")
		{
			Console.WriteLine($"{tabStr}{this.name}: Module {{");
			base.print(tabStr);
			Console.WriteLine($"{tabStr}}}");
		}
	}

	public class Package : SourceDefine
	{
		public Package(Context? context, string name) : base(context, name) { }

		public override void print(string tabStr = "")
		{
			Console.WriteLine($"{tabStr}{this.name}: Package {{");
			base.print(tabStr);
			Console.WriteLine($"{tabStr}}}");
		}
	}

	public interface ITypedDefinition
	{
		public string typeName { get; }
		public Token typeToken { get; }
	}

	public class TypeDef : SourceDefine, ITypedDefinition
	{
		public string typeName { get; private set; }
		public Token typeToken { get; private set; }
		
		public TypeDef(Context? context, string name, Token nameToken, string typeName, Token typeToken) : base(context, name, nameToken)
		{
			this.typeName = typeName;
			this.typeToken = typeToken;
		}

		public override void print(string tabStr = "")
		{
			Console.WriteLine($"{tabStr}{this.name}: {this.typeName} {{");
			base.print(tabStr);
			Console.WriteLine($"{tabStr}}}");
		}
	}

	public class FuncDef : ContextDefine, ITypedDefinition
	{
		public string typeName { get; private set; }
		public Token typeToken { get; private set; }

		public FuncDef(Context? context, string name, Token nameToken, string typeName, Token typeToken) : base(context, name, nameToken)
		{
			this.typeName = typeName;
			this.typeToken = typeToken;
		}

		public override void print(string tabStr = "")
		{
			Console.WriteLine($"{tabStr}{this.name}() {{");
			base.print(tabStr);
			Console.WriteLine($"{tabStr}}}");
		}
	}

	public class VarDef : Define, ITypedDefinition
	{
		public string typeName { get; private set; }
		public Token typeToken { get; private set; }

		public VarDef(Context? context, string name, Token nameToken, string typeName, Token typeToken) : base(context, name, nameToken)
		{
			this.typeName = typeName;
			this.typeToken = typeToken;
		}

		public override void print(string tabStr = "")
		{
			Console.WriteLine($"{tabStr}{this.name}: {this.typeName}");
		}
	}
}
