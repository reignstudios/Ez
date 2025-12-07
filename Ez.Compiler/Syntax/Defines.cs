namespace Ez;

using System;
using System.Linq;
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
	public bool isLocal() => (this.ownDefine is FuncDefine);
}

public abstract class TypedDefine : NamedDefine
{
	public Node? typeNode;
	public TypeName? typeName;
	public TypeDefine? typeDefine;
	public Assignment? assignment;

	public TypedDefine(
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
		genericTokens,
		attributes)
	{
		this.typeNode = typeNode;
		this.assignment = assignment;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope)
	{
		if (this.typeNode != null)
		{
			this.typeNode.resolveStructure(ownModule, ownScope);

			this.typeName = TypeName.fromTypeNode(this.typeNode);
			if (this.typeName == null) throw new Compiler.Error($"Failed to get TypeName: {this.nameToken.toError()}");
			
			this.typeDefine = TypeDefine.fromTypeName(this.typeName);
			if (this.typeName == null) throw new Compiler.Error($"Failed to get TypeDefine: {this.nameToken.toError()}");
		}

		if (this.assignment != null)
		{
			this.assignment.resolveStructure(ownModule, ownScope);
		}
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Name? context, Call? caller)
	{
		if (this.typeNode != null)
		{
			this.typeNode.resolveStatements(ownModule, ownScope, null, caller);
			//this.typeDefine = TypeDefine.fromTypeNode(this.typeNode);
			//this.typeDefine = TypeDefine.fromTypeName(this.typeName);
		}

		if (this.assignment != null)
		{
			this.assignment.resolveStatements(ownModule, ownScope);

			// Lookup type name and define from assignment if it's not explictly provided.
			if (this.typeDefine == null && this.assignment != null)
			{
				this.typeDefine = this.assignment.node.getTypeDefine();

				if (this.typeName == null)
				{
					this.typeName = TypeName.fromAssignment(this.assignment.node);
				}
			}
		}
	}

	public override TypeDefine? getTypeDefine()
	{
		return this.typeDefine;
	}

	public bool isPointerLocalVariable()
	{
		//if (this.typeNode == null) throw new Compiler.Error($"Failed to check pointer argument: TypeNode is null - {this.nameToken.toError()}");
		if (this.typeDefine == null) throw new Compiler.Error($"Failed to check pointer parameter: TypedNode's define is null - {this.nameToken.toError()}");

		// Handle based on type definition.
		switch (this.typeDefine.keyToken.kind)
		{
			case Token.Kind.AspectKeyword:
			case Token.Kind.ObjectKeyword:
			case Token.Kind.EntityKeyword:
				return true;
		}

		// Check if type name has pointer marks.
		TypeName typeName;
		if (this.typeName != null)
		{
			typeName = this.typeName;
		}
		else if (this.assignment != null)
		{
			var assignTypeName = TypeName.fromAssignment(this.assignment.node);
			if (assignTypeName == null) throw new Compiler.Error($"Failed to check pointer type: Assignment has no type - {this.nameToken.toError()}");

			typeName = assignTypeName;
		}
		else
		{
			throw new Compiler.Error($"Failed to check pointer type: Can't get TypeName - {this.nameToken.toError()}");
		}

		//var typeName = this.typeName;
		//if (typeName == null) throw new Compiler.Error($"Failed to check pointer argument: TypeName is null - {this.nameToken.toError()}");

		return (typeName.typeMarkToken != null);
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
		//base.resolveStructure(ownModule, scope);
		this.definition?.resolveStructure(ownModule, ownScope);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Name? context, Call? caller)
	{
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

	public Module findModule(string name)
	{
		if (this.definition is Scope defScope)
		{
			return defScope.findModule(name);
		}

		throw new Compiler.Error($"Failed to find Module by name: {name}");
	}

	public TypeDefine findTypeDefine(string name)
	{
		if (this.definition is Scope defScope)
		{
			return defScope.findTypeDefine(name);
		}

		throw new Compiler.Error($"Failed to find TypeDefine by name: {name}");
	}

	//public FuncDefine findFuncDefine(string name, List<Parameter> parameters)
	//{
	//	if (this.definition is Scope defScope)
	//	{
	//		return defScope.findFuncDefine(name, parameters);
	//	}
	//	
	//	throw new Compiler.Error($"Failed to find FuncDefine by name: {name}");
	//}

	public FuncDefine findFuncDefine(Call call, bool isInit = false)
	{
		if (this.definition is Scope defScope && defScope.funcDefines != null)
		{
			foreach (var funcDefine in defScope.funcDefines)
			{
				if (isInit && funcDefine.keyToken.kind != Token.Kind.InitKeyword) continue;
				if (funcDefine.hasMatchingParameters(call)) return funcDefine;
			}
		}

		throw new Compiler.Error("Failed to find FuncDefine of Call.");
	}
}

// ---

public class UsedGenerics
{
	public List<TypeDefine> typeDefines;

	public UsedGenerics(List<TypeDefine> typeDefines)
	{
		this.typeDefines = typeDefines;
	}
}

public class UsedDefine<T> where T : NamedDefine
{
	public T define;
	public List<UsedGenerics>? generics;

	public UsedDefine(T define, List<UsedGenerics>? generics)
	{
		this.define = define;
		this.generics = generics;
	}

	public UsedGenerics? findOrAddGenerics(TypeName typeName)
	{
		if (typeName.genericArgs == null) return null;

		// Look for existing used generics which match TypeName's set.
		UsedGenerics? foundGenerics = null;
		if (generics != null)
		{
			var typeNameGenericsCount = typeName.genericArgs.Length;

			foreach (var usedGenerics in generics)
			{
				// Skip if TypeName generics counts don't match UsedGeneric.
				if (typeNameGenericsCount != usedGenerics.typeDefines.Count)
				{
					continue;
				}

				var isMatch = true;

				// Check each type in generics against the other for match.
				for (int i = 0; i < typeNameGenericsCount; ++i)
				{
					var genericTypeName = typeName.genericArgs[i].typeName;
					if (genericTypeName == null)
					{
						isMatch = false;
						break;
					}

					if (genericTypeName.define != usedGenerics.typeDefines[i])
					{
						isMatch = false;
						break;
					}
				}
			
				if (isMatch)
				{
					foundGenerics = usedGenerics;
					break;
				}
			}
		}

		// If we didn't find a match, add the generics to used as new.
		if (foundGenerics == null)
		{
			var usedGenericTypes = new List<TypeDefine>();
			foreach (var typeGeneric in typeName.genericArgs)
			{
				var genTypeName = typeGeneric.typeName;
				if (genTypeName == null) throw new Exception($"Expected TypeName - {typeName.token.toText()}");

				var genTypeDef = genTypeName.typeDefine;
				if (genTypeDef == null) throw new Exception($"Expected TypeDefine - {typeName.token.toText()}");

				usedGenericTypes.Add(genTypeDef);
			}
			foundGenerics = new UsedGenerics(usedGenericTypes);

			// Add to used generics list.
			if (generics == null) generics = new List<UsedGenerics>() { foundGenerics };
			else generics.Add(foundGenerics);
		}

		return foundGenerics;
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
	public bool needsBuild;
	public Package? ownPackage;
	public List<ExternAttribute>? usedUseExtern;
	public List<UsedDefine<TypeDefine>>? usedTypeDefines;
	//public List<TypeDefine>? usedTypeDefines;
	public List<FuncDefine>? usedFuncDefines;
	public List<VarDefine>? usedVarDefines;

	public Module(
		Package? ownPackage,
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
	) {
		this.ownPackage = ownPackage;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope)
	{
		Console.Write("  ");
		Console.WriteLine(this.textPath());

		base.resolveStructure(this, ownScope);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Name? context, Call? caller)
	{
		Console.Write("  ");
		Console.WriteLine(this.textPath());

		base.resolveStatements(this, ownScope, null, caller);
	}

	// ---

	public void addUsedUseExtern(ExternAttribute externAttr)
	{
		if (this.usedUseExtern == null) this.usedUseExtern = new List<ExternAttribute>();
		//if (this.usedUseExtern.Contains(externAttr)) throw new Compiler.Error("Already have Use extern.");
		if (this.usedUseExtern.Any(e => e.nameLiteral.token.isText(externAttr.nameLiteral.token))) throw new Compiler.Error("Already have Use extern.");

		this.usedUseExtern.Add(externAttr);
	}

	public UsedDefine<TypeDefine>? addUsedTypeDefine(TypeDefine typeDefine)
	{
		if (this.usedTypeDefines == null) this.usedTypeDefines = new List<UsedDefine<TypeDefine>>();

		var foundTypeDefine = this.usedTypeDefines.Find(x => x.define == typeDefine);
		if (foundTypeDefine != null) return foundTypeDefine; // Already have it.

		var usedTypeDefine = new UsedDefine<TypeDefine>(typeDefine, null);
		this.usedTypeDefines.Add(usedTypeDefine);

		// Recursively add all type-define's member types.
		if (typeDefine.definition is Scope typeScope && typeScope.varDefines != null)
		{
			foreach (var memberVar in typeScope.varDefines)
			{
				if (memberVar.isGlobal()) continue; // Skip globals.

				var memberType = memberVar.typeDefine;
				if (memberType == null)
				{
					throw new Compiler.Error($"Failed to add used type define: Member has no type - {memberVar.nameToken.toError()}");
				}

				this.addUsedTypeDefine(memberType);
			}
		}

		return usedTypeDefine;
	}

	public void addUsedFuncDefine(FuncDefine funcDefine)
	{
		if (this.usedFuncDefines == null) this.usedFuncDefines = new List<FuncDefine>();
		if (this.usedFuncDefines.Contains(funcDefine)) return; // Already have it.

		this.usedFuncDefines.Add(funcDefine); // NOTE: Parameters and return-types are added in `resolveStatements` pass.
		this.checkIfNeedsBuild(funcDefine);
	}

	public void addUsedVarDefine(VarDefine varDefine)
	{
		if (this.usedVarDefines == null) this.usedVarDefines = new List<VarDefine>();
		if (this.usedVarDefines.Contains(varDefine)) return; // Already have it.

		this.usedVarDefines.Add(varDefine);

		var varTypeDefine = varDefine.getTypeDefine();
		if (varTypeDefine == null) throw new Compiler.Error("Failed to get var's Type Define.");
		
		this.addUsedTypeDefine(varTypeDefine);
		this.checkIfNeedsBuild(varTypeDefine);
	}

	private void checkIfNeedsBuild(AttributedNode attrNode)
	{
		var attrModule = attrNode.ownModule;
		if (attrModule == null) return; // Package level.
		if (attrModule.needsBuild) return; // Already flagged.

		// Only flag from main package.
		if (this.ownPackage != Compiler.mainPackage) return;

		// Only flag if node isn't an extern.
		if (!attrNode.hasAttribute<ExternAttribute>())
		{
			attrModule.needsBuild = true;
		}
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
		var typeName = v.typeName;//TypeName.fromTypeNode(v.typeNode);
		if (typeName == null) return false;
		if (typeName.define != t) return false;
		if (typeName.typeMarkToken != null) return false;
		
		// Check type define's for pointers types.
		var typeDefine = TypeDefine.fromTypeName(v.typeName);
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
			var aType = a.define;
			var bType = b.define;

			var aScope = aType.definition as Scope;
			var bScope = bType.definition as Scope;

			var bInA = aScope?.varDefines?.Find(v => varIsLocalOfType(v, bType));
			var aInB = bScope?.varDefines?.Find(v => varIsLocalOfType(v, aType));

			//printSortComparison(aType, bType, bInA, aInB);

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
			var aType = a.define;
			var aScope = aType.definition as Scope;
			if (aScope == null) continue; // TODO: Report error.

			while (j >= 0)
			{
				var b = this.usedTypeDefines[j];
				var bType = b.define;
				var bScope = bType.definition as Scope;
				if (bScope == null) continue; // TODO: Report error.

				var bInA = aScope.varDefines?.Find(v => varIsLocalOfType(v, bType));
				var aInB = bScope.varDefines?.Find(v => varIsLocalOfType(v, aType));

				//printSortComparison(aType, bType, bInA, aInB);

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

				var aType = a.define;
				var bType = b.define;

				var aScope = aType.definition as Scope;
				var bScope = bType.definition as Scope;

				if (aScope == null) continue; // TODO: Report error.
				if (bScope == null) continue; // TODO: Report error.

				var bInA = aScope.varDefines?.Find(v => varIsLocalOfType(v, bType));
				var aInB = bScope.varDefines?.Find(v => varIsLocalOfType(v, aType));

				//printSortComparison(aType, bType, bInA, aInB);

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

		var typeName = typeNode.getAs<TypeName>();
		if (typeName == null)
		{
			throw new Compiler.Error("Failed to make TypeDefine from TypeNode: Name expected.");
		}

		return fromTypeName(typeName);
	}

	public static TypeDefine? fromTypeName(TypeName? typeName)
	{
		if (typeName == null) return null;

		if (typeName.define == null)
		{
			throw new Compiler.Error("Failed to make TypeDefine from TypeNode: Define is null.");
		}

		var typeDefine = typeName.define as TypeDefine;
		//if (typeDefine == null)
		//{
		//	throw new Compiler.Error($"Failed to make TypeDefine from TypeNode - {typeName.define.nameToken}");
		//}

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
	public TypeName? typeName;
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
		this.typeName = TypeName.fromTypeNode(this.typeNode);
		this.typeDefine = TypeDefine.fromTypeName(this.typeName);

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
		//Console.WriteLine("> MATCHING ..");
		if (this.parameters == null && call.arguments != null) return false;
		if (this.parameters != null && call.arguments == null) return false;

		if (this.parameters == null && call.arguments == null)
		{
			//Console.WriteLine("> MATCHED! - EMPTY");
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
					//Console.WriteLine($"> MATCH FAIL: PARAM TYPE NULL [{i}]");
					return false;
				}
				
				var argType = call.arguments[i].getTypeDefine();
				if (argType == null)
				{
					//Console.WriteLine($"> MATCH FAIL: ARG TYPE NULL [{i}]");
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

			//Console.Write("> MATCH (arg: ");
			//argType.nameToken.write();
			//Console.Write(") is (param: ");
			//paramType.nameToken.write();
			//Console.Write(") == ");
			//Console.WriteLine(isMatch);

			return isMatch;
		}

		//Console.WriteLine("> MATCHED!");
		return true; // Match!
	}
}

// ---

public class VarDefine : TypedDefine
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

public class Parameter : TypedDefine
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
			throw new Compiler.Error("Failed to check pointer parameter: TypeNode is null.");
		}

		if (this.typeDefine == null)
		{
			throw new Compiler.Error("Failed to check pointer parameter: TypedNode's define is null.");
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
		var paramTypeName = this.typeName;//TypeName.fromTypeNode(this.typeNode);
		if (paramTypeName == null)
		{
			throw new Compiler.Error("Failed to check pointer parameter: TypeName is null.");
		}

		if (paramTypeName.typeMarkToken != null)
		{
			return true;
		}

		return false;
	}
}
