namespace Ez.Compiler;

public struct Parser
{
	private Lexer lexer;
	//private Token token;

	public bool isDone => lexer.isDone; // TODO: Replace with function which checks lexer/source length.

	public Parser(SourceFile source)
	{
		this.lexer = new Lexer(source);
		//this.token = new Token(source);
	}

	// --.

	private void printDebug()
	{
		this.printError("<--------------------------------- DEBUG");
	}

	private void printError(string message)
	{
		Console.Write($"ERROR - '{this.lexer.source.name}' line {this.lexer.line} - `");
		this.lexer.token.write();
		Console.WriteLine($"`: {message}");
	}

	private void printErrorAndSkip(string message)
	{
		Console.Write($"ERROR - '{this.lexer.source.name}' line {this.lexer.line} - `");
		this.lexer.token.write();
		Console.WriteLine($"`: {message}");

		this.lexer.readNextToken();
	}

	// ---

	public Node? parseStatement(bool inSequence = false)
	{
		Node? node;

		switch (this.lexer.token.kind)
		{
			//case Token.Kind.MeKeyword: statement = this.parseMeKeyword(); break;

			case Token.Kind.DefKeyword: node = this.parseDefKeyword(); break;
			case Token.Kind.VarKeyword: node = this.parseVarKeyword(); break;
			case Token.Kind.TheKeyword: node = this.parseTheKeyword(); break;
			case Token.Kind.TypeKeyword: node = this.parseTypeKeyword(); break;
			//case Token.Kind.EnumKeyword: statement = this.parseEnumKeyword(); break;
			case Token.Kind.FuncKeyword: node = this.parseFuncKeyword(); break;

			case Token.Kind.IfKeyword: node = this.parseIfAction(); break;
			case Token.Kind.ElseKeyword: node = this.parseElseAction(); break;

			case Token.Kind.LowerCaseWord:
			case Token.Kind.UpperCaseWord:
				node = this.parseWordOrSequence(null, inSequence);
				break;

			//case Token.Kind.OpenBrace:
			//case Token.Kind.OpenBracket:
			//case Token.Kind.OpenParameter:
			//	return this.parseParameters();

			case Token.Kind.NoneLiteral:
			case Token.Kind.TrueLiteral:
			case Token.Kind.FalseLiteral:
			case Token.Kind.NumberLiteral:
			case Token.Kind.TextLiteral:
				node = this.parseLiteral();
				break;

			default:
				this.lexer.readNextToken();
				node = null;
				break;
		}

		if (!inSequence && node != null)
		{
			switch (this.lexer.token.kind)
			{
				case Token.Kind.EqualOperator:
				case Token.Kind.PlusOperator:
				case Token.Kind.MinusOperator:
				case Token.Kind.MultiplyOperator:
				case Token.Kind.DivideOperator:
					var operation = this.parseOperator(node);
					if (operation != null) { node = operation; }
					break;
			}
		}

		return node;
	}

	private Node? parseSequence(Node firstNode)
	{
		var sequence = new Sequence()
		{
			items = {
				new Sequence.Item { node = firstNode }
			}
		};

		while (!this.lexer.isDone && this.lexer.token.kind == Token.Kind.DotOperator)
		{
			var separatorToken = this.lexer.token;

			this.lexer.readNextToken();

			var nextStatement = this.parseStatement(true);
			if (nextStatement == null) break;

			sequence.items.Add(new Sequence.Item
			{
				token = separatorToken,
				node = nextStatement
			});
		}

		return sequence;
	}

	private void parseEnclosure(Scope scope)
	{
		if (this.lexer.token.kind != Token.Kind.OpenBrace) return;

		this.lexer.readNextToken();

		while (!this.lexer.isDone && this.lexer.token.kind != Token.Kind.CloseBrace)
		{
			var statement = this.parseStatement();
			if (statement != null) { scope.add(statement); }
		}

		this.lexer.readNextToken();
	}

	private void parseTypeNameParameters(TypeName typeName)
	{
		if (this.lexer.token.kind != Token.Kind.OpenBracket) return;

		this.lexer.readNextToken();

		while (!this.lexer.isDone && this.lexer.token.kind != Token.Kind.CloseBracket)
		{
			var parameter = this.parseTypeNameParameter();
			if (parameter != null) { typeName.addParameter(parameter); }
		}

		this.lexer.readNextToken();
	}

	private void parseFuncDefParameters(FuncDefine funcDef)
	{
		if (this.lexer.token.kind != Token.Kind.OpenParameter) return;

		this.lexer.readNextToken();

		while (!this.lexer.isDone && this.lexer.token.kind != Token.Kind.CloseParameter)
		{
			var parameter = this.parseParameter();
			if (parameter != null) { funcDef.addParameter(parameter); }
		}

		this.lexer.readNextToken();
	}

	private void parseFuncCallParameters(FuncCall funcCall)
	{
		if (this.lexer.token.kind != Token.Kind.OpenParameter) return;

		this.lexer.readNextToken();

		while (!this.lexer.isDone && this.lexer.token.kind != Token.Kind.CloseParameter)
		{
			var statement = this.parseStatement();
			if (statement != null) { funcCall.addParameter(statement); }
		}

		this.lexer.readNextToken();
	}

	// ---

	private Parammeter? parseParameter()
	{
		switch (this.lexer.token.kind)
		{
			case Token.Kind.LowerCaseWord:
			case Token.Kind.UpperCaseWord:
				break;

			default:
				this.printErrorAndSkip("Unexpected parameter token.");
				return null;
		}

		var nameToken = this.lexer.token;

		this.lexer.readNextToken();

		var typeName = this.parseTypeName();
		var parameter = new Parammeter(nameToken, typeName);

		if (this.lexer.token.kind == Token.Kind.CommaOperator)
		{
			this.lexer.readNextToken(); // Skip `,` operator for next parameter.
		}

		return parameter;
	}

	private TypeName? parseTypeNameParameter()
	{
		if (this.lexer.token.kind != Token.Kind.UpperCaseWord)
		{
			this.printError("Unexpected type parameter token.");
			return null;
		}

		var parameter = this.parseTypeName();

		if (this.lexer.token.kind == Token.Kind.CommaOperator)
		{
			this.lexer.readNextToken(); // Skip `,` operator for next parameter.
		}

		return parameter;
	}

	// ---

	private Node? parseWordOrSequence(Token? meToken, bool inSequence)
	{
		Node? node;
		switch (this.lexer.token.kind)
		{
			case Token.Kind.LowerCaseWord: node = this.parseNameOrCall(); break;
			case Token.Kind.UpperCaseWord: node = this.parseTypeName(); break;
			default: node = null; break;
		}

		if (node == null)
		{
			this.printError("Unexpected word kind.");
			return null;
		}

		if (!inSequence && this.lexer.token.kind == Token.Kind.DotOperator)
		{
			var sequence = this.parseSequence(node);
			if (sequence != null) { node = sequence; }
		}

		return node;
	}

	private Token? parseDefMeToken()
	{
		if (this.lexer.token.kind != Token.Kind.MeKeyword)
		{
			//this.printError("Expected `me` keyword.");
			return null;
		}

		var meToken = this.lexer.token;

		this.lexer.readNextToken();

		if (this.lexer.token.kind == Token.Kind.DotOperator)
		{
			this.lexer.readNextToken();
		}
		else
		{
			this.printErrorAndSkip("Expected `.` after `me` keyword.");
		}

		return meToken;
	}

	private Node? parseAssignment()
	{
		if (this.lexer.token.kind == Token.Kind.EqualOperator)
		{
			this.lexer.readNextToken();
			return this.parseStatement();
		}

		return null;
	}

	// ---

	private VarDefine? parseDefKeyword()
	{
		return this.parseVarKeyword();
	}

	private VarDefine? parseVarKeyword()
	{
		var keyToken = this.lexer.token;
		if (keyToken.kind != Token.Kind.VarKeyword)
		{
			this.printError("Invalid keyword token.");
			return null;
		}

		this.lexer.readNextToken();

		var meToken = this.parseDefMeToken();
		var nameToken = this.lexer.token;

		if (nameToken.kind != Token.Kind.LowerCaseWord)
		{
			this.printError("Expected type name after variable definition.");
			return null;
		}

		this.lexer.readNextToken();

		var typeName = this.parseTypeName();
		var assignment = this.parseAssignment();

		return new VarDefine(keyToken, meToken, nameToken, typeName, assignment);
	}

	private Module? parseTheKeyword()
	{
		var keyToken = this.lexer.token;
		if (keyToken.kind != Token.Kind.TheKeyword)
		{
			this.printError("Invalid keyword token.");
			return null;
		}

		this.lexer.readNextToken();

		var meToken = this.parseDefMeToken();
		var nameToken = this.lexer.token;

		switch (nameToken.kind)
		{
			case Token.Kind.LowerCaseWord:
			case Token.Kind.UpperCaseWord:
				break;

			default:
				this.printError("Unexpected token after definition.");
				return null;
		}

		var existingModule = this.lexer.source.scope.modules?.FirstOrDefault(m => m.nameToken.isToken(nameToken));
		if (existingModule != null)
		{
			this.printError($"A definition of `{this.lexer.token.toText()}` already exists.");
		}

		//var module = (existingModule != null) ? existingModule : new Module(keyToken, meToken, nameToken);
		var module = new Module(keyToken, meToken, nameToken);

		//var typeName = (this.lexer.token.kind == Token.Kind.UpperCaseWord) ? this.parseTypeName() : null;
		//var assignment = (this.lexer.token.kind == Token.Kind.EqualOperator) ? this.parseAssignment() : null;

		this.lexer.readNextToken();

		switch (this.lexer.token.kind)
		{
			case Token.Kind.OpenBrace: this.parseEnclosure(module); break;
			//case Token.Kind.EqualOperator: this.parseAssignment(module); break;
		}

		return module;
	}

	private TypeDefine? parseTypeKeyword()
	{
		var keyToken = this.lexer.token;
		if (keyToken.kind != Token.Kind.TypeKeyword)
		{
			this.printError("Invalid keyword token.");
			return null;
		}

		this.lexer.readNextToken();

		var nameToken = this.lexer.token;
		if (nameToken.kind != Token.Kind.UpperCaseWord)
		{
			this.printError("Expected type name after type definition.");
			return null;
		}

		this.lexer.readNextToken();

		var typeName = this.parseTypeName();
		var typeDef = new TypeDefine(keyToken, null, nameToken, typeName);

		switch (this.lexer.token.kind)
		{
			case Token.Kind.OpenBrace: this.parseEnclosure(typeDef); break;
			//case Token.Kind.OpenBracket: this.parseEnclosure(typeDef); break;
		}

		return typeDef;
	}

	private Node? parseFuncKeyword()
	{
		var keyToken = this.lexer.token;
		if (keyToken.kind != Token.Kind.FuncKeyword)
		{
			this.printError("Invalid keyword token.");
			return null;
		}

		this.lexer.readNextToken();

		var meToken = this.parseDefMeToken();
		var nameToken = this.lexer.token;

		if (nameToken.kind != Token.Kind.LowerCaseWord)
		{
			this.printError("Expected type name after variable definition.");
			return null;
		}

		this.lexer.readNextToken();

		var funcDef = new FuncDefine(keyToken, meToken, nameToken);

		this.parseFuncDefParameters(funcDef);
		funcDef.typeName = this.parseTypeName();
		this.parseEnclosure(funcDef);

		return funcDef;
	}

	private Node? parseNameOrCall()
	{
		switch (this.lexer.token.kind)
		{
			case Token.Kind.LowerCaseWord:
			case Token.Kind.UpperCaseWord:
				break;

			default:
				this.printError("Invalid call.");
				return null;
		}

		var wordToken = this.lexer.token;

		this.lexer.readNextToken();

		if (this.lexer.token.kind == Token.Kind.OpenParameter)
		{
			var funcCall = new FuncCall(wordToken);
			this.parseFuncCallParameters(funcCall);
			return funcCall;
		}
		else
		{
			var name = new Name(wordToken);
			return name;
		}
	}

	private TypeName? parseTypeName()
	{
		if (this.lexer.token.kind != Token.Kind.UpperCaseWord) return null;

		var typeName = new TypeName(this.lexer.token);

		this.lexer.readNextToken();
		this.parseTypeNameParameters(typeName);

		switch (this.lexer.token.kind)
		{
			case Token.Kind.MultiplyOperator:
			case Token.Kind.QuestionMark:
			case Token.Kind.ExclamationMark:
				typeName.typeMarkToken = this.lexer.token;
				this.lexer.readNextToken();
				break;
		}

		return typeName;
	}

	// ---

	private Node? parseIfAction()
	{
		var ifAction = new IfAction(this.lexer.token);

		this.lexer.readNextToken();

		var condition = this.parseStatement();
		if (condition != null)
		{
			condition.scope = ifAction;
			ifAction.condition = condition;
		}
		else
		{
			this.printError("Expected condition after `if` keyword.");
		}

		if (this.lexer.token.kind == Token.Kind.OpenBrace)
		{
			this.parseEnclosure(ifAction);
		}

		return ifAction;
	}

	private Node? parseElseAction()
	{
		var elseAction = new ElseAction(this.lexer.token);

		this.lexer.readNextToken();

		var condition = this.parseStatement();
		if (condition != null)
		{
			condition.scope = elseAction;
			elseAction.condition = condition;
		}

		if (this.lexer.token.kind == Token.Kind.OpenBrace)
		{
			this.parseEnclosure(elseAction);
		}

		return elseAction;
	}

	// ---

	private Operator? parseOperator(Node nodeA)
	{
		var operatorToken = this.lexer.token;

		this.lexer.readNextToken();

		var nodeB = this.parseStatement();
		if (nodeB == null)
		{
			this.printError("Invalid statement after operator.");
			return null;
		}

		return new Operator(operatorToken, nodeA, nodeB);
	}

	private Literal parseLiteral()
	{
		var literal = new Literal(this.lexer.token);
		this.lexer.readNextToken();
		return literal;
	}
}
