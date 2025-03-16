namespace Ez;

using System;
using System.Collections.Generic;

// ---

public class UseDefine : Node
{
	public Token keyToken;
	public Node? definition;
	public KeyDefine? define;

	public UseDefine(Token keyToken, Node? definition) : base()
	{
		this.keyToken = keyToken;
		this.definition = definition;
	}

	public void resolveDefinition()
	{
		if (this.definition == null)
		{
			Console.WriteLine("ERROR - Failed to resolve use statement: Null definition.");
			return;
		}

		this.define = this.resolveDefinitionNode(this.definition, null);
	}

	private KeyDefine? resolveDefinitionNode(Node node, KeyDefine? ownDefine)
	{
		KeyDefine? define;

		if (node is Name nameDefinition)
		{
			if (ownDefine != null) define = this.resolveName(nameDefinition, ownDefine);
			else define = this.resolveTopName(nameDefinition);
		}
		else if (node is Operator operDefinition)
		{
			define = this.resolveOperator(operDefinition, ownDefine);
		}
		else
		{
			Console.WriteLine("ERROR - Failed to resolve use statement: Invalid definition type.");
			define = null;
		}

		return define;
	}

	private KeyDefine? resolveTopName(Name name)
	{
		foreach (var package in Compiler.packages)
		{
			if (package.definition is Scope packageScope && packageScope.modules != null)
			{
				foreach (var module in packageScope.modules)
				{
					if (module.nameToken.isText(name.token))
					{
						return module;
					}
				}
			}
		}

		Console.Write("ERROR - Failed to resolve use statement top '");
		name.token.write();
		Console.WriteLine("': Was not found.");

		return null;
	}

	private KeyDefine? resolveName(Name name, KeyDefine ownDefine)
	{
		if (ownDefine.definition is Scope ownScope && ownScope.modules != null)
		{
			foreach (var module in ownScope.modules)
			{
				if (module.nameToken.isText(name.token))
				{
					return module;
				}
			}
		}

		Console.Write("ERROR - Failed to resolve use statement '");
		name.token.write();
		Console.WriteLine("': Was not found.");

		return null;
	}

	private KeyDefine? resolveOperator(Operator oper, KeyDefine? ownDefine)
	{
		if (oper.token.kind != Token.Kind.DotOperator)
		{
			Console.WriteLine("ERROR - Failed to resolve statement operator: Invalid operator.");
			return null;
		}

		var defineA = this.resolveDefinitionNode(oper.nodeA, ownDefine);
		if (defineA == null)
		{
			Console.Write("ERROR - Failed to resolve use statement operator: Node A not found.");
			return null;
		}

		var defineB = this.resolveDefinitionNode(oper.nodeB, defineA);
		if (defineB == null)
		{
			Console.Write("ERROR - Failed to resolve use statement operator: Node B not found.");
			return null;
		}

		return defineB;
	}

	public override void resolveStructure(Module? ownModule, Scope? scope, bool findName = false) {}
	public override void resolveStatements(Module? ownModule, Scope? scope, Scope? subScope) {}
}

// ---

public abstract class KeyDefine : NamedNode
{
	public Token? keyToken;
	public Definition? definition;

	public KeyDefine(
		Module? ownModule,
		KeyDefine? ownDefine,
		Scope? scope,
		Token? keyToken,
		Token? meToken,
		Token nameToken,
		List<Attribute>? attributes
	) : base(
		ownModule,
		ownDefine,
		scope,
		meToken,
		nameToken,
		attributes
	) {
		this.keyToken = keyToken;
	}

	public void setDefinition(Definition? definition)
	{
		this.definition = definition;
		if (definition is Scope defScope) defScope.owner = this;
	}

	public override void resolveStructure(Module? ownModule, Scope? scope, bool findName = false)
	{
		//base.resolveStructure(ownModule, scope);
		this.definition?.resolveStructure(ownModule, scope);
	}

	public override void resolveStatements(Module? ownModule, Scope? scope, Scope? subScope)
	{
		//base.resolveStatements(ownModule, scope, null);
		this.definition?.resolveStatements(ownModule, scope, null);
	}
}

public class Module : KeyDefine
{
	public Module(
		Module? ownModule,
		KeyDefine? ownDefine,
		Scope? scope,
		Token? keyToken,
		Token? meToken,
		Token nameToken,
		List<Attribute>? attributes
	) : base(
		ownModule,
		ownDefine,
		scope,
		keyToken,
		meToken,
		nameToken,
		attributes
	) {}

	public override void resolveStructure(Module? ownModule, Scope? scope, bool findName = false)
	{
		Console.Write(".. RESOLVE MODULE STRUCTURE: ");
		this.nameToken.write();
		Console.WriteLine(" ..");

		base.resolveStructure(this, scope);
	}

	public override void resolveStatements(Module? ownModule, Scope? scope, Scope? subScope)
	{
		Console.Write(".. RESOLVE MODULE STATEMENTS: ");
		this.nameToken.write();
		Console.WriteLine(" ..");

		base.resolveStatements(this, scope, null);
	}

	// ---

	// These are accumulated defines used by this module which are needed for C output.
	public List<TypeDefine>? usedTypeDefines;
	public List<FuncDefine>? usedFuncDefines;
	public List<VarDefine>? usedVarDefines;

	public void addUsedTypeDefine(TypeDefine typeDefine)
	{
		if (this.usedTypeDefines == null) this.usedTypeDefines = new List<TypeDefine>();
		if (!this.usedTypeDefines.Contains(typeDefine)) this.usedTypeDefines.Add(typeDefine);
	}

	public void addUsedFuncDefine(FuncDefine funcDefine)
	{
		if (this.usedFuncDefines == null) this.usedFuncDefines = new List<FuncDefine>();
		if (!this.usedFuncDefines.Contains(funcDefine)) this.usedFuncDefines.Add(funcDefine);
	}

	public void addUsedVarDefine(VarDefine varDefine)
	{
		if (this.usedVarDefines == null) this.usedVarDefines = new List<VarDefine>();
		if (!this.usedVarDefines.Contains(varDefine)) this.usedVarDefines.Add(varDefine);
	}

	public void sortUsed()
	{
		static bool sortVars(VarDefine v, TypeDefine t)
		{
			if (v.meToken == null) return false;
			if (v.typeNode == null) return false;

			var typeName = TypeName.fromTypeNode(v.typeNode);

			return
				typeName != null &&
				typeName.define == t &&
				typeName.typeMarkToken == null;
		}

		if (this.usedTypeDefines != null)
		{
			this.usedTypeDefines.Sort((a, b) =>
			{
				var aScope = a.definition as Scope;
				var bScope = b.definition as Scope;

				var isAInB = bScope?.varDefines?.Find(v => sortVars(v, a));
				var isBInA = aScope?.varDefines?.Find(v => sortVars(v, b));

				if (isAInB != null && isBInA == null) return -1;
				if (isAInB == null && isBInA != null) return 1;
				return 0;
			});
		}
	}

	public string textPath(char separator = '.')
	{
		var result = "";

		void writeFrom(ref string result, KeyDefine d)
		{
			if (d.ownDefine != null && d.ownDefine is not Package)
			{
				writeFrom(ref result, d.ownDefine);
				result += separator;
			}

			result += d.nameToken.toText();
		}

		if (this.ownDefine != null && this.ownDefine is not Package)
		{
			writeFrom(ref result, this.ownDefine);
			result += separator;
		}

		result += this.nameToken.toText();
		return result;
	}
}

public class TypeDefine : KeyDefine
{
	public TypeDefine(
		Module? ownModule,
		KeyDefine? ownDefine,
		Scope? scope,
		Token? keyToken,
		Token? meToken,
		Token nameToken,
		List<Attribute>? attributes
	) : base(
		ownModule,
		ownDefine,
		scope,
		keyToken,
		meToken,
		nameToken,
		attributes
	) {}
}

public class FuncDefine : KeyDefine
{
	public List<Parameter>? parameters;
	public Node? typeNode;

	public FuncDefine(
		Module? ownModule,
		KeyDefine? ownDefine,
		Scope? scope,
		Token? keyToken,
		Token? meToken,
		Token nameToken,
		List<Attribute>? attributes,
		List<Parameter>? parameters,
		Node? typeNode
	) : base(
		ownModule,
		ownDefine,
		scope,
		keyToken,
		meToken,
		nameToken,
		attributes
	) {
		this.parameters = parameters;
		this.typeNode = typeNode;
	}

	public override void resolveStructure(Module? ownModule, Scope? scope, bool findName = true)
	{
		if (this.parameters != null)
		{
			foreach (var param in this.parameters)
			{
				param.resolveStructure(ownModule, scope);
			}
		}

		this.typeNode?.resolveStructure(ownModule, scope, true);

		base.resolveStructure(ownModule, scope);
	}

	public override void resolveStatements(Module? ownModule, Scope? scope, Scope? subScope)
	{
		if (this.parameters != null)
		{
			foreach (var param in this.parameters)
			{
				param.resolveStatements(ownModule, scope, null);
			}
		}

		this.typeNode?.resolveStatements(ownModule, scope, null);

		base.resolveStatements(ownModule, scope, null);
	}
}

// ---

public class VarDefine : TypedNode
{
	public Token? keyToken;

	public VarDefine(
		Module? ownModule,
		KeyDefine? ownDefine,
		Scope? scope,
		Token? keyToken,
		Token? meToken,
		Token nameToken,
		Node? typeNode,
		List<Attribute>? attributes,
		Assignment? assignment
	) : base(
		ownModule,
		ownDefine,
		scope,
		meToken,
		nameToken,
		typeNode,
		attributes,
		assignment
	) {
		this.keyToken = keyToken;
	}
}

public class Parameter : TypedNode
{
	public Parameter(
		Module? ownModule,
		KeyDefine? ownDefine,
		Scope? scope,
		Token? meToken,
		Token nameToken,
		Node? typeNode,
		List<Attribute>? attributes,
		Assignment? assignment
	) : base(
		ownModule,
		ownDefine,
		scope,
		meToken,
		nameToken,
		typeNode,
		attributes,
		assignment
	) {}

	public bool isPointerParameter()
	{
		if (this.typeNode == null)
		{
			Console.WriteLine("ERROR - Failed to check pointer parameter: TypeNode is null.");
			return false;
		}

		if (this.typeDefine == null)
		{
			Console.WriteLine("ERROR - Failed to check pointer parameter: TypedNode's define is null.");
			return false;
		}

		// Handle based on type definition.
		switch (this.typeDefine.keyToken?.kind)
		{
			case Token.Kind.AspectKeyword:
			case Token.Kind.ObjectKeyword:
				return true;
		}

		// Check if type name has pointer marks.
		var paramTypeName = TypeName.fromTypeNode(this.typeNode);
		if (paramTypeName == null)
		{
			Console.WriteLine("ERROR - Failed to check pointer parameter: TypeName is null.");
			return false;
		}

		if (paramTypeName.typeMarkToken != null)
		{
			return true;
		}

		return false;
	}
}
