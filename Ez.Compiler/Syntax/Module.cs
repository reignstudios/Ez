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
	internal readonly List<int> exitLevels = new(); // For each of `exitGlobals`, its round: `Needs.level`.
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
		Strict.validate(this); // A wrong name after `Strict` or `Relax` is reported when the file is read.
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

		this.attachTrait();

		var outer = this.enterBinding();
		try { base.resolveStructure(this, ownScope, null); }
		finally { Compiler.errorContext = outer; }
	}

	internal static void attachTraits(CodeScope scope)
	{
		if (scope.modules == null) return;
		foreach (var module in scope.modules)
		{
			module.attachTrait();
			if (module.definition is CodeScope child) attachTraits(child);
		}
	}

	// Finds the trait the module takes, and gives the module the default bodies it does not write itself.
	// This is done before anything is resolved, as for a type that takes a trait: the functions added are resolved with the rest.
	private bool isTraitAttached;
	private void attachTrait()
	{
		if (this.traitNode == null || this.isTraitAttached) return;
		this.isTraitAttached = true;

		for (CodeScope? scope = this.ownScope as CodeScope; scope != null; scope = scope.owner?.ownScope as CodeScope)
		{
			if (scope.usingDefines == null) continue;
			foreach (var usingDefine in scope.usingDefines)
			{
				if (!usingDefine.hasAttribute<CAttribute>()) usingDefine.resolveDefinition();
			}
		}

		this.traitNode.resolveStructure(this.ownModule, this.ownScope, null);
		var define = this.traitNode.getTypeDefine();
		define = define?.getTypeDefine() ?? define;
		if (define == null || !define.isTrait() || this.traitNode.getTypeName()?.hasDecorations() == true)
			throw new Compiler.Error($"What a module takes after its name is a trait, as in `module {this.nameToken.toText()} GPU.Shader {{ ... }}`: {this.nameToken.toError()}");
		this.traitDefine = define;
		Compiler.shaderModules.Add(this);

		if (this.definition is not CodeScope moduleScope) return;
		this.injectShaderValue(moduleScope);
		if (define.definition is not CodeScope { funcDefines: not null } traitScope) return;
		foreach (var declared in traitScope.funcDefines)
		{
			if (declared.meToken != null || declared.defaultBody == null || this.findOwnFunction(moduleScope, declared.nameToken) != null) continue;
			var copy = declared.defaultBody.Value.parseModuleDefaultFunction(this, moduleScope);
			copy.isTraitDefault = true;
			copy.ownScope = moduleScope;
			moduleScope.addNode(copy);
		}
	}

	// What a shader is as a value: one record of the module, which implements `GPU.Shader`, behind a function that lends it.
	// `load(Shaders.Unlit)` hands it over. Its counts are known when the stages are written, so they come from a C function written then.
	internal const string shaderValueType = "ShaderValue_";
	internal const string shaderValueName = "shaderValue_";

	internal string shaderCountSymbol()
	{
		return "EzShader_" + this.shownPath().Replace('.', '_') + "_count";
	}

	internal string shaderInputSymbol()
	{
		return "EzShader_" + this.shownPath().Replace('.', '_') + "_input";
	}

	private void injectShaderValue(CodeScope moduleScope)
	{
		var text = new System.Text.StringBuilder();
		// A trait refers to an `object`, and a module variable takes no constructor as its value, so the record is made at its first use.
		text.Append($"object {shaderValueType} {{ var me.stages Int32 }}\n");
		text.Append($"var shaderHeld_ {shaderValueType}?\n");
		text.Append($"func {shaderValueName}() {shaderValueType}\n{{\n\tif shaderHeld_ == nil {{ shaderHeld_ = {shaderValueType}() }}\n\treturn shaderHeld_\n}}\n");
		text.Append($"func shaderCount_(stage Int32, resource Int32) Int32 @C(\"{this.shaderCountSymbol()}\")\n");
		text.Append($"func shaderInput_(index Int32, what Int32) Int32 @C(\"{this.shaderInputSymbol()}\")\n");
		text.Append($"func shaderInputName_(index Int32) const C.Char* @C(\"{this.shaderInputSymbol()}Name\")\n");
		text.Append($"impl {shaderValueType} as Ez.GPU.Shader\n{{\n");

		text.Append("\tfunc me.has(stage Ez.GPU.Stage) Bool\n\t{\n");
		for (int i = 0; i < ShaderStage.kinds.Length; ++i)
			text.Append($"\t\tif stage == Ez.GPU.Stage.{ShaderStage.kinds[i]} {{ return shaderCount_({i}, 4) != 0 }}\n");
		text.Append("\t\treturn false\n\t}\n");

		text.Append("\tfunc me.path(stage Ez.GPU.Stage) Text\n\t{\n");
		for (int i = 0; i < ShaderStage.kinds.Length; ++i)
			text.Append($"\t\tif stage == Ez.GPU.Stage.{ShaderStage.kinds[i]} {{ return \"{this.shownPath()}.{ShaderStage.kinds[i]}\" }}\n");
		text.Append("\t\treturn \"\"\n\t}\n");

		text.Append("\tfunc me.resources(stage Ez.GPU.Stage) Ez.GPU.Resources\n\t{\n");
		text.Append("\t\tvar index Int32 = 0\n");
		for (int i = 1; i < ShaderStage.kinds.Length; ++i)
			text.Append($"\t\tif stage == Ez.GPU.Stage.{ShaderStage.kinds[i]} {{ index = {i} }}\n");
		text.Append("\t\tvar found Ez.GPU.Resources\n");
		text.Append("\t\tfound.samplers = shaderCount_(index, 0)\n");
		text.Append("\t\tfound.uniformBuffers = shaderCount_(index, 1)\n");
		text.Append("\t\tfound.storageBuffers = shaderCount_(index, 2)\n");
		text.Append("\t\tfound.storageTextures = shaderCount_(index, 3)\n");
		text.Append("\t\tfound.writtenBuffers = shaderCount_(index, 5)\n");
		text.Append("\t\tfound.workGroup = shaderCount_(index, 6)\n");
		text.Append("\t\treturn found\n\t}\n");

		// The inputs of the vertex stage. Row -1 of the C function holds how many there are and the size of a vertex.
		text.Append("\tfunc me.vertexInputCount() Int32 { return shaderInput_(-1, 0) }\n");
		text.Append("\tfunc me.vertexSize() Int32 { return shaderInput_(-1, 1) }\n");
		text.Append("\tfunc me.vertexLayout() Int32 { return shaderInput_(-1, 2) }\n");
		text.Append("\tfunc me.vertexInputName(index Int32) out Text { return Text(shaderInputName_(index)) }\n");
		text.Append("\tfunc me.vertexInput(index Int32) Ez.GPU.VertexInput\n\t{\n");
		text.Append("\t\tvar found Ez.GPU.VertexInput\n");
		text.Append("\t\tfound.kind = Ez.GPU.NumberKind.decimal\n");
		text.Append("\t\tif index < 0 { return found }\n");
		text.Append("\t\tvar kind = shaderInput_(index, 0)\n");
		text.Append("\t\tif kind == 1 { found.kind = Ez.GPU.NumberKind.signed }\n");
		text.Append("\t\tif kind == 2 { found.kind = Ez.GPU.NumberKind.unsigned }\n");
		text.Append("\t\tif kind == 3 { found.kind = Ez.GPU.NumberKind.byteUnit }\n");
		text.Append("\t\tfound.count = shaderInput_(index, 1)\n");
		text.Append("\t\tfound.offset = shaderInput_(index, 2)\n");
		text.Append("\t\treturn found\n\t}\n}\n");

		moduleScope.injectTemplate(this.ownPackage!, this, this, $"<injected shader value of {this.nameToken.toText()}>", text.ToString());
	}

	// `Shaders.Unlit` written where a value is wanted: the module's record.
	internal static Node? tryShaderValue(Node node)
	{
		Name? tail = node as Name;
		if (node is DotOperator dot) tail = dot.nodeB as Name;
		if (tail == null || tail.define is not Module named) return null;
		if (named is not Module { isShader: true } shader)
			throw new Compiler.Error($"`{named.nameToken.toText()}` is a module, which is not a value. Only a shader module is handed to a parameter, one of the type `GPU.Shader`: {tail.token.toError()}");
		var module = new TypeName(shader.nameToken, null, null) { define = shader, isPrebound = true };
		return new Call(new DotOperator(Token.DotOperator, module, new Name(Token.Name(shaderValueName))), Token.OpenParameter, Token.CloseParameter, System.Array.Empty<Node>());
	}

	private FuncDefine? findOwnFunction(CodeScope moduleScope, Token name)
	{
		if (moduleScope.funcDefines == null) return null;
		foreach (var function in moduleScope.funcDefines)
		{
			if (function.keyToken.kind == Token.Kind.FuncKeyword && function.meToken == null && function.nameToken.isText(name)) return function;
		}
		return null;
	}

	// The trait is a kind of shader, and the module has every function it declares, as it declares it.
	private bool isTraitValidated;
	internal void validateTrait()
	{
		var trait = this.traitDefine;
		if (trait == null || this.isTraitValidated) return;
		this.isTraitValidated = true;

		// The one kind of module there is: a shader. A trait that says nothing about shaders has no meaning on a module yet.
		if (!trait.isShaderTrait())
			throw new Compiler.Error($"A module takes a trait under `GPU.Shader`, which makes it a shader. `{trait.nameToken.toText()}` is not one: {this.nameToken.toError()}");

		if (trait.definition is not CodeScope { funcDefines: not null } traitScope || this.definition is not CodeScope moduleScope) return;
		foreach (var declared in traitScope.funcDefines)
		{
			if (declared.nameToken.isGenerated() || declared.meToken != null) continue; // The compiler's own, and what a shader value offers.
			var own = this.findOwnFunction(moduleScope, declared.nameToken);
			if (own == null)
				throw new Compiler.Error($"`{this.nameToken.toText()}` takes `{trait.nameToken.toText()}`, which needs `func {TraitImpl.describe(declared)}` ({declared.nameToken.toError()}): {this.nameToken.toError()}");
			if (!TypeDefine.hasSameParameters(own, declared) || !TraitImpl.hasSameResult(own, declared))
				throw new Compiler.Error($"`{this.nameToken.toText()}` takes `{trait.nameToken.toText()}`, which has `func {TraitImpl.describe(declared)}` ({declared.nameToken.toError()}). The module writes it as `func {TraitImpl.describe(own)}`: {own.nameToken.toError()}");
		}
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		//Console.Write("  ");
		//Console.WriteLine(this.textPath());

		this.validateTrait();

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
		if (funcDefine.flagsOp != FlagsOp.None) return; // Written where it is called, as integer operations. See `Flags`.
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


	// The type of a value whose member this module reads or calls. The module needs the layout of the type and, for a
	// generic one, that specialization, also when no name of the type is written here: `for section = file.sections.each()`
	// with `section.keys.add(...)` names neither `Section` nor `List<Text>`.
	internal void addUsedValueType(TypeName? typeName)
	{
		if (typeName == null) return;
		var define = typeName.getTypeDefine();
		define = define?.getTypeDefine() ?? define;
		if (define == null || define is GenericDefine || define.isTrait()) return;
		if (define.definition is not CodeScope) return;
		var isSpecialized = typeName.genericArgs != null;
		if (isSpecialized && !typeName.hasConcreteGenericArgs()) return; // Inside a generic body: known at each specialization.
		if (!isSpecialized && define.isGeneric()) return;

		var usedType = this.addUsedTypeDefine(define);
		if (usedType != null && isSpecialized)
		{
			define.findOrAddGenerics(typeName);
			addUsedSpecialization(usedType, typeName, null);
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
					// C has no forward declaration of an enum, so one that is only pointed at (`Some<Stick>` holds a
					// `Stick[]`) is written out in this module as well.
					if (define != null && define.definition is EnumScope) this.addUsedTypeDefine(define, pending);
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
