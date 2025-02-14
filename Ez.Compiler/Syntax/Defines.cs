namespace Ez;

using System;
using System.Linq;
using System.Collections.Generic;

// ---

public abstract class Definition
{
	public abstract void resolve(Scope? scope);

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

	public override void resolve(Scope? scope)
	{
		//Console.WriteLine("Resolve Assignment");
		node.resolve(scope);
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
	public Scope? scope;

	public List<Node> nodes;
	public List<Module>? modules { get; private set; } // !
	public List<TypeDefine>? typeDefines { get; private set; } // !
	public List<FuncDefine>? funcDefines { get; private set; } // !
	public List<VarDefine>? varDefines { get; private set; } // !

	public Scope(Scope? scope)
	{
		this.scope = scope;
		this.nodes = new List<Node>();
	}

	// ---

	public void addNode(Node node)
	{
		this.nodes.Add(node);

		if (node is Module module) { this.addModule(module); }
		else if (node is TypeDefine typeDef) { this.addTypeDef(typeDef); }
		else if (node is FuncDefine funcDef) { this.addFuncDef(funcDef); }
		else if (node is VarDefine varDef) { this.addVarDef(varDef); }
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

	public KeyType? resolveName(Name name, bool lookUp = false)
	{
		KeyType? result = null;

		if (this.modules != null)
		{
			foreach (var module in this.modules)
			{
				if (module.nameToken.isToken(name.token))
				{
					result = module;
					break;
				}
			}
		}

		if (result == null && this.typeDefines != null)
		{
			foreach (var typeDefine in this.typeDefines)
			{
				if (typeDefine.nameToken.isToken(name.token))
				{
					result = typeDefine;
					break;
				}
			}
		}

		if (result == null && this.funcDefines != null)
		{
			foreach (var funcDefine in this.funcDefines)
			{
				if (funcDefine.nameToken.isToken(name.token))
				{
					result = funcDefine;
					break;
				}
			}
		}

		if (result == null && this.varDefines != null)
		{
			foreach (var varDefine in this.varDefines)
			{
				//Console.WriteLine();
				//Console.Write(" > ");
				//varDefine.nameToken.write();
				//Console.Write(' ');
				//name.token.write();
				//Console.WriteLine();

				if (varDefine.nameToken.isToken(name.token))
				{
					result = varDefine;
					break;
				}
			}
		}

		if (result != null) return result;
		else if (lookUp && this.scope != null)
		{
			//Console.WriteLine("^");
			return this.scope.resolveName(name, lookUp);
		}
		else return null;
	}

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

	public override void resolve(Scope? scope)
	{
		//Console.WriteLine("Resolve Scope");
		foreach (var node in this.nodes)
		{
			node.resolve(this); // NOTE: Pass in self as scope instead of incoming parameter.
		}
	}
}

public class LocalScope : Scope
{
	public Token openToken;
	public Token closeToken;

	public LocalScope(Scope? scope/*Token openToken, Token closeToken*/) : base(scope)
	{
		//this.openToken = openToken;
		//this.closeToken = closeToken;
	}

	//public override void resolve(Scope? scope)
	//{
	//	Console.WriteLine("Resolve LocalScope");
	//}
}

public class SourceScope : Scope
{
	public List<SourceFile> sourceFiles;

	public SourceScope(Scope? scope) : base(scope)
	{
		this.sourceFiles = new List<SourceFile>();
	}

	public void addSource(SourceFile source)
	{
		this.sourceFiles.Add(source);
	}

	//public override void resolve(Scope? scope)
	//{
	//	Console.WriteLine("Resolve SourceScope");
	//}
}

// ---

public abstract class KeyType : Node
{
	public Token? keyToken;
	public Token nameToken;
	public Definition? definition;

	public KeyType(Token? keyToken, Token nameToken, Definition? definition) : base()
	{
		this.keyToken = keyToken;
		this.nameToken = nameToken;
		this.definition = definition;
	}

	public override void resolve(Scope? scope, bool lookUp = true)
	{
		if (definition != null)
		{
			definition.resolve(scope);
		}
	}
}

public abstract class KeyDefine : KeyType
{
	public Token? meToken;
	public TypeName? typeName;

	public KeyDefine(Token? keyToken, Token? meToken, Token nameToken, TypeName? TypeName, Definition? definition) : base(keyToken, nameToken, definition)
	{
		this.meToken = meToken;
		this.typeName = TypeName;
	}

	public override void resolve(Scope? scope, bool lookUp = true)
	{
		if (this.typeName != null)
		{
			this.typeName.resolve(scope);
		}

		base.resolve(scope);
	}
}

public class Module : KeyType
{
	public Module(Token? keyToken, Token nameToken, Definition? definition) : base(keyToken, nameToken, definition)
	{ }

	public override void resolve(Scope? scope, bool lookUp = true)
	{
		//Console.WriteLine("Resolve Module");
		base.resolve(scope);
	}
}

public class TypeDefine : KeyDefine
{
	public TypeDefine(Token? keyToken, Token? meToken, Token nameToken, TypeName? typeName, Definition? definition) : base(keyToken, meToken, nameToken, typeName, definition)
	{
		
	}

	public override void resolve(Scope? scope, bool lookUp = true)
	{
		//Console.WriteLine("Resolve TypeDefine");
		base.resolve(scope);
	}
}

public class FuncDefine : KeyDefine
{
	public List<Parameter>? parameters;

	public FuncDefine(Token? keyToken, Token? meToken, Token nameToken, TypeName? typeName, List<Parameter>? parameters, Definition? definition) : base(keyToken, meToken, nameToken, typeName, definition)
	{
		this.parameters = parameters;
	}

	public override void resolve(Scope? scope, bool lookUp = true)
	{
		//Console.WriteLine("Resolve FuncDefine");

		if (this.parameters != null)
		{
			foreach (var param in this.parameters)
			{
				param.resolve(scope);
			}
		}

		base.resolve(scope);
	}
}

public class VarDefine : KeyDefine
{
	public VarDefine(Token? keyToken, Token? meToken, Token nameToken, TypeName? typeName, Definition? definition) : base(keyToken, meToken, nameToken, typeName, definition)
	{
	}

	public override void resolve(Scope? scope, bool lookUp = true)
	{
		//Console.WriteLine("Resolve VarDefine");
		base.resolve(scope);
	}
}

public class Parameter : Node
{
	public Token nameToken;
	public TypeName? typeName;

	public Parameter(Token nameToken, TypeName? typeName)
	{
		this.nameToken = nameToken;
		this.typeName = typeName;
	}

	public override void resolve(Scope? scope, bool lookUp = true)
	{
		Console.WriteLine("Resolve Parameter");
	}
}
