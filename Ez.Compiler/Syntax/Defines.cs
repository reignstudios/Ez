namespace Ez;

using System;
using System.Collections.Generic;

// ---

public class UseDefine : Node//ScopedNode
{
	public Token keyToken;
	public Node? definition;
	public KeyDefine? define;

	public UseDefine(
		//Scope? scope,
		Token keyToken,
		Node? definition
	) : base()//(scope)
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

		//if (this.definition is Name nameDefinition)
		//{
		//	this.define = this.resolveTopName(nameDefinition);
		//	if (this.define == null)
		//	{
		//		Console.Write("ERROR - Failed to resolve use statement '");
		//		nameDefinition.token.write();
		//		Console.WriteLine("': Was not found.");
		//	}
		//}
		//else if (this.definition is Operator operDefinition)
		//{
		//	this.define = this.resolveUseOperator(operDefinition);
		//	if (this.define == null)
		//	{
		//		Console.Write("ERROR - Failed to resolve use statement operator: Was not found.");
		//	}
		//}
		////else if (this.definition is Sequence seqDefinition)
		////{
		////	if (seqDefinition.items.Count == 0)
		////	{
		////		Console.WriteLine("ERROR - Failed to resolve use statement: Empy sequence.");
		////		return;
		////	}

		////	var firstName = seqDefinition.items[0].node as Name;
		////	if (firstName == null)
		////	{
		////		Console.WriteLine("ERROR - Failed to resolve use statement: First sequence item MUST be a Name.");
		////		return;
		////	}

		////	var firstDefine = this.resolveTopName(firstName);
		////	if (firstDefine == null)
		////	{
		////		Console.Write("ERROR - Failed to resolve use statement: First sequence item '");
		////		firstName.token.write();
		////		Console.WriteLine("' was not found.");
		////		return;
		////	}
			
		////	this.define = this.resolveSequenceName(firstDefine, seqDefinition);
		////	if (this.define == null)
		////	{
		////		Console.Write("ERROR - Failed to resolve use statement sequence.");
		////	}
		////}
		//else
		//{
		//	Console.WriteLine("ERROR - Failed to resolve use statement: Invalid definition type.");
		//}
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

	//private KeyDefine? resolveSequenceName(KeyDefine firstDefine, Sequence sequence)
	//{
	//	KeyDefine? foundDefine = firstDefine;

	//	for (int i = 1; i < sequence.items.Count; ++i)
	//	{
	//		var seqName = sequence.items[i].node as Name;
	//		if (seqName == null)
	//		{
	//			Console.WriteLine("ERROR - Failed to resolve sequence name: Invalid node item.");
	//			return null;
	//		}

	//		if (foundDefine.definition is Scope foundScope)
	//		{
	//			if (foundScope.modules == null)
	//			{
	//				Console.WriteLine("ERROR - Failed to resolve sequence name: Module has no child modules.");
	//				return null;
	//			}

	//			foreach (var m in foundScope.modules)
	//			{
	//				if (m.nameToken.isText(seqName.token))
	//				{
	//					foundDefine = m;
	//					break;
	//				}
	//			}
	//		}
	//	}

	//	return foundDefine;
	//}

	public override void resolveStructure(Module? ownModule, Scope? scope, bool findName = false) {}
	public override void resolveStatements(Module? ownModule, Scope? scope, Scope? subScope) {}
}

// ---

public abstract class KeyDefine : TypedNode
{
	public Module? ownModule;
	public KeyDefine? ownDefine;

	public Token? keyToken;
	public Token? meToken;
	public Definition? definition;

	public KeyDefine(
		Module? ownModule,
		KeyDefine? ownDefine,
		Scope? scope,
		Token? keyToken,
		Token? meToken,
		Token nameToken,
		Node? typeNode,
		List<Attribute>? attributes
		//Definition? definition
	) : base(
		scope,
		nameToken,
		typeNode,
		attributes
	) {
		this.ownModule = ownModule;
		this.ownDefine = ownDefine;

		this.keyToken = keyToken;
		this.meToken = meToken;
		//this.definition = definition;
	}

	public void setDefinition(Definition? definition)
	{
		this.definition = definition;
		if (definition is Scope defScope) defScope.owner = this;
	}

	//public void addAttribute(Attribute attribute)
	//{
	//	if (this.attributes == null) this.attributes = new List<Attribute>();
	//	this.attributes.Add(attribute);
	//}

	public override void resolveStructure(Module? ownModule, Scope? scope, bool findName = false)
	{
		base.resolveStructure(ownModule, scope);
		this.definition?.resolveStructure(ownModule, scope);
	}

	public override void resolveStatements(Module? ownModule, Scope? scope, Scope? subScope)
	{
		base.resolveStatements(ownModule, scope, null);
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
		Node? typeNode,
		List<Attribute>? attributes
		//Definition? definition
	) : base(
		ownModule,
		ownDefine,
		scope,
		keyToken,
		meToken,
		nameToken,
		typeNode,
		attributes
		//definition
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

	//public void printUsed()
	//{
	//	if (this.usedTypeDefines != null)
	//	{
	//		Console.Write("USED ");
	//		this.nameToken.write();
	//		Console.WriteLine();

	//		foreach (var typeDefine in this.usedTypeDefines)
	//		{
	//			Console.Write(" > ");
	//			typeDefine.nameToken.write();
	//			Console.WriteLine();
	//		}
	//		Console.WriteLine();
	//	}
	//}

	public void sortUsed()
	{
		static bool sortVars(VarDefine v, TypeDefine t)
		{
			if (v.meToken == null) return false;
			if (t.typeNode == null) return false;

			var typeName = TypeName.fromTypeNode(t.typeNode);

			return
				typeName != null &&
				typeName.define == t &&
				typeName.typeMarkToken == null;

			//Console.WriteLine($"   a-b.. {v.nameToken.toText()} = {result}");
			//return result;
		}

		if (this.usedTypeDefines != null)
		{
			//Console.Write("SORT ");
			//this.nameToken.write();
			//Console.WriteLine();

			this.usedTypeDefines.Sort((a, b) =>
			{
				//Console.Write(" > ");
				//a.nameToken.write();
				//Console.Write(" in ");
				//b.nameToken.write();
				//Console.WriteLine("?");

				var aScope = a.definition as Scope;
				var bScope = b.definition as Scope;

				var isAInB = bScope?.varDefines?.Find(v => sortVars(v, a));
				var isBInA = aScope?.varDefines?.Find(v => sortVars(v, b));

				//Console.Write("   == ");
				//a.nameToken.write();
				//Console.Write(" - ");
				//b.nameToken.write();
				//Console.WriteLine($" :: {isAInB != null} - {isBInA != null}");

				if (isAInB != null && isBInA == null) return -1;
				if (isAInB == null && isBInA != null) return 1;
				return 0;
			});

			//Console.WriteLine();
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
		Node? typeNode,
		List<Attribute>? attributes
		//Definition? definition
	) : base(
		ownModule,
		ownDefine,
		scope,
		keyToken,
		meToken,
		nameToken,
		typeNode,
		//definition,
		attributes
	) {}
}

public class FuncDefine : KeyDefine
{
	public List<Parameter>? parameters;

	public FuncDefine(
		Module? ownModule,
		KeyDefine? ownDefine,
		Scope? scope,
		Token? keyToken,
		Token? meToken,
		Token nameToken,
		Node? typeNode,
		List<Attribute>? attributes,
		List<Parameter>? parameters
		//Definition? definition
	) : base(
		ownModule,
		ownDefine,
		scope,
		keyToken,
		meToken,
		nameToken,
		typeNode,
		attributes
		//definition
	) {
		this.parameters = parameters;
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

		base.resolveStatements(ownModule, scope, null);
	}
}

public class VarDefine : KeyDefine
{
	public VarDefine(
		Module? ownModule,
		KeyDefine? ownDefine,
		Scope? scope,
		Token? keyToken,
		Token? meToken,
		Token nameToken,
		Node? typeNode,
		List<Attribute>? attributes
		//Definition? definition
	) : base(
		ownModule,
		ownDefine,
		scope,
		keyToken,
		meToken,
		nameToken,
		typeNode,
		attributes
		//definition
	) {}

	public bool isGlobal()
	{
		return
			(this.meToken == null) &&
			(this.ownDefine is not FuncDefine);
	}
}

// ---

public class Parameter : TypedNode
{
	public Parameter(
		Scope? scope,
		Token nameToken,
		Node? typeNode,
		List<Attribute>? attributes
	) : base(
		scope,
		nameToken,
		typeNode,
		attributes
	) {}
}
