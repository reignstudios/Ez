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

	public override void resolveStructure(Module? ownModule, Scope? ownScope) {}
	public override void resolveStatements(Module? ownModule, Scope? ownScope, Scope? subScope) {}
}

// ---

public abstract class DefDefine : NamedNode
{
	public Definition? definition;

	public DefDefine(
		Module? ownModule,
		KeyDefine? ownDefine,
		Scope? ownScope,
		Token? meToken,
		Token nameToken,
		List<Attribute>? attributes
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		meToken,
		nameToken,
		attributes
	) {}

	public override void resolveStructure(Module? ownModule, Scope? ownScope)
	{
		//base.resolveStructure(ownModule, scope);
		this.definition?.resolveStructure(ownModule, ownScope);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Scope? subScope)
	{
		//base.resolveStatements(ownModule, scope, null);
		this.definition?.resolveStatements(ownModule, ownScope, null);
	}

	public void setDefinition(Definition? definition)
	{
		this.definition = definition;

		if (definition is Scope defScope)
		{
			defScope.owner = this;
		}
	}

	public Module? findModule(string name)
	{
		if (this.definition is Scope defScope)
		{
			return defScope.findModule(name);
		}

		Console.Write("ERROR - Failed to find Module by name: ");
		Console.WriteLine(name);
		return null;
	}

	public TypeDefine? findTypeDefine(string name)
	{
		if (this.definition is Scope defScope)
		{
			return defScope.findTypeDefine(name);
		}

		Console.Write("ERROR - Failed to find TypeDefine by name: ");
		Console.WriteLine(name);
		return null;
	}

	public FuncDefine? findFuncDefine(string name)
	{
		if (this.definition is Scope defScope)
		{
			return defScope.findFuncDefine(name);
		}

		Console.Write("ERROR - Failed to find FuncDefine by name: ");
		Console.WriteLine(name);
		return null;
	}

	public FuncDefine? findFuncDefine(Call call, bool isInit = false)
	{
		if (this.definition is Scope scope && scope.funcDefines != null)
		{
			foreach (var funcDefine in scope.funcDefines)
			{
				if (isInit && funcDefine.keyToken?.kind != Token.Kind.InitKeyword) continue;
				if (funcDefine.hasMatchingParameters(call)) return funcDefine;
			}
		}

		Console.WriteLine("ERROR - Failed to find FuncDefine of Call.");
		return null;
	}
}

// ---

public abstract class KeyDefine : DefDefine
{
	public Token? keyToken;

	public KeyDefine(
		Module? ownModule,
		KeyDefine? ownDefine,
		Scope? ownScope,
		Token? keyToken,
		Token? meToken,
		Token nameToken,
		List<Attribute>? attributes
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		meToken,
		nameToken,
		attributes
	) {
		this.keyToken = keyToken;
	}
}

public class Module : KeyDefine
{
	// These are accumulated defines used by this module which are needed for C output.
	public List<TypeDefine>? usedTypeDefines;
	public List<FuncDefine>? usedFuncDefines;
	public List<VarDefine>? usedVarDefines;

	public Module(
		Module? ownModule,
		KeyDefine? ownDefine,
		Scope? ownScope,
		Token? keyToken,
		Token? meToken,
		Token nameToken,
		List<Attribute>? attributes
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		keyToken,
		meToken,
		nameToken,
		attributes
	) {}

	public override void resolveStructure(Module? ownModule, Scope? ownScope)
	{
		Console.Write(".. RESOLVE MODULE STRUCTURE: ");
		this.nameToken.write();
		Console.WriteLine(" ..");

		base.resolveStructure(this, ownScope);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Scope? subScope)
	{
		Console.Write(".. RESOLVE MODULE STATEMENTS: ");
		this.nameToken.write();
		Console.WriteLine(" ..");

		base.resolveStatements(this, ownScope, null);
	}

	// ---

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

	// ---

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

	// ---

	private static void printSortComparison(TypeDefine a, TypeDefine b, VarDefine? bInA, VarDefine? aInB)
	{
		Console.Write("SORT - ");
		a.nameToken.write();
		Console.Write(" vs ");
		b.nameToken.write();
		Console.Write(" -- ");
		Console.Write(bInA != null);
		Console.Write(" : ");
		Console.Write(aInB != null);
		Console.WriteLine();
	}

	private static bool varIsLocalOfType(VarDefine v, TypeDefine t)
	{
		if (v.meToken == null) return false;
		if (v.typeNode == null) return false;

		var typeName = TypeName.fromTypeNode(v.typeNode);

		return
			typeName != null &&
			typeName.define == t &&
			typeName.typeMarkToken == null;
	}

	public void sortUsed_Quick()
	{
		if (this.usedTypeDefines == null) return;

		// NOTE: This version has a BUG because List.Sort() is a QuickSort algo and
		// therefor will NOT always compare every item in the list to every other (instead
		// assuming that `C < A` if `B < A` and `C < B` which allows it to skip numeric items).

		this.usedTypeDefines.Sort((a, b) =>
		{
			var aScope = a.definition as Scope;
			var bScope = b.definition as Scope;

			var bInA = aScope?.varDefines?.Find(v => varIsLocalOfType(v, b));
			var aInB = bScope?.varDefines?.Find(v => varIsLocalOfType(v, a));

			printSortComparison(a, b, bInA, aInB);

			//if (aInB == null && bInA != null) return 1;
			//if (aInB != null && bInA == null) return -1;
			//return 0;

			if (bInA != null) return 1;
			if (aInB != null) return -1;
			return 0;
		});
	}

	public void sortUsed_Insertion()
	{
		if (this.usedTypeDefines == null) return;

		for (int i = 1; i < this.usedTypeDefines.Count; i++)
		{
			int j = i - 1;

			var a = this.usedTypeDefines[i];
			var aScope = a.definition as Scope;

			while (j >= 0)
			{
				var b = this.usedTypeDefines[j];
				var bScope = b.definition as Scope;

				var bInA = aScope?.varDefines?.Find(v => varIsLocalOfType(v, b));
				var aInB = bScope?.varDefines?.Find(v => varIsLocalOfType(v, a));

				printSortComparison(a, b, bInA, aInB);

				if (bInA != null) break;
				//if (aInB != null) break;

				this.usedTypeDefines[j + 1] = b;
				j--;
			}

			this.usedTypeDefines[j + 1] = a;
		}
	}

	public void sortUsed_Bubble()
	{
		if (this.usedTypeDefines == null) return;

		int n = this.usedTypeDefines.Count;

		for (int i = 0; i < n; i++)
		{
			for (int j = 0; j < n; j++)
			{
				if (i == j) continue; // Skip self-comparison.

				var a = this.usedTypeDefines[i];
				var b = this.usedTypeDefines[j];

				var aScope = a.definition as Scope;
				var bScope = b.definition as Scope;

				var bInA = aScope?.varDefines?.Find(v => varIsLocalOfType(v, b));
				var aInB = bScope?.varDefines?.Find(v => varIsLocalOfType(v, a));

				printSortComparison(a, b, bInA, aInB);

				if (bInA != null) // B in A
				{
					if (j > i) // Swap B is after A (j > i).
					{
						this.usedTypeDefines[i] = b;
						this.usedTypeDefines[j] = a;
						break;
					}
				}
				else if (aInB != null) // A in B
				{
					if (j < i) // Swap if A is after B (j < i).
					{
						this.usedTypeDefines[i] = b;
						this.usedTypeDefines[j] = a;
						break;
					}
				}
			}
		}
	}
}

public class TypeDefine : KeyDefine
{
	public TypeDefine(
		Module? ownModule,
		KeyDefine? ownDefine,
		Scope? ownScope,
		Token? keyToken,
		Token? meToken,
		Token nameToken,
		List<Attribute>? attributes
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		keyToken,
		meToken,
		nameToken,
		attributes
	) {}

	public override TypeDefine? getTypeDefine()
	{
		return this;
	}

	public static TypeDefine? fromTypeNode(Node? typeNode)
	{
		if (typeNode == null) return null;

		var typeName = typeNode.getAs<Name>();
		if (typeName == null)
		{
			Console.WriteLine("ERROR - Failed to make TypeDefine from TypeNode: Name expected.");
			return null;
		}

		if (typeName.define == null)
		{
			Console.WriteLine("ERROR - Failed to make TypeDefine from TypeNode: Define is null.");
			return null;
		}

		var typeDefine = typeName.define as TypeDefine;
		if (typeDefine == null)
		{
			Console.WriteLine("ERROR - Failed to make TypeDefine from TypeNode.");
			return null;
		}

		return typeDefine;
	}
}

public class FuncDefine : KeyDefine
{
	public List<Parameter>? parameters;
	public Node? typeNode;
	public TypeDefine? typeDefine;

	internal bool isUsedByOtherModules;

	public FuncDefine(
		Module? ownModule,
		KeyDefine? ownDefine,
		Scope? ownScope,
		Token? keyToken,
		Token? meToken,
		Token nameToken,
		List<Attribute>? attributes,
		List<Parameter>? parameters,
		Node? typeNode
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		keyToken,
		meToken,
		nameToken,
		attributes
	) {
		this.parameters = parameters;
		this.typeNode = typeNode;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope)
	{
		if (this.parameters != null)
		{
			foreach (var param in this.parameters)
			{
				param.resolveStructure(ownModule, ownScope);
			}
		}

		this.typeNode?.resolveStructure(ownModule, ownScope);
		this.typeDefine = TypeDefine.fromTypeNode(this.typeNode);

		base.resolveStructure(ownModule, ownScope);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Scope? subScope)
	{
		if (this.parameters != null)
		{
			foreach (var param in this.parameters)
			{
				param.resolveStatements(ownModule, ownScope, null);
			}
		}

		this.typeNode?.resolveStatements(ownModule, ownScope, null);

		base.resolveStatements(ownModule, ownScope, null);
	}

	public override TypeDefine? getTypeDefine()
	{
		return this.typeDefine;
	}

	public bool hasMatchingParameters(Call call)
	{
		Console.WriteLine("> MATCHING ..");
		if (this.parameters == null && call.arguments != null) return false;
		if (this.parameters != null && call.arguments == null) return false;

		if (this.parameters == null && call.arguments == null)
		{
			Console.WriteLine("> MATCHING PARMS: NONE");
			return true; // Match!
		}

		if (this.parameters != null && call.arguments != null)
		{
			if (this.parameters.Count != call.arguments.Count) return false;

			for (int i = 0; i < this.parameters.Count; ++i)
			{
				var paramType = this.parameters[i].typeDefine;
				if (paramType == null) { Console.WriteLine($"> MATCH FAIL: PARAM TYPE NULL [{i}]"); return false; }

				//var arg = call.arguments[i];
				//var litArg = arg.getAs<Literal>();
				//if (litArg != null)
				//{
				//	var litType = litArg.getTypeDefine();
				//	if (litType == null) { Console.WriteLine($"> MATCH FAIL: LIT TYPE NULL [{i}]"); return false; }
				//	if (!match(litType, paramType)) return false;
				//	continue;
				//}

				//var nameArg = arg.getAs<Name>();
				//if (nameArg != null)
				//{
				//	var nameType = nameArg.getTypeDefine();
				//	if (nameType == null) { Console.WriteLine($"> MATCH FAIL: NAME TYPE NULL [{i}]"); return false; }
				//	if (!match(nameType, paramType)) return false;
				//	continue;
				//}

				//return false;
				
				var argType = call.arguments[i].getTypeDefine();
				if (argType == null) { Console.WriteLine($"> MATCH FAIL: ARG TYPE NULL [{i}]"); return false; }
				if (!match(argType, paramType)) return false;
			}
		}

		static bool match(TypeDefine argType, TypeDefine paramType)
		{
			Console.Write("> MATCHING TEST: ");
			argType.nameToken.write();
			Console.Write(" : ");
			paramType.nameToken.write();
			Console.Write(" ");
			Console.WriteLine(argType == paramType);

			if (argType != paramType) return false;

			return true;
		}

		Console.WriteLine(">> MATCHING PARMS: SAME ARGS <<");
		return true; // Match!
	}
}

// ---

public class VarDefine : TypedNode
{
	public Token? keyToken;

	public VarDefine(
		Module? ownModule,
		KeyDefine? ownDefine,
		Scope? ownScope,
		Token? keyToken,
		Token? meToken,
		Token nameToken,
		Node? typeNode,
		List<Attribute>? attributes,
		Assignment? assignment
	) : base(
		ownModule,
		ownDefine,
		ownScope,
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
		Scope? ownScope,
		Token? meToken,
		Token nameToken,
		Node? typeNode,
		List<Attribute>? attributes,
		Assignment? assignment
	) : base(
		ownModule,
		ownDefine,
		ownScope,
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
			case Token.Kind.EntityKeyword:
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
