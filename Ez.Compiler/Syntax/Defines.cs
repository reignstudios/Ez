namespace Ez;

using System;
using System.Linq;
using System.Collections.Generic;

// ---

public abstract class Definition
{
	public abstract void resolve(Scope? scope, Scope? subScope);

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

	public override void resolve(Scope? scope, Scope? subScope)
	{
		node.resolve(scope, null);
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
	public Node? owner; // !
	//public Scope? scope; // !

	public List<Node> nodes;
	public List<Module>? modules { get; private set; } // !
	public List<TypeDefine>? typeDefines { get; private set; } // !
	public List<FuncDefine>? funcDefines { get; private set; } // !
	public List<VarDefine>? varDefines { get; private set; } // !

	public Scope()//(Scope? scope)
	{
		//this.scope = scope;
		this.nodes = new List<Node>();
	}

	// ---

	public void addNode(Node node)
	{
		this.nodes.Add(node);

		if (node is Module module) { this.addModule(module); }
		else if (node is TypeDefine typeDef) { this.addTypeDefine(typeDef); }
		else if (node is FuncDefine funcDef) { this.addFuncDefine(funcDef); }
		else if (node is VarDefine varDef) { this.addVarDefine(varDef); }
	}

	private void addModule(Module module)
	{
		if (this.modules == null) this.modules = new List<Module>();
		this.modules.Add(module);
	}

	private void addTypeDefine(TypeDefine typeDef)
	{
		if (this.typeDefines == null) this.typeDefines = new List<TypeDefine>();
		this.typeDefines.Add(typeDef);
	}

	private void addFuncDefine(FuncDefine funcDef)
	{
		if (this.funcDefines == null) this.funcDefines = new List<FuncDefine>();
		this.funcDefines.Add(funcDef);
	}

	private void addVarDefine(VarDefine varDef)
	{
		if (this.varDefines == null) this.varDefines = new List<VarDefine>();
		this.varDefines.Add(varDef);
	}

	// ---

	public NamedDefine? ownerNamed()
	{
		if (this.owner is NamedDefine namedDefine) return namedDefine;
		return null;
	}

	public Scope? ownerScope()
	{
		if (this.owner is Module module) return module.scope;
		if (this.owner is TypeDefine typeDefine) return typeDefine.scope;
		if (this.owner is FuncDefine funcDefine) return funcDefine.scope;
		if (this.owner is VarDefine varDefine) return varDefine.scope;
		return null;
	}

	// ---

	public NamedDefine? findMeDefine()
	{
		if (this.owner is TypeDefine typeDefine)
		{
			return typeDefine;
		}
		//else// if (this.scope == null)
		//{
		//	Console.WriteLine(" <--- WTF");
		//	if (this.owner is NamedDefine nd) nd.nameToken.write();
		//}

		// Recurse upward if not found here.
		//return this.scope?.findMeDefine();
		return this.ownerScope()?.findMeDefine();
	}

	public NamedDefine? findNameDefine(Name name, bool lookUp = false)
	{
		NamedDefine? result = null;

		// Modules
		if (this.modules != null)
		{
			foreach (var module in this.modules)
			{
				if (module.nameToken.isText(name.token))
				{
					result = module;
					break;
				}
			}
		}

		// Types
		if (result == null && this.typeDefines != null)
		{
			foreach (var typeDefine in this.typeDefines)
			{
				if (typeDefine.nameToken.isText(name.token))
				{
					result = typeDefine;
					break;
				}
			}
		}

		// Functions
		if (result == null && this.funcDefines != null)
		{
			foreach (var funcDefine in this.funcDefines)
			{
				if (funcDefine.nameToken.isText(name.token))
				{
					result = funcDefine;
					break;
				}
			}
		}

		// Variables
		if (result == null && this.varDefines != null)
		{
			foreach (var varDefine in this.varDefines)
			{
				if (varDefine.nameToken.isText(name.token))
				{
					result = varDefine;
					break;
				}
			}
		}

		// Parameters
		if (result == null && this.owner is FuncDefine funcOwner && funcOwner.parameters != null)
		{
			foreach (var parameter in funcOwner.parameters)
			{
				if (parameter.nameToken.isText(name.token))
				{
					result = parameter;
					break;
				}
			}
		}

		// Recurse upward if not found here.
		if (lookUp && result == null)
		{
			//return this.scope?.findNameDefine(name, lookUp);
			return this.ownerScope()?.findNameDefine(name, lookUp);
		}
		
		return result;
	}

	public override Module? resolveModule(Token nameToken)
	{
		var module = this.modules?.FirstOrDefault(m => m.nameToken.isText(nameToken));
		if (module != null) { return module; }
		else { return this.resolveModule(nameToken); }
	}

	public override TypeDefine? resolveTypeDefine(Token nameToken)
	{
		var typeDef = this.typeDefines?.FirstOrDefault(t => t.nameToken.isText(nameToken));
		if (typeDef != null) { return typeDef; }
		else { return this.resolveTypeDefine(nameToken); }
	}

	public override FuncDefine? resolveFuncDefine(Token nameToken)
	{
		var funcDef = this.funcDefines?.FirstOrDefault(f => f.nameToken.isText(nameToken));
		if (funcDef != null) { return funcDef; }
		else { return this.resolveFuncDefine(nameToken); }
	}

	public override VarDefine? resolveVarDefine(Token nameToken)
	{
		var varDef = this.varDefines?.FirstOrDefault(v => v.nameToken.isText(nameToken));
		if (varDef != null) { return varDef; }
		else { return this.resolveVarDefine(nameToken); }
	}

	// ---

	public override void resolve(Scope? scope, Scope? subScope)
	{
		//Console.WriteLine("Resolve Scope");
		foreach (var node in this.nodes)
		{
			node.resolve(this, null); // NOTE: Pass in self as scope instead of incoming parameter.
		}
	}
}

public class LocalScope : Scope
{
	public Token openToken;
	public Token closeToken;

	public LocalScope(Scope? scope/*Token openToken, Token closeToken*/) : base()//(scope)
	{
		//this.openToken = openToken;
		//this.closeToken = closeToken;
	}
}

public class SourceScope : Scope
{
	public List<SourceFile> sourceFiles;

	public SourceScope(Scope? scope) : base()//(scope)
	{
		this.sourceFiles = new List<SourceFile>();
	}

	public void addSource(SourceFile source)
	{
		this.sourceFiles.Add(source);
	}
}

// ---

public abstract class NamedDefine : Node
{
	public Scope? scope; // !
	public Token nameToken;

	public NamedDefine(Scope? scope, Token nameToken) : base()
	{
		this.scope = scope;
		this.nameToken = nameToken;
	}

	public void writePath(char separator = '.')
	{
		void printFrom(Scope scope)
		{
			var scopeOwnerScope = scope.ownerScope();
			var scopeOwnerNamed = scope.ownerNamed();
			if (scopeOwnerScope != null)
			{
				printFrom(scopeOwnerScope);
				Console.Write(separator);
			}
			if (scopeOwnerNamed != null)
			{
				scopeOwnerNamed.nameToken.write();
			}
		}

		if (this.scope != null)
		{
			printFrom(this.scope);
			Console.Write(separator);
		}

		this.nameToken.write();
	}
}

public abstract class TypedDefine : NamedDefine
{
	public TypeName? typeName;

	public TypedDefine(Scope? scope, Token nameToken, TypeName? typeName) : base(scope, nameToken)
	{
		this.nameToken = nameToken;
		this.typeName = typeName;
	}

	public override void resolve(Scope? scope, Scope? subScope)
	{
		this.typeName?.resolve(scope, null);
	}
}

public abstract class KeyDefine : TypedDefine
{
	public Token? keyToken;
	public Token? meToken;
	public Definition? definition;

	public KeyDefine(Scope? scope, Token? keyToken, Token? meToken, Token nameToken, TypeName? typeName, Definition? definition) : base(scope, nameToken, typeName)
	{
		this.keyToken = keyToken;
		this.meToken = meToken;
		this.definition = definition;
	}

	public override void resolve(Scope? scope, Scope? subScope)
	{
		base.resolve(scope, null);
		this.definition?.resolve(scope, null);
	}
}

public class Module : KeyDefine
{
	public Module(Scope? scope, Token? keyToken, Token? meToken, Token nameToken, TypeName? typeName, Definition? definition) : base(scope, keyToken, meToken, nameToken, typeName, definition)
	{ }
}

public class TypeDefine : KeyDefine
{
	public TypeDefine(Scope? scope, Token? keyToken, Token? meToken, Token nameToken, TypeName? typeName, Definition? definition) : base(scope, keyToken, meToken, nameToken, typeName, definition)
	{ }
}

public class FuncDefine : KeyDefine
{
	public List<Parameter>? parameters;

	public FuncDefine(Scope? scope, Token? keyToken, Token? meToken, Token nameToken, TypeName? typeName, List<Parameter>? parameters, Definition? definition) : base(scope, keyToken, meToken, nameToken, typeName, definition)
	{
		this.parameters = parameters;
	}

	public override void resolve(Scope? scope, Scope? subScope)
	{
		if (this.parameters != null)
		{
			foreach (var param in this.parameters)
			{
				param.resolve(scope, null);
			}
		}

		base.resolve(scope, null);
	}
}

public class VarDefine : KeyDefine
{
	public VarDefine(Scope? scope, Token? keyToken, Token? meToken, Token nameToken, TypeName? typeName, Definition? definition) : base(scope, keyToken, meToken, nameToken, typeName, definition)
	{ }
}

// ---

public class Parameter : TypedDefine
{
	public Parameter(Scope? scope, Token nameToken, TypeName? typeName) : base(scope, nameToken, typeName)
	{ }
}
