namespace Ez.Compiler;

using System;
using System.IO;
using System.Collections.Generic;

public class Source
{
	public readonly string text;

	public Source(string text)
	{
		this.text = text;
	}
}

public class SourceFile : Source
{
	public readonly string path;
	public readonly string name;

	public readonly SourceContext context;

	public SourceFile(string path, string text, SourceContext context) : base(text)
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
	public Context? context; // !
	public int index = -1;

	public Statement()
	{
	}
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
}

public abstract class SourceContext : Context
{
	public List<SourceFile> sources { get; private set; }

	public SourceContext() : base()
	{
		this.sources = new List<SourceFile>();
	}

	public void addSource(SourceFile source)
	{
		this.sources.Add(source);
	}
}

// ---

public abstract class Define : Statement
{
	public Token? keyToken { get; private set; }
	public Token? meToken { get; private set; }
	public Token nameToken { get; private set; }

	public TypeName? typeName;
	public Statement? assignment;

	public Define(Token? keyToken, Token? meToken, Token nameToken) : base()
	{
		this.keyToken = keyToken;
		this.meToken = meToken;
		this.nameToken = nameToken;
	}
}

public abstract class ContextDefine : Context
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

public abstract class SourceDefine : SourceContext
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
}

public class TypeDef : SourceDefine
{
	public TypeName? typeName;

	public TypeDef(Token? keyToken, Token? meToken, Token nameToken, TypeName? TypeName) : base(keyToken, meToken, nameToken)
	{
		this.typeName = TypeName;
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
}

// ---

public class Name : Statement
{
	public Token token;

	public Name(Token token) : base()
	{
		this.token = token;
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
}

public class Literal : Statement
{
	public Token token;

	public Literal(Token token) : base()
	{
		this.token = token;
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
}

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
}

public class ElseAction : Keyword, IConditionAction
{
	public Statement? condition { get; set; }

	public ElseAction(Token keywordToken) : base(keywordToken)
	{
	}
}