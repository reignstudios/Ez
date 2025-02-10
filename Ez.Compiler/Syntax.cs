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

	public readonly SourceScope scope; // !

	public SourceFile(string path, string text, SourceScope scope) : base(text)
	{
		this.path = path;
		this.name = Path.GetFileName(path);
		//this.text = File.ReadAllText(path);
		this.scope = scope;
	}
}

// ---

public abstract class Node
{
	public Scope? scope; // !
	public int index = -1;

	public Node()
	{
	}
}

// ---

public interface HasModules
{
	public List<Module>? modules { get; } // !

	public void add(Node statement);
}

public abstract class Scope : Node, HasModules
{
	public List<Node>? nodes { get; private set; }
	public List<Module>? modules { get; private set; } // !
	public List<TypeDefine>? typeDefines { get; private set; } // !
	public List<FuncDefine>? funcDefines { get; private set; } // !
	public List<VarDefine>? varDefines { get; private set; } // !

	public Scope() : base()
	{
	}

	public void add(Node node)
	{
		this.addNode(node);

		if (node is Module module) { this.addModule(module); }
		else if (node is TypeDefine typeDef) { this.addTypeDef(typeDef); }
		else if (node is FuncDefine funcDef) { this.addFuncDef(funcDef); }
		else if (node is VarDefine varDef) { this.addVarDef(varDef); }
	}

	private void addNode(Node node)
	{
		if (this.nodes == null) this.nodes = new List<Node>();

		node.index = this.nodes.Count;
		node.scope = this;

		this.nodes.Add(node);
	}

	private void addModule(Module module)
	{
		if (this.modules == null) this.modules = new List<Module>();
		this.modules.Add(module);
	}

	private void addTypeDef(TypeDefine typeDef)
	{
		if (this.typeDefines == null) this.typeDefines = new List<TypeDefine>();
		this.typeDefines.Add(typeDef);
	}

	private void addFuncDef(FuncDefine funcDef)
	{
		if (this.funcDefines == null) this.funcDefines = new List<FuncDefine>();
		this.funcDefines.Add(funcDef);
	}
	private void addVarDef(VarDefine varDef)
	{
		if (this.varDefines == null) this.varDefines = new List<VarDefine>();
		this.varDefines.Add(varDef);
	}
}

//public class SourceScope : Scope
//{
//	public List<SourceFile> sourceFiles;
//}

//public class LocalScope : Scope
//{
//	public Token openToken;
//	public Token closeToken;
//}

public abstract class SourceScope : Scope
{
	public List<SourceFile> sources { get; private set; }

	public SourceScope() : base()
	{
		this.sources = new List<SourceFile>();
	}

	public void addSource(SourceFile source)
	{
		this.sources.Add(source);
	}
}

// ---

public abstract class ScopeDefine : Scope
{
	public Token? keyToken { get; private set; }
	public Token? meToken { get; private set; }
	public Token nameToken { get; private set; }

	public ScopeDefine(Token? keyToken, Token? meToken, Token nameToken) : base()
	{
		this.keyToken = keyToken;
		this.meToken = meToken;
		this.nameToken = nameToken;
	}
}

public abstract class SourceDefine : SourceScope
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

	public void add(Node statement)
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

public abstract class Define : Node
{
	public Token? keyToken;
	public Token? meToken;
	public Token nameToken;
	public TypeName? typeName;
	public Node? assignment;

	public Define(Token? keyToken, Token? meToken, Token nameToken) : base()
	{
		this.keyToken = keyToken;
		this.meToken = meToken;
		this.nameToken = nameToken;
	}
}

//public class KeyDefine : Node
//{
//	public Token? keyToken;
//	public Token? meToken;
//	public Name? name;
//	public Node? typeNode;
//	public Node? assignment;

//	public struct Name
//	{
//		public Token token;
//		//public Parameters parameters;
//	}
//}

public class Module : SourceDefine
{
	public Module(Token? keyToken, Token? meToken, Token nameToken) : base(keyToken, meToken, nameToken)
	{ }
}

public class TypeDefine : SourceDefine
{
	public TypeName? typeName;

	public TypeDefine(Token? keyToken, Token? meToken, Token nameToken, TypeName? TypeName) : base(keyToken, meToken, nameToken)
	{
		this.typeName = TypeName;
	}
}

public class FuncDefine : ScopeDefine
{
	public List<Parammeter>? parameters;
	public TypeName? typeName;

	public FuncDefine(Token? keyToken, Token? meToken, Token nameToken) : base(keyToken, meToken, nameToken)
	{
	}

	public void addParameter(Parammeter statement)
	{
		if (this.parameters == null) this.parameters = new List<Parammeter>();

		statement.scope = this;
		statement.index = parameters.Count;

		this.parameters.Add(statement);
	}
}

public class VarDefine : Define
{
	//public TypeName? typeName;
	//public Node? assignment; // TODO: Make all Definitions have an `assignment` Statement which replaces the current `statements` design.

	public VarDefine(Token? keyToken, Token? meToken, Token nameToken, TypeName? TypeName, Node? assignment) : base(keyToken, meToken, nameToken)
	{
		this.typeName = TypeName;
		this.assignment = assignment;
	}
}

// ---

public class Name : Node
{
	public Token token;

	public Name(Token token) : base()
	{
		this.token = token;
	}
}

public class Parammeter : Name
{
	public TypeName? typeName;
	//public Node? assignment; // TODO: Default assignments.

	public Parammeter(Token nameToken, TypeName? typeName) : base(nameToken)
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
	public List<Node>? parameters;

	public FuncCall(Token token) : base(token)
	{
		//this.name = new Word(name, nameToken);
	}

	public void addParameter(Node node)
	{
		if (this.parameters == null) this.parameters = new List<Node>();

		//node.context = this;
		//node.index = this.parameters.Count;

		this.parameters.Add(node);
	}
}

// ---

public class Operator : Node
{
	public Token token;
	public Node nodeA;
	public Node nodeB;

	public Operator(Token token, Node nodeA, Node nodeB) : base()
	{
		this.token = token;
		this.nodeA = nodeA;
		this.nodeB = nodeB;
	}
}

public class Literal : Node
{
	public Token token;

	public Literal(Token token) : base()
	{
		this.token = token;
	}
}

// ---

public class Sequence : Node
{
	public struct Item
	{
		public Token? token;
		public Node node;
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
	public Node? condition { get; }
}

public abstract class Keyword : Scope
{
	public Token token { get; private set; }

	public Keyword(Token token) : base()
	{
		this.token = token;
	}
}

public class IfAction : Keyword, IConditionAction
{
	public Node? condition { get; set; }

	public IfAction(Token keywordToken) : base(keywordToken)
	{
	}
}

public class ElseAction : Keyword, IConditionAction
{
	public Node? condition { get; set; }

	public ElseAction(Token keywordToken) : base(keywordToken)
	{
	}
}