namespace Ez;

//using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

public class Module : KeyDefine
{
	internal FuncDefine? entryPoint;
	internal System.DateTime latestSourceWriteUtc;
	internal readonly List<TypeDefine> exitEntities = new();
	internal readonly List<VarDefine> exitGlobals = new();
	internal readonly List<Module> exitModules = new();
	internal bool hasExitFinalizers => this.exitEntities.Count != 0 || this.exitGlobals.Count != 0;
	// These are accumulated defines used by this module which are needed for C output.
	public Package? ownPackage;
	public ConfigFile[]? configFiles;
	// The module's path inside its package when it is made from files; null for a `module Name { }` block.
	internal string[]? filePath;

	// `module Name = Some.Path`: a second name for a module. A lookup answers with the module it names.
	internal Node? aliasNode;
	internal Module? aliasTarget;
	internal bool isResolvingAlias;
	internal bool isAlias => this.aliasNode != null;

	// `module Name<T> { }`: kept as source. Each distinct list of arguments makes one ordinary module from it.
	internal GenericDefine[]? typeParameters;
	internal Parser? templateBody;
	internal readonly List<Module> bindings = new();
	internal bool isTemplate => this.typeParameters != null;

	// For a module made from a generic one: that one, its arguments, and how it is written (`Resources<Mesh>`).
	internal Module? templateOf;
	internal string? bindingKey;
	internal string? writtenName;
	internal Generic[]? bindingArgs;
	internal Module? bindingModule;
	internal CodeScope? bindingScope;
	internal Token bindingToken;

	// `module Name Some.Trait { }`: the trait the module takes, as written and as found.
	internal Node? traitNode;
	internal TypeDefine? traitDefine;
	// A module that takes a trait under `Ez.GPU.Shader` is a shader: the shader backend writes its stages.
	internal bool isShader => this.traitDefine != null;
	internal readonly List<ShaderStage> shaderStages = new();

	public CAttribute[]? usedUseExtern;
	public UsedDefine<TypeDefine>[]? usedTypeDefines;
	//public TypeDefine[]? usedTypeDefines;
	public FuncDefine[]? usedFuncDefines;
	public VarDefine[]? usedVarDefines;

	public Module(
		Package? ownPackage,
		Module? ownModule,
		KeyDefine? ownDefine,
		CodeScope? ownScope,
		Token keyToken,
		Token? meToken,
		Token nameToken,
		Attribute[]? attributes
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		keyToken,
		meToken,
		nameToken,
		attributes
	)
	{
		this.ownPackage = ownPackage;
	}

	// `registerPackages` is false for a module that is only parsed to look at it, and never becomes part of the program.
	public void addConfig(ConfigFile configFile, bool registerPackages = true)
	{
		this.configFiles = (this.configFiles == null) ? [configFile] : this.configFiles.Add(configFile);
		if (!registerPackages) return;

		// Check for additional package references in config.
		var packagePaths = configFile.getValueList("Ez", "PackagePaths");
		if (packagePaths != null)
		{
			foreach (var packagePath in packagePaths)
			{
				Compiler.addPackage(configFile.resolvePath(packagePath), this.ownPackage);
			}
		}
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		//Console.Write("  ");
		//Console.WriteLine(this.textPath());

		this.resolveTrait();

		var outer = this.enterBinding();
		try { base.resolveStructure(this, ownScope, null); }
		finally { Compiler.errorContext = outer; }
	}

	private void resolveTrait()
	{
		if (this.traitNode == null || this.traitDefine != null) return;

		this.traitNode.resolveStructure(this.ownModule, this.ownScope, null);
		var define = this.traitNode.getTypeDefine();
		if (define == null || !define.isTrait() || this.traitNode.getTypeName()?.hasDecorations() == true)
			throw new Compiler.Error($"What a module takes after its name is a trait, as in `module {this.nameToken.toText()} GPU.Shader {{ ... }}`: {this.nameToken.toError()}");

		// The one kind of module there is: a shader. A trait that says nothing about shaders has no meaning on a module yet.
		var isShaderTrait = false;
		for (TypeDefine? type = define; type != null; type = type.getBaseDefine())
		{
			var home = type.ownModule;
			if (type.nameToken.isText("Shader") && home != null && home.nameToken.isText("GPU") && home.ownModule == Compiler.ezModule)
				isShaderTrait = true;
		}
		if (!isShaderTrait)
			throw new Compiler.Error($"A module takes a trait under `GPU.Shader`, which makes it a shader. `{define.nameToken.toText()}` is not one: {this.nameToken.toError()}");

		this.traitDefine = define;
		Compiler.shaderModules.Add(this);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		//Console.Write("  ");
		//Console.WriteLine(this.textPath());

		var outer = this.enterBinding();
		try { base.resolveStatements(this, ownScope, null, caller); }
		finally { Compiler.errorContext = outer; }
	}

	public override void injectPreResolve(Module? ownModule, CodeScope? ownScope, Node? context)
	{
		var outer = this.enterBinding();
		try { base.injectPreResolve(ownModule, ownScope, context); }
		finally { Compiler.errorContext = outer; }
	}

	public override void injectPostResolve(Module? ownModule, CodeScope? ownScope, Node? context)
	{
		var outer = this.enterBinding();
		try { base.injectPostResolve(ownModule, ownScope, context); }
		finally { Compiler.errorContext = outer; }
	}

	// An error inside a module made from a generic one says which one it is, since the generic module is
	// checked with each list of arguments it is named with. Returns the context to put back.
	internal string? enterBinding()
	{
		var outer = Compiler.errorContext;
		if (this.templateOf != null && outer == null)
			Compiler.errorContext = $"This is inside `{this.writtenName}`: the generic module `{this.templateOf.nameToken.toText()}` is checked with the arguments it is named with, here those at {this.bindingToken.toError()}.";
		return outer;
	}

	// ---

	public void addUsedUseExtern(CAttribute externAttr)
	{
		if (this.usedUseExtern == null) this.usedUseExtern = new CAttribute[0];
		//if (this.usedUseExtern.Contains(externAttr)) throw new Compiler.Error("Already have Use extern.");
		if (this.usedUseExtern.Any(e => e.nameLiteral.token.isText(externAttr.nameLiteral.token))) throw new Compiler.Error("Already have Use extern.");

		this.usedUseExtern = this.usedUseExtern.Add(externAttr);
	}

	public UsedDefine<TypeDefine>? addUsedTypeDefine(TypeDefine typeDefine)
	{
		return this.addUsedTypeDefine(typeDefine, null);
	}

	private UsedDefine<TypeDefine>? addUsedTypeDefine(TypeDefine typeDefine, Queue<UsedDefine<TypeDefine>>? pending)
	{
		if (typeDefine is GenericDefine) return null;
		if (typeDefine.isTrait()) return null; // A trait has no storage and no code of its own.

		if (this.usedTypeDefines == null) this.usedTypeDefines = new UsedDefine<TypeDefine>[0];

		var foundTypeDefine = this.usedTypeDefines.Find(x => x.define == typeDefine);
		if (foundTypeDefine != null) return foundTypeDefine; // Already have it.

		var usedTypeDefine = new UsedDefine<TypeDefine>(typeDefine, null);
		this.usedTypeDefines = this.usedTypeDefines.Add(usedTypeDefine);

		// Recursively add base type-define if present.
		var baseTypeDef = typeDefine.getBaseDefine();
		if (baseTypeDef != null && baseTypeDef is not GenericDefine)
		{
			var usedBaseType = this.addUsedTypeDefine(baseTypeDef, pending);
			var baseTypeName = typeDefine.getBaseTypeName();
			if (usedBaseType != null && baseTypeName != null && baseTypeName.hasConcreteGenericArgs())
			{
				baseTypeDef.findOrAddGenerics(baseTypeName);
				addUsedSpecialization(usedBaseType, baseTypeName, pending);
			}
		}

		// Recursively add all type-define's member types.
		if (typeDefine.definition is CodeScope typeScope && typeScope.varDefines != null)
		{
			foreach (var memberVar in typeScope.varDefines)
			{
				if (memberVar.isGlobal()) continue; // Skip globals.

				var memberTypeDef = memberVar.getTypeDefine()!.getTypeDefine()!;
				if (memberTypeDef is GenericDefine) continue;

				var usedMemberType = this.addUsedTypeDefine(memberTypeDef, pending);
				var memberTypeName = memberVar.getTypeName();
				if (usedMemberType != null && memberTypeName != null && memberTypeName.hasConcreteGenericArgs())
				{
					memberTypeDef.findOrAddGenerics(memberTypeName);
					addUsedSpecialization(usedMemberType, memberTypeName, pending);
				}
			}
		}

		return usedTypeDefine;
	}

	// `asDefault`: an `init()` that another `init` runs to give a field its default. That is a use only if that `init` is used.
	public void addUsedFuncDefine(FuncDefine funcDefine, bool asDefault = false)
	{
		if (funcDefine.isInjectedInit && !asDefault) funcDefine.isInjectedInitUsed = true;
		if (this.usedFuncDefines == null) this.usedFuncDefines = new FuncDefine[0];
		if (this.usedFuncDefines.Contains(funcDefine)) return; // Already have it.

		this.usedFuncDefines = this.usedFuncDefines.Add(funcDefine); // NOTE: Parameters and return-types are added in `resolveStatements` pass.
	}

	public void addUsedVarDefine(VarDefine varDefine)
	{
		if (this.usedVarDefines == null) this.usedVarDefines = new VarDefine[0];
		if (this.usedVarDefines.Contains(varDefine)) return; // Already have it.

		this.usedVarDefines = this.usedVarDefines.Add(varDefine);

		var varTypeDef = varDefine.getTypeDefine();
		if (varTypeDef != null)
		{
			var usedType = this.addUsedTypeDefine(varTypeDef);

			// A global of a generic type that another module declares (`Other.items`, a `List<Thing>`):
			// this module reads its fields, so it needs that specialization as well.
			var varTypeName = varDefine.getTypeName();
			if (usedType != null && varTypeName != null && varTypeName.hasConcreteGenericArgs())
			{
				(varTypeDef.getTypeDefine() ?? varTypeDef).findOrAddGenerics(varTypeName);
				addUsedSpecialization(usedType, varTypeName, null);
			}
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

	// The path as it is written in source, for messages: a module made from a generic one shows its arguments.
	internal string shownPath()
	{
		var name = this.writtenName ?? this.nameToken.toText();
		if (this.ownDefine is Module outer and not Package) return outer.shownPath() + "." + name;
		return name;
	}

	// ---

	//private static void printSortComparison(TypeDefine a, TypeDefine b, VarDefine? bInA, VarDefine? aInB)
	//{
	//	Console.Write("SORT - ");
	//	a.nameToken.write();
	//	Console.Write(" vs ");
	//	b.nameToken.write();
	//	Console.Write(" -- ");
	//	Console.Write(bInA != null);
	//	Console.Write(" : ");
	//	Console.Write(aInB != null);
	//	Console.WriteLine();
	//}

	private static bool varIsLocalOfType(UsedDefine<TypeDefine> ownerUsedType, VarDefine varDef, TypeDefine typeDef)
	{
		if (varDef.meToken == null) return false;

		var varTypeName = varDef.getTypeName()!;
		if (varTypeName.isPointerWhenMember()) return false;

		// Check type define and pointer marks.
		var varTypeDef = varDef.getTypeDefine()?.getTypeDefine();
		if (varTypeDef == null) throw new Compiler.Error($"Failed to check VarDefine is local type: TypeName is null - {varDef.nameToken.toError()}");

		if (varTypeDef is GenericDefine genDef)
		{
			if (typeDef.isPointerWhenMember()) return false;
			if (ownerUsedType.generics != null)
			{
				foreach (var usedGen in ownerUsedType.generics)
				{
					if (genDef.index < usedGen.arguments.Length && usedGen.arguments[genDef.index].typeName?.getTypeDefine() == typeDef)
					{
						return true;
					}
				}
			}
			return false;
		}

		if (varTypeDef.isPointerWhenMember()) return false;
		if (varTypeDef != typeDef) return false;

		return true;
	}

	//public void sortUsed_Quick()
	//{
	//	if (this.usedTypeDefines == null) return;

	//	// NOTE: This version has a BUG because List.Sort() is a QuickSort algo and
	//	// therefor will NOT always compare every item in the list to every other (instead
	//	// assuming that `C < A` if `B < A` and `C < B` which allows it to skip numeric items).

	//	this.usedTypeDefines.Sort((a, b) =>
	//	{
	//		var aType = a.define;
	//		var bType = b.define;

	//		var aScope = aType.definition as CodeScope;
	//		var bScope = bType.definition as CodeScope;

	//		if (aScope == null) return 0; // TODO: Report error.
	//		if (bScope == null) return 0; // TODO: Report error.

	//		if (aScope.varDefines == null) return 0;
	//		if (bScope.varDefines == null) return 0;

	//		var bInA = aScope.varDefines.Find(v => varIsLocalOfType(v, bType));
	//		var aInB = bScope.varDefines.Find(v => varIsLocalOfType(v, aType));

	//		//printSortComparison(aType, bType, bInA, aInB);

	//		//if (aInB == null && bInA != null) return 1;
	//		//if (aInB != null && bInA == null) return -1;
	//		//return 0;

	//		if (bInA != null) return 1;
	//		if (aInB != null) return -1;
	//		return 0;
	//	});
	//}

	//public void sortUsed_Insertion()
	//{
	//	if (this.usedTypeDefines == null) return;

	//	for (int i = 1; i < this.usedTypeDefines.Length; i++)
	//	{
	//		int j = i - 1;

	//		var a = this.usedTypeDefines[i];
	//		var aType = a.define;
	//		var aScope = aType.definition as CodeScope;
	//		if (aScope == null) continue; // TODO: Report error.
	//		if (aScope.varDefines == null) continue;

	//		while (j >= 0)
	//		{
	//			var b = this.usedTypeDefines[j];
	//			var bType = b.define;
	//			var bScope = bType.definition as CodeScope;
	//			if (bScope == null) continue; // TODO: Report error.
	//			if (bScope.varDefines == null) continue;

	//			var bInA = aScope.varDefines.Find(v => varIsLocalOfType(v, bType));
	//			var aInB = bScope.varDefines.Find(v => varIsLocalOfType(v, aType));

	//			//printSortComparison(aType, bType, bInA, aInB);

	//			if (bInA != null) break;
	//			//if (aInB != null) break;

	//			this.usedTypeDefines[j + 1] = b;
	//			j--;
	//		}

	//		this.usedTypeDefines[j + 1] = a;
	//	}
	//}

	public void sortUsed_Bubble()
	{
		if (this.usedTypeDefines == null) return;

		int n = this.usedTypeDefines.Length;

		for (int i = 0; i < n; i++)
		{
			for (int j = 0; j < n; j++)
			{
				if (i == j) continue; // Skip self-comparison.

				var a = this.usedTypeDefines[i];
				var b = this.usedTypeDefines[j];

				var aType = a.define;
				var bType = b.define;

				if (aType.isEnum()) // Push enums to the top.
				{
					this.usedTypeDefines[i] = b;
					this.usedTypeDefines[j] = a;
					continue;
				}

				if (bType.isEnum()) // Push enums to the top.
				{
					this.usedTypeDefines[i] = a;
					this.usedTypeDefines[j] = b;
					continue;
				}

				var aScope = aType.definition as CodeScope;
				var bScope = bType.definition as CodeScope;

				if (aScope == null) continue; // TODO: Report error.
				if (bScope == null) continue; // TODO: Report error.

				var bInA = aType.isDerivedFrom(bType) || (aScope.varDefines != null && aScope.varDefines.Find(v => varIsLocalOfType(a, v, bType)) != null);
				var aInB = bType.isDerivedFrom(aType) || (bScope.varDefines != null && bScope.varDefines.Find(v => varIsLocalOfType(b, v, aType)) != null);

				//printSortComparison(aType, bType, bInA, aInB);

				if (bInA && !aInB) // B in A
				{
					if (j > i) // Swap if B is after A (j > i).
					{
						this.usedTypeDefines[i] = b;
						this.usedTypeDefines[j] = a;
					}
				}
				else if (aInB && !bInA) // A in B
				{
					if (j < i) // Swap if A is after B (j < i).
					{
						this.usedTypeDefines[i] = b;
						this.usedTypeDefines[j] = a;
					}
				}
			}
		}
	}

	public void addSpecializedMemberTypes()
	{
		if (this.usedTypeDefines == null) return;

		var pending = new Queue<UsedDefine<TypeDefine>>();
		var processed = new Dictionary<UsedDefine<TypeDefine>, int>();
		foreach (var entry in this.usedTypeDefines)
		{
			if (entry.generics != null) pending.Enqueue(entry);
		}

		while (pending.Count > 0)
		{
			var usedType = pending.Dequeue();
			var specializations = usedType.generics;
			if (specializations == null || usedType.define.definition is not CodeScope { varDefines: not null } scope) continue;

			// An iterator's body is expanded into the module that calls it, and may reach into a heap member.
			var hasIterator = false;
			if (scope.funcDefines != null)
			{
				foreach (var function in scope.funcDefines)
				{
					if (function.keyToken.kind == Token.Kind.IterKeyword) hasIterator = true;
				}
			}

			processed.TryGetValue(usedType, out int first);
			processed[usedType] = specializations.Length;
			for (int i = first; i < specializations.Length; i++)
			{
				foreach (var member in scope.varDefines)
				{
					if (!member.isMember()) continue;
					var name = member.getTypeName()?.substituteGenerics(usedType.define, specializations[i]);
					var define = name?.getTypeDefine()?.getTypeDefine();
					// A field of a generic parameter's type may be left to its default, which is the bound type's `init()`.
					if (name != null && member.getTypeName()?.getTypeDefine() is GenericDefine)
					{
						var defaultInit = define == null ? null : InitDefault.findInit(define);
						if (defaultInit != null && !name.isWeak() && !name.hasQuestionMark() && !name.hasPointerMarks())
						{
							this.addUsedFuncDefine(defaultInit, true);
							usedType.define.ownModule?.addUsedFuncDefine(defaultInit, true);
							if (defaultInit.ownModule != this || defaultInit.ownModule != usedType.define.ownModule) defaultInit.isUsedByOtherModules = true;
						}
					}
					if (name == null || define == null || !name.hasConcreteGenericArgs()) continue;
					if (name.isPointerWhenMember() && !hasIterator) continue;

					var dependency = this.addUsedTypeDefine(define, pending);
					if (dependency == null) continue;
					addUsedSpecialization(dependency, name, pending);
				}
			}
		}
	}

	private static void addUsedSpecialization(UsedDefine<TypeDefine> entry, TypeName name, Queue<UsedDefine<TypeDefine>>? pending)
	{
		var previous = entry.generics;
		entry.findOrAddGenerics(name);
		if (previous != entry.generics) pending?.Enqueue(entry);
	}
}
