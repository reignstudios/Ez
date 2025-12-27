namespace Ez;

using System;
using System.Collections.Generic;
using System.Linq;
using static Ez.Builder;

// ---

public abstract class Definition
{
	public abstract void resolveStructure(Module? ownModule, Scope? ownScope);
	public abstract void resolveStatements(Module? ownModule, Scope? ownScope);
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

	public override void resolveStructure(Module? ownModule, Scope? ownScope)
	{
		node.resolveStructure(ownModule, ownScope, null);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope)
	{
		node.resolveStatements(ownModule, ownScope, null, null);
	}
}

public class Scope : Definition
{
	public ScopedNode? owner; // !

	public List<Node> nodes;
	public List<Module>? modules; // [!]
	public List<TypeDefine>? typeDefines; // [!]
	public List<FuncDefine>? funcDefines; // [!]
	public List<VarDefine>? varDefines; // [!]
	public List<UseDefine>? useDefines; // [!]

	public Scope()
	{
		this.nodes = new List<Node>();
	}

	// ---

	public void addNode(Node node)
	{
		this.nodes.Add(node);

		if (node is Module module) this.addModule(module);
		else if (node is TypeDefine typeDefine) this.addTypeDefine(typeDefine);
		else if (node is FuncDefine funcDefine) this.addFuncDefine(funcDefine);
		else if (node is VarDefine varDefine) this.addVarDefine(varDefine);
		else if (node is UseDefine useDefine) this.addUseDefine(useDefine);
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

	private void addUseDefine(UseDefine useDef)
	{
		if (this.useDefines == null) this.useDefines = new List<UseDefine>();
		this.useDefines.Add(useDef);
	}

	// ---

	//public NamedNode? ownerNamed()
	//{
	//	if (this.owner is NamedNode namedDefine) return namedDefine;
	//	return null;
	//}

	// ---

	public NamedDefine? findMeDefine()
	{
		if (this.owner is TypeDefine typeDefine)
		{
			return typeDefine;
		}
		//else// if (this.ownScope == null)
		//{
		//	Console.WriteLine(" <--- WTF");
		//	if (this.owner is NamedDefine nd) nd.nameToken.write();
		//}

		// Recurse upward if not found here.
		//return this.ownScope?.findMeDefine();
		return this.owner?.ownScope?.findMeDefine();
	}

	public Module findModule(string moduleName)
	{
		if (this.modules == null)
		{
			throw new Compiler.Error($"ERROR - Failed to find Module: None - {moduleName}");
		}

		foreach (var module in this.modules)
		{
			if (module.nameToken.isText(moduleName))
			{
				return module;
			}
		}

		throw new Compiler.Error($"Failed to find Module: {moduleName}");
	}

	public TypeDefine findTypeDefine(string typeName)
	{
		if (this.typeDefines == null)
		{
			throw new Compiler.Error($"Failed to find TypeDefine: None - {typeName}");
		}

		foreach (var typeDefine in this.typeDefines)
		{
			if (typeDefine.nameToken.isText(typeName))
			{
				return typeDefine;
			}
		}

		throw new Compiler.Error($"Failed to find TypeDefine: {typeName}");
	}

	//public FuncDefine findFuncDefine(string funcName, List<Parameter> parameters)
	//{
	//	if (this.funcDefines == null)
	//	{
	//		throw new Compiler.Error($"Failed to find FuncDefine: None - {funcName}");
	//	}
	//	
	//	foreach (var funcDefine in this.funcDefines)
	//	{
	//		if (funcDefine.nameToken.isText(funcName))
	//		{
	//			return funcDefine;
	//		}
	//	}
	//	
	//	throw new Compiler.Error($"Failed to find FuncDefine: {funcName}");
	//}

	public VarDefine findVarDefine(string varName)
	{
		if (this.varDefines == null)
		{
			throw new Compiler.Error($"Failed to find VarDefine: None - {varName}");
		}

		foreach (var varDefine in this.varDefines)
		{
			if (varDefine.nameToken.isText(varName))
			{
				return varDefine;
			}
		}

		throw new Compiler.Error($"Failed to find VarDefine: {varName}");
	}

	public FuncDefine? findOperDefine(Token operToken, TypeDefine typeDef)
	{
		// Functions
		if (this.funcDefines != null)
		{
			foreach (var funcDefine in this.funcDefines)
			{
				// Skip function if name does not match.
				if (!funcDefine.nameToken.isText(operToken)) continue;

				// Ensure function and call have matching parameters.
				if (funcDefine.hasMatchingMeParameter(typeDef))
				{
					return funcDefine;
				}
			}
		}

		return null;
	}

	public FuncDefine? findUniaryOperatorFunDefine(Token operToken, TypeDefine typeDef)
	{
		// Functions
		if (this.funcDefines != null)
		{
			foreach (var funcDefine in this.funcDefines)
			{
				// Skip function if name does not match.
				if (!funcDefine.nameToken.isText(operToken)) continue;

				// Ensure function and call have matching parameters.
				if (funcDefine.hasMatchingMeParameter(typeDef))
				{
					return funcDefine;
				}
			}
		}

		return null;
	}

	public FuncDefine? findOperatorFuncDefine(Token operToken, TypeDefine typeDefA, TypeDefine typeDefB)
	{
		// Functions
		if (this.funcDefines != null)
		{
			foreach (var funcDefine in this.funcDefines)
			{
				// Skip function if name does not match.
				if (!funcDefine.nameToken.isText(operToken)) continue;

				// Ensure function and call have matching parameters.
				if (funcDefine.hasMatchingMeParameters(typeDefA, typeDefB))
				{
					return funcDefine;
				}
			}
		}

		return null;
	}

	public NamedDefine? findNameDefine(Token nameToken, bool isGlobal, Call? caller)
	{
		NamedDefine? result = null;
		//var isGlobal = (context == null || context is TypeName);

		// Modules
		if (this.modules != null)
		{
			foreach (var module in this.modules)
			{
				if (module.nameToken.isText(nameToken))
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
				if (typeDefine.nameToken.isText(nameToken))
				{
					result = typeDefine;
					break;
				}
			}
		}

		// Functions
		if (result == null && this.funcDefines != null && caller != null)
		{
			foreach (var funcDefine in this.funcDefines)
			{
				// Skip function if name does not match.
				if (!funcDefine.nameToken.isText(nameToken)) continue;

				// Don't match static and member functions.
				if (funcDefine.isGlobal() != isGlobal) continue;

				// Ensure function and call have matching parameters.
				if (funcDefine.hasMatchingParameters(caller))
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
				if (varDefine.nameToken.isText(nameToken))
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
				if (parameter.nameToken.isText(nameToken))
				{
					result = parameter;
					break;
				}
			}
		}

		// Used Defines
		if (result == null && this.useDefines != null)
		{
			foreach (var useDefine in this.useDefines)
			{
				if (useDefine.define != null && useDefine.define.definition is Scope useScope)
				{
					result = useScope.findNameDefine(nameToken, isGlobal, caller);
					if (result != null) break;
				}
			}
		}

		// Recurse upward if not found here.
		if (result == null && isGlobal)
		{
			if (this.owner == null) return result;
			if (this.owner is Package) return result;
			if (this.owner.ownScope == null) return result;
			//return this.scope.findNameDefine(name, lookUp);
			return this.owner.ownScope.findNameDefine(nameToken, isGlobal, caller);
		}

		return result;
	}

	// ---

	public Module? resolveModule(Token nameToken)
	{
		var module = this.modules?.FirstOrDefault(m => m.nameToken.isText(nameToken));
		if (module != null) { return module; }
		else { return this.resolveModule(nameToken); }
	}

	public TypeDefine? resolveTypeDefine(Token nameToken)
	{
		var typeDef = this.typeDefines?.FirstOrDefault(t => t.nameToken.isText(nameToken));
		if (typeDef != null) { return typeDef; }
		else { return this.resolveTypeDefine(nameToken); }
	}

	public FuncDefine? resolveFuncDefine(Token nameToken)
	{
		var funcDef = this.funcDefines?.FirstOrDefault(f => f.nameToken.isText(nameToken));
		if (funcDef != null) { return funcDef; }
		else { return this.resolveFuncDefine(nameToken); }
	}

	public VarDefine? resolveVarDefine(Token nameToken)
	{
		var varDef = this.varDefines?.FirstOrDefault(v => v.nameToken.isText(nameToken));
		if (varDef != null) { return varDef; }
		else { return this.resolveVarDefine(nameToken); }
	}

	// ---

	public override void resolveStructure(Module? ownModule, Scope? ownScope)
	{
		// Resolve use defines first so all other nodes can search through them.
		if (this.useDefines != null)
		{
			foreach (var useDefine in this.useDefines)
			{
				useDefine.resolveDefinition();
			}
		}

		// NOTE: Pass in self as scope instead of incoming parameter.
		foreach (var node in this.nodes)
		{
			node.resolveStructure(ownModule, this, null);
		}
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope)
	{
		// NOTE: Pass in self as scope instead of incoming parameter.
		foreach (var node in this.nodes)
		{
			node.resolveStatements(ownModule, this, null, null);
		}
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
}
