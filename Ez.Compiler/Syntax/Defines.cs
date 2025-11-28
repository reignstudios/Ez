namespace Ez;

using System;
using System.Collections.Generic;

// ---

//public class GenericParams
//{
//	// TODO: GenericsType
//	public List<TypeName> typeNames;

//	public GenericParams(List<TypeName> typeNames)
//	{
//		this.typeNames = typeNames;
//	}
//}

public struct Generics
{
	public List<Token>? tokens;
	//public List<GenericParams>? parameters;

	//public GenericParams? findGenericParams(List<TypeName> parameters)
	//{
	//	if (tokens == null) return null;
	//	if (tokens.Count != parameters.Count) return null;

	//	// Look through existing parameters and see if we already have a match.
	//	for (int i = 0; i < tokens.Count; ++i)
	//	{
	//		if ()
	//	}

	//	// If we couldn't find it, then add a new one and return that.
	//	var genericParams = new GenericParams(parameters);

	//	if (this.parameters == null)
	//	{
	//		this.parameters = new List<GenericParams>() { genericParams };
	//	}
	//	else
	//	{
	//		this.parameters.Add(genericParams);
	//	}
			
	//	return genericParams;
	//}
}

// ---

public abstract class NamedDefine : AttributedNode
{
	public Token? meToken;
	public Token nameToken;
	public Generics generics;

	public NamedDefine(
		Module? ownModule,
		KeyDefine? ownDefine,
		Scope? ownScope,
		Token? meToken,
		Token nameToken,
		List<Token>? genericTokens,
		List<Attribute>? attributes
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		attributes)
	{
		this.meToken = meToken;
		this.nameToken = nameToken;
		this.generics.tokens = genericTokens;
	}

	public bool isMember() => (this.meToken != null);
	public bool isGlobal() => (this.meToken == null) && (this.ownDefine is not FuncDefine);
}

public abstract class TypedDefine : NamedDefine
{
	public Node? typeNode;
	public TypeDefine? typeDefine;

	public TypedDefine(
		Module? ownModule,
		KeyDefine? ownDefine,
		Scope? ownScope,
		Token? meToken,
		Token nameToken,
		Node? typeNode,
		List<Token>? genericTokens,
		List<Attribute>? attributes
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		meToken,
		nameToken,
		genericTokens,
		attributes)
	{
		this.typeNode = typeNode;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope)
	{
		this.typeNode?.resolveStructure(ownModule, ownScope);
		this.typeDefine = TypeDefine.fromTypeNode(this.typeNode);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Name? context, Call? caller)
	{
		this.typeNode?.resolveStatements(ownModule, ownScope, null, caller);
		//this.typeDefine = TypeDefine.fromTypeNode(this.typeNode);
	}

	public override TypeDefine? getTypeDefine()
	{
		return this.typeDefine;
	}

	public bool isPointerLocalVariable()
	{
		if (this.typeNode == null)
		{
			Compiler.startError();
			Compiler.writeError("Failed to check pointer argument: TypeNode is null - ");
			Compiler.writeErrorLine(this.nameToken);
			return false;
		}

		if (this.typeDefine == null)
		{
			Compiler.startError();
			Compiler.writeError("Failed to check pointer parameter: TypedNode's define is null - ");
			Compiler.writeErrorLine(this.nameToken);
			return false;
		}

		// Handle based on type definition.
		switch (this.typeDefine.keyToken.kind)
		{
			case Token.Kind.AspectKeyword:
			case Token.Kind.ObjectKeyword:
			case Token.Kind.EntityKeyword:
				return true;
		}

		// Check if type name has pointer marks.
		var argTypeName = TypeName.fromTypeNode(this.typeNode);
		if (argTypeName == null)
		{
			Compiler.startError();
			Compiler.writeError("Failed to check pointer argument: TypeName is null - ");
			Compiler.writeErrorLine(this.nameToken);
			return false;
		}

		if (argTypeName.typeMarkToken != null)
		{
			return true;
		}

		return false;
	}
}

public abstract class AssignedDefine : TypedDefine
{
	public Assignment? assignment;

	public AssignedDefine(
		Module? ownModule,
		KeyDefine? ownDefine,
		Scope? ownScope,
		Token? meToken,
		Token nameToken,
		Node? typeNode,
		List<Token>? genericTokens,
		List<Attribute>? attributes,
		Assignment? assignment
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		meToken,
		nameToken,
		typeNode,
		genericTokens,
		attributes)
	{
		this.assignment = assignment;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope)
	{
		base.resolveStructure(ownModule, ownScope);
		this.assignment?.resolveStructure(ownModule, ownScope);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Name? context, Call? caller)
	{
		base.resolveStatements(ownModule, ownScope, null, caller);
		this.assignment?.resolveStatements(ownModule, ownScope);
	}
}

public abstract class DefinedDefine : NamedDefine
{
	public Definition? definition;

	public DefinedDefine(
		Module? ownModule,
		KeyDefine? ownDefine,
		Scope? ownScope,
		Token? meToken,
		Token nameToken,
		List<Token>? genericTokens,
		List<Attribute>? attributes
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		meToken,
		nameToken,
		genericTokens,
		attributes
	) {}

	public override void resolveStructure(Module? ownModule, Scope? ownScope)
	{
		if (Compiler.hasError) return;

		//base.resolveStructure(ownModule, scope);
		this.definition?.resolveStructure(ownModule, ownScope);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Name? context, Call? caller)
	{
		if (Compiler.hasError) return;

		//base.resolveStatements(ownModule, scope, null);
		this.definition?.resolveStatements(ownModule, ownScope);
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

		Compiler.startError();
		Compiler.writeError("Failed to find Module by name: ");
		Compiler.writeErrorLine(name);
		return null;
	}

	public TypeDefine? findTypeDefine(string name)
	{
		if (this.definition is Scope defScope)
		{
			return defScope.findTypeDefine(name);
		}

		Compiler.startError();
		Compiler.writeError("Failed to find TypeDefine by name: ");
		Compiler.writeErrorLine(name);
		return null;
	}

	//public FuncDefine? findFuncDefine(string name, List<Parameter> parameters)
	//{
	//	if (this.definition is Scope defScope)
	//	{
	//		return defScope.findFuncDefine(name, parameters);
	//	}
	//	
	//	Compiler.startError();
	//	Compiler.writeError("Failed to find FuncDefine by name: ");
	//	Compiler.writeErrorLine(name);
	//	return null;
	//}

	public FuncDefine? findFuncDefine(Call call, bool isInit = false)
	{
		if (this.definition is Scope defScope && defScope.funcDefines != null)
		{
			foreach (var funcDefine in defScope.funcDefines)
			{
				if (isInit && funcDefine.keyToken.kind != Token.Kind.InitKeyword) continue;
				if (funcDefine.hasMatchingParameters(call)) return funcDefine;
			}
		}

		Compiler.startError();
		Compiler.writeErrorLine("Failed to find FuncDefine of Call.");
		return null;
	}
}

// ---

public abstract class KeyDefine : DefinedDefine
{
	public Token keyToken;

	public KeyDefine(
		Module? ownModule,
		KeyDefine? ownDefine,
		Scope? ownScope,
		Token keyToken,
		Token? meToken,
		Token nameToken,
		List<Token>? genericTokens,
		List<Attribute>? attributes
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		meToken,
		nameToken,
		genericTokens,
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
		Token keyToken,
		Token? meToken,
		Token nameToken,
		List<Token>? genericTokens,
		List<Attribute>? attributes
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		keyToken,
		meToken,
		nameToken,
		genericTokens,
		attributes
	) {}

	public override void resolveStructure(Module? ownModule, Scope? ownScope)
	{
		Console.Write(".. RESOLVE MODULE STRUCTURE: ");
		this.nameToken.write();
		Console.WriteLine(" ..");

		base.resolveStructure(this, ownScope);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Name? context, Call? caller)
	{
		Console.Write(".. RESOLVE MODULE STATEMENTS: ");
		this.nameToken.write();
		Console.WriteLine(" ..");

		base.resolveStatements(this, ownScope, null, caller);
	}

	// ---

	public void addUsedTypeDefine(TypeDefine typeDefine)
	{
		if (this.usedTypeDefines == null) this.usedTypeDefines = new List<TypeDefine>();
		if (this.usedTypeDefines.Contains(typeDefine)) return; // Already have it.

		this.usedTypeDefines.Add(typeDefine);

		// Recursively add all type-define's member types.
		if (typeDefine.definition is Scope typeScope && typeScope.varDefines != null)
		{
			foreach (var memberVar in typeScope.varDefines)
			{
				if (memberVar.isGlobal()) continue; // Skip globals.

				var memberType = memberVar.typeDefine;
				if (memberType == null)
				{
					Compiler.startError();
					Compiler.writeError("Failed to add used type define: Member has no type - ");
					Compiler.writeErrorLine(memberVar.nameToken);
					return;
				}

				this.addUsedTypeDefine(memberType);
			}
		}
	}

	public void addUsedFuncDefine(FuncDefine funcDefine)
	{
		if (this.usedFuncDefines == null) this.usedFuncDefines = new List<FuncDefine>();
		if (this.usedFuncDefines.Contains(funcDefine)) return; // Already have it.

		this.usedFuncDefines.Add(funcDefine); // NOTE: Parameters and return-types are added in `resolveStatements` pass.
	}

	public void addUsedVarDefine(VarDefine varDefine)
	{
		if (this.usedVarDefines == null) this.usedVarDefines = new List<VarDefine>();
		if (this.usedVarDefines.Contains(varDefine)) return; // Already have it.

		this.usedVarDefines.Add(varDefine);

		var varTypeDefine = varDefine.getTypeDefine();
		if (varTypeDefine != null) this.addUsedTypeDefine(varTypeDefine);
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

		// Check type define and pointer marks.
		var typeName = TypeName.fromTypeNode(v.typeNode);
		if (typeName == null) return false;
		if (typeName.define != t) return false;
		if (typeName.typeMarkToken != null) return false;
		
		// Check type define's for pointers types.
		var typeDefine = TypeDefine.fromTypeNode(v.typeNode);
		if (typeDefine == null) return false;
		if (typeDefine.isEmbedAsPointer()) return false;

		return true;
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
			if (aScope == null) continue; // TODO: Report error.

			while (j >= 0)
			{
				var b = this.usedTypeDefines[j];
				var bScope = b.definition as Scope;
				if (bScope == null) continue; // TODO: Report error.

				var bInA = aScope.varDefines?.Find(v => varIsLocalOfType(v, b));
				var aInB = bScope.varDefines?.Find(v => varIsLocalOfType(v, a));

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

				if (aScope == null) continue; // TODO: Report error.
				if (bScope == null) continue; // TODO: Report error.

				var bInA = aScope.varDefines?.Find(v => varIsLocalOfType(v, b));
				var aInB = bScope.varDefines?.Find(v => varIsLocalOfType(v, a));

				printSortComparison(a, b, bInA, aInB);

				if (bInA != null) // B in A
				{
					if (j > i) // Swap B is after A (j > i).
					{
						this.usedTypeDefines[i] = b;
						this.usedTypeDefines[j] = a;
						//break;
					}
				}
				//else if (aInB != null) // A in B
				//{
				//	if (j < i) // Swap if A is after B (j < i).
				//	{
				//		this.usedTypeDefines[i] = b;
				//		this.usedTypeDefines[j] = a;
				//		//break;
				//	}
				//}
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
		Token keyToken,
		Token? meToken,
		Token nameToken,
		List<Token>? genericTokens,
		List<Attribute>? attributes
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		keyToken,
		meToken,
		nameToken,
		genericTokens,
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
			Compiler.startError();
			Compiler.writeErrorLine("Failed to make TypeDefine from TypeNode: Name expected.");
			return null;
		}

		if (typeName.define == null)
		{
			Compiler.startError();
			Compiler.writeErrorLine("Failed to make TypeDefine from TypeNode: Define is null.");
			return null;
		}

		var typeDefine = typeName.define as TypeDefine;
		if (typeDefine == null)
		{
			Compiler.startError();
			Compiler.writeErrorLine("Failed to make TypeDefine from TypeNode.");
			return null;
		}

		return typeDefine;
	}

	public bool isPassByPointer()
	{
		switch (this.keyToken.kind)
		{
			case Token.Kind.AspectKeyword:
			case Token.Kind.ObjectKeyword:
			case Token.Kind.EntityKeyword: return true;
		}

		return false;
	}

	public bool isEmbedAsPointer()
	{
		switch (this.keyToken.kind)
		{
			case Token.Kind.ObjectKeyword:
			case Token.Kind.EntityKeyword: return true;
		}

		return false;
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
		Token keyToken,
		Token? meToken,
		Token nameToken,
		List<Token>? genericTokens,
		List<Parameter>? parameters,
		List<Attribute>? attributes,
		Node? typeNode
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		keyToken,
		meToken,
		nameToken,
		genericTokens,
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

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Name? context, Call? caller)
	{
		if (this.parameters != null)
		{
			foreach (var param in this.parameters)
			{
				param.resolveStatements(ownModule, ownScope, null, caller);
			}
		}

		this.typeNode?.resolveStatements(ownModule, ownScope, null, caller);

		base.resolveStatements(ownModule, ownScope, null, caller);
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
			Console.WriteLine("> MATCHED! - EMPTY");
			return true; // Match!
		}

		if (this.parameters != null && call.arguments != null)
		{
			if (this.parameters.Count != call.arguments.Count) return false;

			for (int i = 0; i < this.parameters.Count; ++i)
			{
				var paramType = this.parameters[i].typeDefine;
				if (paramType == null)
				{
					Console.WriteLine($"> MATCH FAIL: PARAM TYPE NULL [{i}]");
					return false;
				}
				
				var argType = call.arguments[i].getTypeDefine();
				if (argType == null)
				{
					Console.WriteLine($"> MATCH FAIL: ARG TYPE NULL [{i}]");
					return false;
				}

				if (!match(argType, paramType))
				{
					return false;
				}
			}
		}

		static bool match(TypeDefine argType, TypeDefine paramType)
		{
			var isMatch = (argType == paramType);

			Console.Write("> MATCH (arg: ");
			argType.nameToken.write();
			Console.Write(") is (param: ");
			paramType.nameToken.write();
			Console.Write(") == ");
			Console.WriteLine(isMatch);

			return isMatch;
		}

		Console.WriteLine("> MATCHED!");
		return true; // Match!
	}
}

// ---

public class VarDefine : AssignedDefine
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
		List<Token>? genericTokens,
		List<Attribute>? attributes,
		Assignment? assignment
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		meToken,
		nameToken,
		typeNode,
		genericTokens,
		attributes,
		assignment
	) {
		this.keyToken = keyToken;
	}
}

public class Parameter : AssignedDefine
{
	public Parameter(
		Module? ownModule,
		KeyDefine? ownDefine,
		Scope? ownScope,
		Token? meToken,
		Token nameToken,
		Node? typeNode,
		List<Token>? genericTokens,
		List<Attribute>? attributes,
		Assignment? assignment
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		meToken,
		nameToken,
		typeNode,
		genericTokens,
		attributes,
		assignment
	) {}

	public bool isPointerParameter()
	{
		if (this.typeNode == null)
		{
			Compiler.startError();
			Compiler.writeErrorLine("Failed to check pointer parameter: TypeNode is null.");
			return false;
		}

		if (this.typeDefine == null)
		{
			Compiler.startError();
			Compiler.writeErrorLine("Failed to check pointer parameter: TypedNode's define is null.");
			return false;
		}

		// Handle based on type definition.
		switch (this.typeDefine.keyToken.kind)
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
			Compiler.startError();
			Compiler.writeErrorLine("Failed to check pointer parameter: TypeName is null.");
			return false;
		}

		if (paramTypeName.typeMarkToken != null)
		{
			return true;
		}

		return false;
	}
}
