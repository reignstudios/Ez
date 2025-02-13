namespace Ez;

using System;
using System.Linq;
using System.Collections.Generic;

// ---

public abstract class Definition
{
	public abstract void resolve(Node? context);

	public abstract Module? resolveModule(Token nameToken);
	public abstract TypeDefine? resolveTypeDefine(Token nameToken);
	public abstract FuncDefine? resolveFuncDefine(Token nameToken);
	public abstract VarDefine? resolveVarDefine(Token nameToken);
}

public class Assignment : Definition
{
	public Token equalToken;
	public Node node;

	public Assignment(Token equalToken, Node node)
	{
		this.equalToken = equalToken;
		this.node = node;
	}

	public override void resolve(Node? context)
	{
		Console.WriteLine("Resolve Assignment");
	}

	public override Module? resolveModule(Token nameToken)
	{
		return null; // TODO
	}

	public override TypeDefine? resolveTypeDefine(Token nameToken)
	{
		return null; // TODO
	}

	public override FuncDefine? resolveFuncDefine(Token nameToken)
	{
		return null; // TODO
	}

	public override VarDefine? resolveVarDefine(Token nameToken)
	{
		return null; // TODO
	}
}

public class Scope : Definition, HasModules
{
	public List<Line> lines;
	public List<Module>? modules { get; private set; } // !
	public List<TypeDefine>? typeDefines { get; private set; } // !
	public List<FuncDefine>? funcDefines { get; private set; } // !
	public List<VarDefine>? varDefines { get; private set; } // !

	public struct Line
	{
		public Node node;
		public int index;
	}

	public Scope()
	{
		this.lines = new List<Line>();
	}

	// ---

	public void addNode(Node node)
	{
		this.addLine(node);

		if (node is Module module) { this.addModule(module); }
		else if (node is TypeDefine typeDef) { this.addTypeDef(typeDef); }
		else if (node is FuncDefine funcDef) { this.addFuncDef(funcDef); }
		else if (node is VarDefine varDef) { this.addVarDef(varDef); }
	}

	private void addLine(Node node)
	{
		if (this.lines == null) this.lines = new List<Line>();

		var line = new Line();
		line.node = node;
		line.index = this.lines.Count;

		this.lines.Add(line);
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

	// ---

	public override Module? resolveModule(Token nameToken)
	{
		var module = this.modules?.FirstOrDefault(m => m.nameToken.isToken(nameToken));
		if (module != null) { return module; }
		else { return this.resolveModule(nameToken); }
	}

	public override TypeDefine? resolveTypeDefine(Token nameToken)
	{
		var typeDef = this.typeDefines?.FirstOrDefault(t => t.nameToken.isToken(nameToken));
		if (typeDef != null) { return typeDef; }
		else { return this.resolveTypeDefine(nameToken); }
	}

	public override FuncDefine? resolveFuncDefine(Token nameToken)
	{
		var funcDef = this.funcDefines?.FirstOrDefault(f => f.nameToken.isToken(nameToken));
		if (funcDef != null) { return funcDef; }
		else { return this.resolveFuncDefine(nameToken); }
	}

	public override VarDefine? resolveVarDefine(Token nameToken)
	{
		var varDef = this.varDefines?.FirstOrDefault(v => v.nameToken.isToken(nameToken));
		if (varDef != null) { return varDef; }
		else { return this.resolveVarDefine(nameToken); }
	}

	// ---

	public override void resolve(Node? context)
	{
		Console.WriteLine("Resolve Scope");
	}
}

public class LocalScope : Scope
{
	public Token openToken;
	public Token closeToken;

	public LocalScope(/*Token openToken, Token closeToken*/) : base()
	{
		//this.openToken = openToken;
		//this.closeToken = closeToken;
	}

	public override void resolve(Node? context)
	{
		Console.WriteLine("Resolve LocalScope");
	}
}

public class SourceScope : Scope
{
	public List<SourceFile> sourceFiles;

	public SourceScope() : base()
	{
		this.sourceFiles = new List<SourceFile>();
	}

	public void addSource(SourceFile source)
	{
		this.sourceFiles.Add(source);
	}

	public override void resolve(Node? context)
	{
		Console.WriteLine("Resolve SourceScope");
	}
}

// ---

public abstract class KeyDefine : Node
{
	public Token? keyToken;
	public Token? meToken;
	public Token nameToken;
	public TypeName? typeName;
	public Definition? definition;

	public KeyDefine(Token? keyToken, Token? meToken, Token nameToken) : base()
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

// ---

//public abstract class ScopeDefine : Scope
//{
//	public Token? keyToken { get; private set; }
//	public Token? meToken { get; private set; }
//	public Token nameToken { get; private set; }

//	public ScopeDefine(Token? keyToken, Token? meToken, Token nameToken) : base()
//	{
//		this.keyToken = keyToken;
//		this.meToken = meToken;
//		this.nameToken = nameToken;
//	}
//}

//public abstract class SourceDefine : SourceScope
//{
//	public Token? keyToken { get; private set; }
//	public Token? meToken { get; private set; }
//	public Token nameToken { get; private set; }

//	public SourceDefine(Token? keyToken, Token? meToken, Token nameToken) : base()
//	{
//		this.keyToken = keyToken;
//		this.meToken = meToken;
//		this.nameToken = nameToken;
//	}
//}

// ---

public class Module : KeyDefine//SourceDefine
{
	public Module(Token? keyToken, Token? meToken, Token nameToken) : base(keyToken, meToken, nameToken)
	{ }

	public override void resolve(Node? context)
	{
		Console.WriteLine("Resolve Module");
	}
}

public class TypeDefine : KeyDefine//SourceDefine
{
	//public TypeName? typeName;

	public TypeDefine(Token? keyToken, Token? meToken, Token nameToken, TypeName? TypeName) : base(keyToken, meToken, nameToken)
	{
		this.typeName = TypeName;
	}

	public override void resolve(Node? context)
	{
		Console.WriteLine("Resolve TypeDefine");
	}
}

public class FuncDefine : KeyDefine//ScopeDefine
{
	public List<Parammeter>? parameters;
	//public TypeName? typeName;

	public FuncDefine(Token? keyToken, Token? meToken, Token nameToken) : base(keyToken, meToken, nameToken)
	{
	}

	public void addParameter(Parammeter parameter)
	{
		if (this.parameters == null) this.parameters = new List<Parammeter>();

		//parameter.scope = this;
		//parameter.index = parameters.Count;

		this.parameters.Add(parameter);
	}

	public override void resolve(Node? context)
	{
		Console.WriteLine("Resolve FuncDefine");
	}

	// ---

	public class Parammeter : Node
	{
		public Token nameToken;
		public TypeName? typeName;
		//public Node? assignment; // TODO: Default assignments.

		public Parammeter(Token nameToken, TypeName? typeName)
		{
			this.nameToken = nameToken;
			this.typeName = typeName;
		}

		public override void resolve(Node? context)
		{
			Console.WriteLine("Resolve Parameter");
		}
	}
}

public class VarDefine : KeyDefine
{
	//public TypeName? typeName;
	//public Node? assignment; // TODO: Make all Definitions have an `assignment` Statement which replaces the current `statements` design.

	public VarDefine(Token? keyToken, Token? meToken, Token nameToken, TypeName? TypeName, Definition? definition) : base(keyToken, meToken, nameToken)
	{
		this.typeName = TypeName;
		this.definition = definition;
	}

	public override void resolve(Node? context)
	{
		Console.WriteLine("Resolve VarDefine");
	}
}
