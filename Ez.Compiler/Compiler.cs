namespace Ez;

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using static System.Net.Mime.MediaTypeNames;

public class Compiler
{
	private static readonly Queue<(TypeDefine owner, UsedGenerics arguments)> pendingSpecializations = new();
	internal static bool canRegisterSpecializations => stage is not (Stage.Build or Stage.Link or Stage.Run);

	internal static void registerSpecialization(TypeDefine owner, UsedGenerics arguments)
	{
		pendingSpecializations.Enqueue((owner, arguments));
	}

	internal static readonly Queue<(FuncDefine function, FuncDefine.ValueSpecialization arguments)> pendingFunctionSpecializations = new();

	private static bool usesType(Module module, TypeDefine type)
	{
		if (module.usedTypeDefines == null) return false;
		foreach (var used in module.usedTypeDefines)
		{
			if (used.define == type) return true;
		}
		return false;
	}

	private static void validateSpecializations()
	{
		while (pendingSpecializations.Count != 0 || pendingFunctionSpecializations.Count != 0)
		{
			while (pendingFunctionSpecializations.TryDequeue(out var function))
			{
				if (function.arguments.owner != null || function.function.ownDefine is not TypeDefine owner || !owner.isGeneric())
				{
					function.function.prepareSpecialization(function.arguments, function.arguments.owner);
				}
			}
			
			while (pendingSpecializations.TryDequeue(out var specialization))
			{
				specialization.owner.validateSpecialization(specialization.arguments);
			}
		}
	}

	public static Package[] packages = new Package[0];
	public static Package? mainPackage; // !
	public static Module? mainModule; // !
	public static Package? ezPackage; // !
	public static Module? ezModule; // !
	internal static Module? ramModule;
	public static Module? cModule; // !

	private static string workingPath = "";
	private static string workingCachePath = "";
	private static string workingBuildPath = "";

	internal static TypeDefine? cType_Void;
	internal static TypeDefine? cType_Char;
	internal static TypeDefine? cType_Size;

	internal static TypeDefine? ezType_Bool;
	internal static TypeDefine? ezType_Unit;
	internal static TypeDefine? ezType_Count;

	internal static TypeDefine? ezType_Byte;
	internal static TypeDefine? ezType_Index;

	internal static TypeDefine? ezType_Int;
	internal static TypeDefine? ezType_Int8;
	internal static TypeDefine? ezType_Int16;
	internal static TypeDefine? ezType_Int32;
	internal static TypeDefine? ezType_Int64;

	internal static TypeDefine? ezType_UInt;
	internal static TypeDefine? ezType_UInt8;
	internal static TypeDefine? ezType_UInt16;
	internal static TypeDefine? ezType_UInt32;
	internal static TypeDefine? ezType_UInt64;

	internal static TypeDefine? ezType_Num;
	internal static TypeDefine? ezType_Num32;
	internal static TypeDefine? ezType_Num64;

	internal static TypeDefine? ezType_Integer;
	internal static TypeDefine? ezType_Number;

	internal static TypeDefine? ezType_Char;
	//internal static TypeDefine? ezType_Rune;
	internal static TypeDefine? ezType_Text;

	internal static TypeDefine? ezType_Memory;
	internal static TypeDefine? ezType_Object;
	internal static TypeDefine? ezType_Entity;
	internal static TypeDefine? ezType_Error;
	internal static TypeDefine? ezTrait_Object; // The trait every `object` implements.
	internal static TypeDefine? ezTrait_Entity; // The trait every `entity` implements.
	internal static TypeDefine? ezTrait_Equal; // `==`: what generic code asks of a type it compares.


	private static readonly Token ezToken_uintPtr = Token.Name("UIntPtr");

	// ---

	internal static TypeDefine[] entityDefines = [];
	internal static bool usesModes; // A host of the program has a mode: the runtime keeps the list of held moves.
	internal static bool usesThreads; // `Ez.Threads` is part of the program: the runtime keeps its state for each thread.
	internal static readonly List<Module> shaderModules = new(); // Every module that takes a trait under `GPU.Shader`.

	// `Ez.GPU.Shader`: the trait that makes a module a shader, and the base of every kind of shader.
	internal static bool isShaderRoot(TypeDefine type)
	{
		var home = type.ownModule;
		return type.isTrait() && type.nameToken.isText("Shader") && home != null && home.nameToken.isText("GPU") && home.ownModule == ezModule;
	}

	// ---

	public enum Language { C, Ez }

	// ---

	// The last line of an error that names a term: `GUIDE: ez guide take`. Written at the end of the message,
	// as in `new Error($"...{token.toError()}" + guide("take"))`. `ez guide -check` reads these calls from the
	// source and reports a word that is no term of `Ez.Design/Terminology`.
	internal const string guideMark = "\nGUIDE: ez guide ";

	public static string guide(string term)
	{
		return guideMark + term;
	}

	// A sentence added to an error raised while it is set: what the compiler was working on.
	[System.ThreadStatic] internal static string? errorContext;

	public class Error : Exception
	{
		public Error(string message) : base($"\n--- ---------- ---\nERROR in {stageString()}\n{withoutGuide(message)}{(errorContext != null ? "\n" + errorContext : "")}{guideLine(message)}\n--- ---------- ---")
		{
			// Where the error is: the token its message named last, which is the one a message ends with.
			this.place = Token.lastShown;
			Token.lastShown = null;
		}

		// The token the error is about, when its message named one. For an error given as data (`NameIndex`).
		public readonly Token? place;

		// The guide line of a message is printed last, after the context.
		private static string withoutGuide(string message)
		{
			var at = message.IndexOf(guideMark, StringComparison.Ordinal);
			if (at < 0) return message;
			return message.Substring(0, at);
		}

		private static string guideLine(string message)
		{
			var at = message.IndexOf(guideMark, StringComparison.Ordinal);
			if (at < 0) return "";
			return message.Substring(at);
		}

		private static string stageString()
		{
			switch (stage)
			{
				case Stage.Load: return "[LOAD]";
				case Stage.Parse: return "[PARSE]";
				case Stage.Resolve: return "[RESOLVE]";
				case Stage.Build: return "[BUILD]";
				case Stage.Link: return "[LINK]";
				case Stage.Run: return "[RUN]";
				default: return stage.ToString();
			}
		}
	}

	private enum Stage { Load, Parse, Inject, Resolve, Build, Link, Run }
	private static Stage stage;

	// ---

	public static Module? findPackageModule(Token nameToken)
	{
		foreach (var package in packages)
		{
			if (package.definition is CodeScope scope && scope.modules != null)
			{
				foreach (var module in scope.modules)
				{
					if (module.nameToken.isText(nameToken)) return module;
				}
			}
		}
		return null;
	}

	// ---

	//public static void compile()
	//{
	//	parse();
	//	resolve();
	//}

	// ---

	public static void setDirectory(string path)
	{
		workingPath = path;
	}

	// Each entry module has its own folder in the cache, so the programs of one folder do not overwrite each other.
	// It holds `build.ini` and one folder per backend.
	private static string entryCachePath()
	{
		return Path.Combine(workingCachePath, mainModule!.textPath());
	}

	private static string setupLanguageCachePath(Language language)
	{
		var entryPath = entryCachePath();
		string cachePath;
		switch (language)
		{
			case Language.C: cachePath = Builder_C.setupPaths(entryPath); break;
			case Language.Ez: cachePath = Builder_Ez.setupPaths(entryPath); break;
			default: throw new Exception($"Failed to build: Invalid language - ${language.ToString()}");
		}
		return cachePath;
	}

	private static string executableBuildPath()
	{
		var mainModuleName = mainModule!.nameToken.toText();

		// `ProgramName` in `[Ez]` of the entry module's `.ini` names the file, in place of the module.
		if (mainModule.configFiles != null)
		{
			foreach (var config in mainModule.configFiles)
			{
				var configuredName = config.getValue("Ez", "ProgramName");
				if (string.IsNullOrWhiteSpace(configuredName)) continue;
				configuredName = configuredName.Trim();
				if (configuredName.IndexOfAny(['/', '\\', ':', '"', '<', '>', '|', '?', '*']) >= 0 || configuredName.StartsWith('.') || configuredName.EndsWith('.'))
					throw new Error($"`ProgramName` is the name of a file, without a folder: '{configuredName}'" + guide("configuration"));
				mainModuleName = configuredName;
			}
		}
		mainModuleName += Target.executableSuffix();

		return Path.Combine(workingBuildPath, mainModuleName);
	}

	// ---

	// Registers a package folder. Its modules are loaded by `parse`, when something can name them.
	// `dependent` is the package whose `.ini` named this one.
	public static Package addPackage(string path, Package? dependent = null)
	{
		return ModuleLoader.registerPackage(path, dependent);
	}

	public static void setupLibraryPackage(Package package)
	{
		ezPackage = package;
		ezModule = package.findModule(Token.source_Ez.text);
		ramModule = ezModule.findModule(Token.source_Ez_RAM.text);
		cModule = package.findModule(Token.source_C.text);

		if (ezModule == null) throw new Error("Failed to find Ez module.");
		if (ezModule == null) throw new Error("Failed to find C module.");

		// Ez types.
		ezType_Bool = ezModule.findTypeDefine(Token.source_Ez_Bool.text);
		ezType_Unit = ezModule.findTypeDefine(Token.source_Ez_Unit.text);
		ezType_Count = ezModule.findTypeDefine(Token.source_Ez_Count.text);

		ezType_Byte = ezModule.findTypeDefine(Token.source_Ez_Byte.text);
		ezType_Index = ezModule.findTypeDefine(Token.source_Ez_Index.text);

		ezType_Int = ezModule.findTypeDefine(Token.source_Ez_Int.text);
		ezType_Int8 = ezModule.findTypeDefine(Token.source_Ez_Int8.text);
		ezType_Int16 = ezModule.findTypeDefine(Token.source_Ez_Int16.text);
		ezType_Int32 = ezModule.findTypeDefine(Token.source_Ez_Int32.text);
		ezType_Int64 = ezModule.findTypeDefine(Token.source_Ez_Int64.text);

		ezType_UInt = ezModule.findTypeDefine(Token.source_Ez_UInt.text);
		ezType_UInt8 = ezModule.findTypeDefine(Token.source_Ez_UInt8.text);
		ezType_UInt16 = ezModule.findTypeDefine(Token.source_Ez_UInt16.text);
		ezType_UInt32 = ezModule.findTypeDefine(Token.source_Ez_UInt32.text);
		ezType_UInt64 = ezModule.findTypeDefine(Token.source_Ez_UInt64.text);

		ezType_Num = ezModule.findTypeDefine(Token.source_Ez_Num.text);
		ezType_Num32 = ezModule.findTypeDefine(Token.source_Ez_Num32.text);
		ezType_Num64 = ezModule.findTypeDefine(Token.source_Ez_Num64.text);

		ezType_Integer = ezModule.findTypeDefine(Token.source_Ez_Integer.text);
		ezType_Number = ezModule.findTypeDefine(Token.source_Ez_Number.text);

		ezType_Char = ezModule.findTypeDefine(Token.source_Ez_Char.text);
		ezType_Text = ezModule.findTypeDefine(Token.source_Ez_Text.text);

		ezType_Memory = ezModule.findTypeDefine(Token.source_Ez_Memory.text);
		ezType_Object = ezModule.findTypeDefine(Token.source_Ez_Object.text);
		ezType_Entity = ezModule.findTypeDefine(Token.source_Ez_Entity.text);
		ezType_Error = ezModule.findTypeDefine(Token.source_Ez_Error.text);
		ezTrait_Object = ezModule.findTypeDefine(Token.source_Ez_ObjectTrait.text);
		ezTrait_Entity = ezModule.findTypeDefine(Token.source_Ez_EntityTrait.text);
		ezTrait_Equal = ezModule.findTypeDefine(Token.source_Ez_EqualTrait.text);

		// C types.
		cType_Void = cModule.findTypeDefine(Token.source_C_Void.text);
		cType_Char = cModule.findTypeDefine(Token.source_C_Char.text);
		cType_Size = cModule.findTypeDefine(Token.source_C_Size.text);
	}

	public static void setupMainPackage(Package package, string? mainName = null, string? buildDirectory = null, string? cacheDirectory = null)
	{
		mainPackage = package;
		mainModule = null;
		if (mainName != null) mainModule = package.findModule(mainName) ?? throw new Error($"Module '{mainName}' was not found.");
		else if (package.definition is CodeScope scope && scope.modules != null)
		{
			foreach (var module in scope.modules)
			{
				if (module.entryPoint == null) continue;
				if (mainModule != null)
					throw new Error($"Multiple entry modules ({mainModule.textPath()}, {module.textPath()}); specify a module name.");
				mainModule = module;
			}
		}

		if (mainModule == null) throw new Error("No top-level module declares an `init main()` entry point." + Compiler.guide("entryPoint"));
		if (mainModule.entryPoint == null) throw new Error($"Module '{mainModule.textPath()}' has no `init main()` entry point." + Compiler.guide("entryPoint"));
		
		resolveOutputPaths(mainModule.configFiles, buildDirectory, cacheDirectory, out var buildPath, out var cachePath);

		workingBuildPath = buildPath;
		workingCachePath = cachePath;
	}

	// Where the executable and the cache go, from the `.ini` files of the entry module and the command line.
	// The executable goes to a local `bin` folder and the cache sits inside the build folder, unless told otherwise.
	private static void resolveOutputPaths(ConfigFile[]? configs, string? buildDirectory, string? cacheDirectory, out string buildPath, out string cachePath)
	{
		string? configuredBuildPath = null;
		string? configuredCachePath = null;

		if (configs != null)
		{
			foreach (var config in configs)
			{
				var configuredBuild = config.getValue("Ez", "BuildPath");
				if (buildDirectory == null && !string.IsNullOrWhiteSpace(configuredBuild))
				{
					configuredBuildPath = config.resolvePath(configuredBuild);
				}

				var configuredCache = config.getValue("Ez", "CachePath");
				if (cacheDirectory == null && !string.IsNullOrWhiteSpace(configuredCache))
				{
					configuredCachePath = config.resolvePath(configuredCache);
				}
			}
		}

		if (buildDirectory != null) configuredBuildPath = Path.GetFullPath(buildDirectory, workingPath);
		if (configuredBuildPath == null) configuredBuildPath = Path.Combine(workingPath, ModuleLoader.defaultBuildName);

		if (cacheDirectory != null) configuredCachePath = Path.GetFullPath(cacheDirectory, workingPath);
		if (configuredCachePath == null) configuredCachePath = Path.Combine(configuredBuildPath, ModuleLoader.defaultCacheName);

		buildPath = configuredBuildPath;
		cachePath = configuredCachePath;
	}

	// The module tree is in the cache, and the entry module's `.ini` can move the cache.
	private static string moduleTreePath(ConfigFile[]? configs, string? buildDirectory, string? cacheDirectory)
	{
		resolveOutputPaths(configs, buildDirectory, cacheDirectory, out _, out var cachePath);
		return Path.Combine(cachePath, ModuleTree.fileName);
	}

	// Writes the module tree (`tree.ini`) to the cache, if it changed.
	public static void saveModuleTree()
	{
		ModuleLoader.saveTree(Path.Combine(workingCachePath, ModuleTree.fileName));
	}

	// The library modules the compiler itself names: in the code it injects, and in `setupLibraryPackage`.
	private static readonly string[][] libraryRoots = [["Ez"], ["Ez", "RAM"], ["C"], ["C", "Lib"], ["C", "Math"]];

	// Loads and parses the modules of the program.
	// By default these are the modules the entry module can reach: the entry module and the library roots,
	// then every module that a word in a loaded module can name. With `reparse`, every module of every package.
	// Returns the name of the entry module when it was chosen here, which is when none was given.
	public static string? parse(Package libraryPackage, Package programPackage, string? mainName, bool reparse, string? buildDirectory = null, string? cacheDirectory = null)
	{
		stage = Stage.Parse;

		Console.WriteLine("╟───────────┐");
		Console.WriteLine("║ .PARSING: │");
		Console.WriteLine("║ ┌─────────┘");

		ModuleLoader.loadAll = reparse;
		if (reparse)
		{
			// Every file is parsed, so the module tree is made anew.
			ModuleTree.clear();
			foreach (var root in libraryRoots)
			{
				ModuleLoader.loadPath(libraryPackage, root);
			}
			ModuleLoader.loadEverything();
			return mainName;
		}

		// The module tree says which top-level module declares the entry point, when its files are unchanged.
		if (mainName == null)
		{
			ModuleTree.load(moduleTreePath(null, buildDirectory, cacheDirectory));
			mainName = ModuleLoader.findEntryName(programPackage);
		}
		ModuleTree.load(moduleTreePath(ModuleLoader.readConfigs(programPackage, mainName), buildDirectory, cacheDirectory));

		foreach (var root in libraryRoots)
		{
			ModuleLoader.loadPath(libraryPackage, root);
		}
		string[] mainPath = [mainName];
		if (ModuleLoader.loadPath(programPackage, mainPath) == null) throw new Error($"Module '{mainName}' was not found.");
		ModuleLoader.loadPending();
		return mainName;
	}

	// As `parse` with `reparse`, for the commands that look a program up: nothing is printed, and a module that
	// does not parse is added to `problems` while the others are still loaded.
	internal static void parseReadable(Package libraryPackage, System.Collections.Generic.List<Error> problems)
	{
		stage = Stage.Parse;
		ModuleLoader.loadAll = true;
		ModuleTree.clear();
		foreach (var root in libraryRoots)
		{
			ModuleLoader.loadPath(libraryPackage, root);
		}
		ModuleLoader.loadEverythingReadable(problems);
	}

	// ---

	//public static void resolve()
	//{
	//	stage = Stage.Resolve;

	//	resolveStructure();
	//	resolveStatements();
		
	//	//Console.WriteLine("---");
	//}

	public static FuncDefine findMainFunc()
	{
		return mainModule?.entryPoint ?? throw new Error("No selected module entry point.");
	}

	public static void injectAllSetup()
	{
		stage = Stage.Inject;

		AllAction.injectAllSetup();
	}

	public static void injectPreResolve()
	{
		stage = Stage.Inject;

		RamLayout.inject(ramModule!);

		// Each generic module named with arguments becomes a module, before anything is attached or resolved.
		ModuleBinding.bindWritten();
		ModuleBinding.takeUnattached();

		TraitImpl.begin();
		foreach (var package in packages)
		{
			if (package.definition is CodeScope scope)
			{
				Module.attachTraits(scope);
				ImplBlock.attachAll(scope);
			}
		}
		ImplBlock.attachInTypes();

		// An `impl` or a default body read just now can name one more, which has `impl` blocks of its own.
		while (ModuleBinding.bindWritten())
		{
			foreach (var module in ModuleBinding.takeUnattached())
			{
				if (module.definition is CodeScope scope)
				{
					Module.attachTraits(scope);
					ImplBlock.attachAll(scope);
				}
			}
			ImplBlock.attachInTypes();
		}
		ImplBlock.attachPendingNodes(true);
		StepPoint.fillAll();

		foreach (var package in packages)
		{
			if (package.definition is not CodeScope packageScope)
			{
				throw new Error($"Failed to inject: scope is not Scope - {package.nameToken.toError()}");
			}

			package.injectPreResolve(package, packageScope, null);
		}
	}

	public static void injectPostResolve()
	{
		stage = Stage.Inject;

		foreach (var package in packages)
		{
			if (package.definition is CodeScope hostScope) TypeDefine.registerAspectHosts(hostScope);
		}

		foreach (var package in packages)
		{
			if (package.definition is not CodeScope packageScope)
			{
				throw new Error($"Failed to inject: scope is not Scope - {package.nameToken.toError()}");
			}

			package.injectPostResolve(package, packageScope, null);
		}
	}

	public static void resolveStructure()
	{
		stage = Stage.Resolve;

		ModuleBinding.validate();

		foreach (var package in packages)
		{
			if (package.definition is not CodeScope packageScope)
			{
				throw new Error($"Failed to resolve Package structure: scope is not Scope - {package.nameToken.toError()}");
			}

			package.resolveStructure(package, packageScope, null);
		}
	}

	public static void resolveStatements()
	{
		stage = Stage.Resolve;

		// A shader module is checked against the kind of shader it takes before any body is read,
		// so a function it lacks is reported as that, and not as a name a default body cannot find.
		foreach (var shader in shaderModules) shader.validateTrait();

		Call.ownerResults.Clear();
		TakeAction.beginFunctionFlow();
		MutationAnalysis.begin();
		ElementBorrowAnalysis.begin();
		AccessAnalysis.begin();
		EffectAnalysis.begin();
		ThreadAnalysis.begin();

		foreach (var package in packages)
		{
			if (package.definition is not CodeScope packageScope)
			{
				throw new Error($"Failed to resolve Package statements: scope is not Scope - {package.nameToken.toError()}");
			}

			package.resolveStatements(package, packageScope, null, null);
		}

		Call.validateOwnerResults();
		validateSpecializations();
		
		if (mainModule != null)
		{
			foreach (var plan in selectBuildModules(mainModule))
			{
				foreach (var module in plan.modules)
				{
					if (module.definition is CodeScope scope)
					{
						prepareExitRoots(module, scope);
					}
				}
			}
			Needs.validateVariables();

			foreach (var package in packages)
			{
				resolveExitFinalizers(package);
			}

			foreach (var plan in selectBuildModules(mainModule))
			{
				foreach (var module in plan.modules) module.addSpecializedMemberTypes();
			}
		}
		
		validateSpecializations();
		
		EffectAnalysis.resolve();
		AllLoopAnalysis.resolve(EffectAnalysis.registered());
		ThreadAnalysis.resolve(EffectAnalysis.registered());
		ThreadAnalysis.validateInline();
		TraitImpl.finish();
		TakeAction.finishFunctionFlow();
		MutationAnalysis.resolve();
		ThreadAnalysis.finish();
		ElementBorrowAnalysis.resolve();
	}

	private static void prepareExitRoots(Module module, CodeScope scope)
	{
		if (scope.varDefines != null)
		{
			foreach (var variable in scope.varDefines)
			{
				if (variable.ownModule != module ||
					!variable.isGlobal() ||
					variable.isDef() ||
					variable.isRef() ||
					variable.hasAttribute<CAttribute>()) continue;
				
				var type = variable.getTypeName();
				if (type == null || type.isWeak() || type.hasPointerMarks()) continue;
				
				var owner = type.getTypeDefine()?.getTypeDefine();
				if (owner != null && !owner.isEntity() && !owner.isAspect()) Needs.addVariable(variable, owner.prepareExitFinalizer() != null);
				// Aspect globals are the entities' backing arrays; each entity finalizes its own aspects.
				if (owner == null || owner.isEntity() || owner.isAspect() || owner.prepareExitFinalizer() is not FuncDefine exit) continue;
				
				module.addUsedFuncDefine(exit);
				
				if (exit.ownModule != module) exit.isUsedByOtherModules = true;
				
				module.exitGlobals.Add(variable);
				module.exitLevels.Add(Needs.level(type));
			}
		}
		
		if (scope.typeDefines != null)
		{
			foreach (var type in scope.typeDefines)
			{
				if (type.isEntity() && type != ezType_Entity && type.prepareExitFinalizer() != null)
					module.exitEntities.Add(type);

				Needs.validateFields(type);
				if (type.definition is CodeScope body) prepareExitRoots(module, body);
			}
		}
		
		if (scope.nodes == null) return;
		
		foreach (var node in scope.nodes)
		{
			if (node is ImplBlock block)
			{
				foreach (var member in block.members)
				{
					if (member is VarDefine variable)
					{
						prepareExitRoots(module, new CodeScope { varDefines = [variable], nodes = [] });
					}
				}
			}
		}
	}

	private static void resolveExitFinalizers(KeyDefine owner)
	{
		if (owner.definition is not CodeScope scope) return;
		
		if (owner is TypeDefine { exitFinalizer: not null } type)
		{
			var exit = type.exitFinalizer;
			exit.resolveStructure(type.ownModule, scope, null);
			exit.resolveStatements(type.ownModule, scope, null, null);
		}
		
		if (scope.typeDefines != null)
		{
			foreach (var child in scope.typeDefines)
			{
				resolveExitFinalizers(child);
			}
		}
		
		if (scope.modules != null)
		{
			foreach (var module in scope.modules)
			{
				resolveExitFinalizers(module);
			}
		}
	}

	// ---

	public static void build(
		Language language,
		CStandard cstd,
		BuildMode mode,
		bool writeFiles,
		bool buildFiles,
		bool useParallel,
		bool rebuild = false,
		FixedAllocator allocator = FixedAllocator.Ez,
		CCompiler compiler = CCompiler.GCC)
	{
		stage = Stage.Build;
		Target.validate();
		
		string? runtimePath = null;
		if (language == Language.C && buildFiles)
		{
			var directory = Environment.GetEnvironmentVariable("EZLIBC");
			if (string.IsNullOrWhiteSpace(directory) || !File.Exists(Path.Combine(directory, "Ez.h")))
				throw new Error("Set EZLIBC to the directory containing the Ez C runtime header (Ez.h).");

			runtimePath = Path.GetFullPath(directory);
		}

		if (mainModule == null)
		{
			throw new Error("MainModule is null.");
		}

		if (language == Language.C && cstd == CStandard.Default && mainModule.configFiles != null)
		{
			foreach (var config in mainModule.configFiles)
			{
				var standard = config.getValue("C", "Standard");
				switch (standard?.Trim().ToUpperInvariant())
				{
					case null:
					case "": break;
					case "C90": cstd = CStandard.C90; break;
					case "C99": cstd = CStandard.C99; break;
					case "C11": cstd = CStandard.C11; break;
					case "C17": cstd = CStandard.C17; break;
					case "C23": cstd = CStandard.C23; break;
					default: throw new Error($"Invalid [C] Standard '{standard}'. Expected C90, C99, C11, C17, or C23.");
				}
			}
		}

		Builder_C_CC.inlineLimit = Builder_C_CC.fast ? Builder_C_CC.fastInlineLimit : 0;
		if (language == Language.C && mainModule.configFiles != null)
		{
			foreach (var config in mainModule.configFiles)
			{
				var limit = config.getValue("C", "InlineLimit")?.Trim();
				if (string.IsNullOrEmpty(limit)) continue;
				if (!int.TryParse(limit, out var limitValue) || limitValue < 1)
					throw new Error($"Invalid [C] InlineLimit '{limit}'. Expected a whole number above 0.");
				Builder_C_CC.inlineLimit = limitValue;
			}
		}

		// A shader is checked as it is written, so it is written even when nothing is kept (`ez check`).
		foreach (var shader in shaderModules)
		{
			new Builder_C("", shader, Builder.Mode.Shader);
		}

		if (!writeFiles && !buildFiles)
		{
			//Console.WriteLine();
			Console.WriteLine("║ │ BUILD - SKIPPED");
			return;
		}

		Console.WriteLine( "╟────────────╖");
		Console.WriteLine($"║ .BUILDING: ╠─> {language}");
		Console.WriteLine( "║ ╔══════════╝");

		// Create build plans.
		var buildPlans = selectBuildModules(mainModule);
		orderExitModules(buildPlans);

		// Setup cache directory path for language.
		var cachePath = setupLanguageCachePath(language); // TODO: Handle per-module in the future.
		var buildPlan = language == Language.C && buildFiles ? new BuildPlan(entryCachePath(), language.ToString(), rebuild) : null;

		// Setup multi-threading options.
		var maxThreads = Environment.ProcessorCount;
		var parallelOptions = new ParallelOptions { MaxDegreeOfParallelism = maxThreads };

		// Gather all modules in a flat list.
		var buildModules = new List<Module>();
		var linkedModules = new List<Module>();
		foreach (var plan in buildPlans)
		{
			// Sort used types before emitting each module.
			foreach (var module in plan.modules)
			{
				//module.sortUsed_Quick();
				//module.sortUsed_Insertion();
				module.sortUsed_Bubble();
			}

			if (writeFiles)
			{
				if (useParallel)
				{
					Parallel.ForEach(
						plan.modules, parallelOptions,
						m => writeModule(language, cachePath, m)
					);
				}
				else
				{
					foreach (var module in plan.modules)
					{
						writeModule(language, cachePath, module);
					}
				}
			}
			buildModules.AddRange(plan.modules);
			linkedModules.AddRange(plan.linkedModules);
		}

		ShaderCompiler.writeStages(shaderModules, Path.Combine(entryCachePath(), "GLSL"), Path.Combine(workingBuildPath, "Shaders", "SPIRV"), buildFiles, rebuild);

		if (buildFiles)
		{
			if (buildPlan == null) throw new Error($"Cannot compile output for '{language}'.");

			//Console.WriteLine();
			var timer = Stopwatch.StartNew();

			foreach (var module in buildModules)
			{
				if (module.definition is CodeScope scope && isModuleBuildable(scope))
				{
					buildPlan.modules.Add(
						Builder_C_CC.planModule(cachePath, module, cstd, mode, runtimePath!, allocator, compiler, buildPlan)
					);
				}
			}

			if (useParallel)
			{
				Parallel.ForEach(
					buildPlan.modules, parallelOptions,
					m => Builder_C_CC.buildModuleLibrary(m, compiler)
				);
			}
			else
			{
				foreach (var m in buildPlan.modules)
				{
					Builder_C_CC.buildModuleLibrary(m, compiler);
				}
			}
			
			reportBuildTime("╟ #", "Building objects.", timer);

			try
			{
				foreach (var module in buildPlan.modules)
				{
					if (module.failure != null)
						System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(module.failure);
				}

				//Console.WriteLine();
				timer.Restart();

				linkModules(language, cachePath, buildModules, linkedModules, cstd, mode, compiler, buildPlan);
				
				reportBuildTime("╙ #", "Linking executable.", timer);
			}
			finally
			{
				buildPlan.save();
			}
		}
	}

	private static void reportBuildTime(string step, string section, Stopwatch timer)
	{
		Console.WriteLine(FormattableString.Invariant($"║ {step} {timer.Elapsed.TotalSeconds:F3}s - {section}"));
	}

	private struct PackageBuildModules
	{
		public Package package;
		public List<Module> modules;
		public List<Module> linkedModules; // `modules`, and the modules that only declare C the program uses.
	}

	private static List<PackageBuildModules> selectBuildModules(Module entryModule)
	{
		var selected = new HashSet<Module> { entryModule };
		var declaring = new HashSet<Module>(); // Owners of the `@C` declarations in use: nothing to compile, but they say what to link.
		var pending = new Queue<Module>();
		pending.Enqueue(entryModule);

		void addDependency(AttributedNode definition)
		{
			if (definition.ownModule is Module owner)
			{
				if (definition.hasAttribute<CAttribute>()) declaring.Add(owner);
				else if (selected.Add(owner)) pending.Enqueue(owner);
			}
		}

		while (pending.TryDequeue(out var module))
		{
			if (module.usedVarDefines != null)
			{
				foreach (var variable in module.usedVarDefines)
				{
					addDependency(variable);
				}
			}

			if (module.usedFuncDefines != null)
			{
				var iteratorHelpers = new List<FuncDefine>();
				foreach (var function in module.usedFuncDefines)
				{
					addDependency(function);
					if (function.keyToken.kind == Token.Kind.IterKeyword && function.ownModule is Module iteratorModule && iteratorModule != module)
					{
						// An expanded body can reference helpers that were resolved in its source module.
						if (iteratorModule.usedFuncDefines != null)
							foreach (var helper in iteratorModule.usedFuncDefines)
							{
								if (helper.keyToken.kind == Token.Kind.IterKeyword) continue;
								// An expanded body never calls `_kill` itself, and declaring it needs the owner's struct.
								if (helper.nameToken.isText(TypeDefine._kill_NameToken)) continue;
								// A member of a type this module never names cannot be reached from the expanded body,
								// and declaring it would need that type's struct (every specialization of it, when generic).
								if (helper.ownDefine is TypeDefine helperOwner && !usesType(module, helperOwner)) continue;
								helper.isUsedByOtherModules = true;
								iteratorHelpers.Add(helper);
							}
					}
				}

				foreach (var helper in iteratorHelpers)
				{
					// Passing a compiler-written `init()` along is not a use of it.
					module.addUsedFuncDefine(helper, helper.isInjectedInit && !helper.isInjectedInitUsed);
				}
			}
		}

		// Preserve package and declaration order independently of dependency discovery.
		var buildPlan = new List<PackageBuildModules>();
		foreach (var package in packages)
		{
			var modules = new List<Module>();
			var linkedModules = new List<Module>();
			collectSelectedModules(package, modules, linkedModules);

			if (linkedModules.Count != 0)
			{
				buildPlan.Add(new PackageBuildModules {
					package = package,
					modules = modules,
					linkedModules = linkedModules
				});
			}
		}
		ThreadAnalysis.validateProgram();
		return buildPlan;

		void collectSelectedModules(Module module, List<Module> modules, List<Module> linkedModules)
		{
			if (module.definition is not CodeScope scope) return;
			
			if (selected.Contains(module))
			{
				modules.Add(module);
				if (module.textPath() == "Ez.Threads") usesThreads = true;
			}
			if (selected.Contains(module) || declaring.Contains(module))
			{
				linkedModules.Add(module);
			}

			if (scope.modules != null)
			{
				foreach (var child in scope.modules)
				{
					collectSelectedModules(child, modules, linkedModules);
				}
			}
		}
	}

	private static bool isModuleBuildable(CodeScope moduleScope)
	{
		// NOTE: Only write module if it has MORE than ZERO nodes.
		// NOTE: Only write module if it has MORE than just interenal modules (which will be output to their own files).
		return moduleScope.nodes.Length > 0 && (
			moduleScope.modules == null ?
				(moduleScope.nodes.Length != 0) :
				(moduleScope.nodes.Length != moduleScope.modules.Length)
		);
	}

	private static void writeModule(Language language, string cachePath, Module module)
	{
		var moduleScope = module.definition as CodeScope;
		if (moduleScope == null) return;

		if (isModuleBuildable(moduleScope))
		{
			switch (language)
			{
				case Language.C: new Builder_C(cachePath, module); break;
				case Language.Ez: new Builder_Ez(cachePath, module); break;
				default: throw new Error($"Failed to write module `{module.nameToken.toError()}`: Invalid language option '{language.ToString()}'");
			}
		}
	}

	private static void linkModules(Language language, string cachePath, List<Module> modules, List<Module> linkedModules, CStandard cstd, BuildMode mode, CCompiler compiler, BuildPlan buildPlan)
	{
		stage = Stage.Link;

		if (mainModule == null)
		{
			throw new Error("Failed to link: No main module.");
		}

		Directory.CreateDirectory(workingBuildPath);
		var buildPath = executableBuildPath();

		var linkModules = new List<Module>();
		foreach (var module in modules)
		{
			var moduleScope = module.definition as CodeScope;
			if (moduleScope == null) continue;
			
			if (isModuleBuildable(moduleScope)) linkModules.Add(module);
		}

		switch (language)
		{
			case Language.C: Builder_C_CC.linkModulesToExecutable(cachePath, buildPath, linkModules, linkedModules, cstd, mode, compiler, buildPlan); break;
			default: throw new Error($"Failed to link executable: Invalid language option '{language.ToString()}'");
		}

		// A module names the files it needs beside the program, such as the DLL of a library it links.
		foreach (var module in linkModules)
		{
			if (module.configFiles == null) continue;
			foreach (var config in module.configFiles)
			{
				var runtimeFiles = config.getValueList("C", "RuntimeFiles");
				if (runtimeFiles == null) continue;
				foreach (var runtimeFile in runtimeFiles)
				{
					var sourcePath = config.resolvePath(runtimeFile);
					var destinationPath = Path.Combine(workingBuildPath, Path.GetFileName(sourcePath));
					var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
					if (string.Equals(sourcePath, destinationPath, comparison)) continue;

					// A copy that is already in place is left alone, so a build that changes nothing writes nothing.
					var sourceInfo = new FileInfo(sourcePath);
					var destinationInfo = new FileInfo(destinationPath);
					if (destinationInfo.Exists && sourceInfo.Exists &&
						destinationInfo.Length == sourceInfo.Length &&
						destinationInfo.LastWriteTimeUtc == sourceInfo.LastWriteTimeUtc) continue;

					File.Copy(sourcePath, destinationPath, overwrite: true);
					File.SetLastWriteTimeUtc(destinationPath, sourceInfo.LastWriteTimeUtc);
				}
			}
		}
	}

	// ---

	public static int run(bool testProgram = false)
	{
		try
		{
			using (var process = new Process())
			{
				// Get program path.
				var buildPath = executableBuildPath();

				Console.WriteLine("┌─────────────────────┐");
				Console.WriteLine("│    .. RUNNING ..    │");
				Console.WriteLine("┴─────────────────────┘");

				// Set process info.
				process.StartInfo = new ProcessStartInfo
				{
					FileName = buildPath,
					WorkingDirectory = workingPath,
					Arguments = "",
					UseShellExecute = false,
					RedirectStandardError = testProgram,
					CreateNoWindow = testProgram
				};

				process.Start();
				var errors = testProgram ? process.StandardError.ReadToEnd() : "";
				process.WaitForExit();

				if (errors.Length != 0) Console.Error.Write(errors);
				// A program that crashes as it closes prints nothing itself, so `run` says it too.
				if (process.ExitCode != 0)
				{
					Console.Error.WriteLine($"Program exited with non-zero code: {process.ExitCode}{exitCodeNote(process.ExitCode)}");
				}

				if (testProgram && process.ExitCode == 0 && errors.Length != 0)
				{
					return 1;
				}

				Console.WriteLine("┬─────────────────────┐");
				return process.ExitCode;
			}
		}
		catch (Exception ex)
		{
			throw new Error($"Failed to Run build: {ex.Message}");
		}
	}

	// ---

	// The modules whose variables and entities are destroyed when the program ends, in the order they are
	// registered. The last one registered is destroyed first, and a module is destroyed before the modules it
	// uses: its values may hold what those made. So a module is listed after every module it uses.
	// Modules that use each other, as a module made from a generic one and the module that gave it its types,
	// keep the order of the build between them, and so does everything else this rule does not order.
	private static void orderExitModules(List<PackageBuildModules> buildPlans)
	{
		var units = exitUnits(buildPlans);
		var reach = new Dictionary<Module, List<Module>>();
		foreach (var unit in units) reach[unit] = usedExitUnits(unit, units);

		var ordered = new List<Module>();
		while (ordered.Count < units.Count)
		{
			Module? next = null;
			foreach (var unit in units)
			{
				if (ordered.Contains(unit)) continue;

				// Ready when every module it uses, and that does not use it back, is listed.
				var isReady = true;
				foreach (var used in reach[unit])
				{
					if (!ordered.Contains(used) && !reach[used].Contains(unit)) isReady = false;
				}
				if (isReady) { next = unit;  break; }
			}
			if (next == null) throw new Error("Failed to order the modules for the end of the program.");
			ordered.Add(next);
		}

		mainModule!.exitModules.Clear();
		foreach (var unit in ordered)
		{
			if (unit.hasExitFinalizers) mainModule.exitModules.Add(unit);
		}
	}

	// The modules of the build, each with the variables and entities it destroys when the program ends.
	private static List<Module> exitUnits(List<PackageBuildModules> buildPlans)
	{
		var units = new List<Module>();
		foreach (var plan in buildPlans)
		{
			foreach (var module in plan.modules)
			{
				if (!units.Contains(module)) units.Add(module);
			}
		}
		return units;
	}

	// Every module of the build that `unit` uses, directly or through another.
	internal static List<Module> usedExitUnits(Module unit, List<Module> units)
	{
		var all = new List<Module>();
		var next = new List<Module> { unit };
		while (next.Count != 0)
		{
			var current = next[next.Count - 1];
			next.RemoveAt(next.Count - 1);
			var used = new List<Module>();
			collectUsedUnits(current, current, units, used);
			foreach (var other in used)
			{
				if (other == unit || all.Contains(other)) continue;
				all.Add(other);
				next.Add(other);
			}
		}
		return all;
	}

	// The modules of the build that `module`, a module of `unit` or `unit` itself, uses a type, function or variable of.
	private static void collectUsedUnits(Module unit, Module module, List<Module> units, List<Module> used)
	{
		if (module.usedTypeDefines != null)
		{
			foreach (var usedType in module.usedTypeDefines) addUsedUnit(unit, usedType.define.ownModule, units, used);
		}
		if (module.usedFuncDefines != null)
		{
			foreach (var usedFunc in module.usedFuncDefines) addUsedUnit(unit, usedFunc.ownModule, units, used);
		}
		if (module.usedVarDefines != null)
		{
			foreach (var usedVar in module.usedVarDefines) addUsedUnit(unit, usedVar.ownModule, units, used);
		}

		if (module.definition is CodeScope scope && scope.modules != null)
		{
			foreach (var child in scope.modules)
			{
				if (!units.Contains(child)) collectUsedUnits(unit, child, units, used);
			}
		}
	}

	private static void addUsedUnit(Module unit, Module? owner, List<Module> units, List<Module> used)
	{
		while (owner != null && !units.Contains(owner)) owner = owner.ownModule;
		if (owner != null && owner != unit && !used.Contains(owner)) used.Add(owner);
	}

	// What an exit code means when the system, not the program, chose it: a crash.
	private static string exitCodeNote(int code)
	{
		if (OperatingSystem.IsWindows())
		{
			switch ((uint)code)
			{
				case 0xC0000005: return " (0xC0000005: the program crashed on a read or write of memory it does not have)";
				case 0xC00000FD: return " (0xC00000FD: the program crashed, its stack is full)";
				case 0xC0000374: return " (0xC0000374: the program crashed, its heap is damaged)";
				case 0xC0000409: return " (0xC0000409: the program was stopped by a safety check of the system)";
				case 0xC0000094: return " (0xC0000094: the program crashed on a division by zero)";
				case 0xC000001D: return " (0xC000001D: the program crashed on an instruction the processor does not have)";
			}
			if ((uint)code >= 0xC0000000) return $" (0x{(uint)code:X8}: the program crashed)";
			return "";
		}
		switch (code)
		{
			case 128 + 11: return " (the program crashed on a read or write of memory it does not have)";
			case 128 + 6: return " (the program was aborted)";
			case 128 + 8: return " (the program crashed on an arithmetic error)";
			case 128 + 4: return " (the program crashed on an instruction the processor does not have)";
			case 128 + 7: return " (the program crashed on a bad address)";
		}
		return "";
	}

	internal static void addEntityDefine(TypeDefine entityDefine)
	{
		entityDefines = entityDefines.Add(entityDefine);
	}
}

// ---

public static class ArrayExtensions
{
	public static bool IsNullOrEmpty<T>(this T[]? array)
	{
		return (array == null) || (array.Length == 0);
	}

	public static T[] Add<T>(this T[] array, T item)
	{
		var newArray = new T[array.Length + 1];
		array.CopyTo(newArray, 0);
		newArray[array.Length] = item;
		return newArray;
	}

	public static T[] Insert<T>(this T[] array, T item)
	{
		var newArray = new T[array.Length + 1];
		newArray[0] = item;
		array.CopyTo(newArray, 1);
		return newArray;
	}

	public static T[] InsertAt<T>(this T[] array, int index, T item)
	{
		var newArray = new T[array.Length + 1];
		Array.Copy(array, 0, newArray, 0, index);
		newArray[index] = item;
		Array.Copy(array, index, newArray, index + 1, array.Length - index);
		return newArray;
	}

	public static T[] RemoveAt<T>(this T[] array, int index)
	{
		var newArray = new T[array.Length - 1];
		Array.Copy(array, 0, newArray, 0, index);
		Array.Copy(array, index + 1, newArray, index, array.Length - index - 1);
		return newArray;
	}

	public static T? Find<T>(this T[] array, Predicate<T> match)
	{
		if (array == null) throw new ArgumentNullException(nameof(array));
		if (match == null) throw new ArgumentNullException(nameof(match));

		//var item = Array.Find(array, match);
		//if (item == null) throw new ArgumentNullException(nameof(item));

		return Array.Find(array, match);
	}
}
