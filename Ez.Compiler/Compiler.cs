namespace Ez;

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

public class Compiler
{
	private static readonly Queue<(TypeDefine owner, UsedGenerics arguments)> pendingSpecializations = new();
	internal static bool canRegisterSpecializations => stage is not (Stage.Build or Stage.Link or Stage.Run);

	internal static void registerSpecialization(TypeDefine owner, UsedGenerics arguments)
	{
		pendingSpecializations.Enqueue((owner, arguments));
	}

	internal static readonly Queue<(FuncDefine function, FuncDefine.ValueSpecialization arguments)> pendingFunctionSpecializations = new();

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

	internal static VarDefine? ezVar_freeDepth;
	private static readonly Token ezToken_freeDepth = Token.Name("_free_depth");
	private static readonly Token ezToken_uintPtr = Token.Name("UIntPtr");

	// ---

	internal static TypeDefine[] entityDefines = [];

	// ---

	public enum Language { C, Ez }

	// ---

	public class Error : Exception
	{
		public Error(string message) : base($"{stageString()} -- {message}")
		{ }

		private static string stageString()
		{
			switch (stage)
			{
				case Stage.Load: return "LOAD";
				case Stage.Parse: return "PARSE";
				case Stage.Resolve: return "RESOLVE";
				case Stage.Build: return "BUILD";
				case Stage.Link: return "LINK";
				case Stage.Run: return "RUN";
				default: return stage.ToString();
			}
		}
	}

	private enum Stage { Load, Parse, Inject, Resolve, Build, Link, Run }
	private static Stage stage;

	// ---

	private static string[] getEzFiles(string path)
	{
		return Directory
			.EnumerateFiles(path, "*.ez", SearchOption.AllDirectories)
			.Where(file => !Path.GetRelativePath(path, file).Split(Path.DirectorySeparatorChar).Any(
				part => string.Equals(part, ".ez", OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)))
			.ToArray();
	}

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

	private static string setupLanguageCachePath(Language language)
	{
		string cachePath;
		switch (language)
		{
			case Language.C: cachePath = Builder_C.setupPaths(workingCachePath); break;
			case Language.Ez: cachePath = Builder_Ez.setupPaths(workingCachePath); break;
			default: throw new Exception($"Failed to build: Invalid language - ${language.ToString()}");
		}
		return cachePath;
	}

	private static string executableBuildPath()
	{
		var mainModuleName = mainModule!.nameToken.toText();
		if (OperatingSystem.IsWindows()) mainModuleName += ".exe";

		return Path.Combine(workingBuildPath, mainModuleName);
	}

	// ---

	public static Package addPackage(string path, bool isRelative = false)
	{
		//try
		//{

		Console.WriteLine();
		Console.WriteLine("...PACKAGE...");
		Console.WriteLine(path);

		//bool isPathDirectory;
		//string pathDirectory;
		//if (Directory.Exists(path))
		//{
		//	isPathDirectory = true;
		//	pathDirectory = path;
		//	Console.WriteLine("Path is a directory.");
		//}
		//else if (File.Exists(path))
		//{
		//	var directory = Path.GetDirectoryName(path);
		//	if (directory == null)
		//	{
		//		Console.WriteLine("ERROR - Invalid path directory.");
		//		return;
		//	}

		//	isPathDirectory = false;
		//	pathDirectory = directory;
		//	Console.WriteLine("Path is a file.");
		//}
		//else
		//{
		//	Console.WriteLine($"ERROR - Path does not exist.");
		//	return; // End compilation.
		//}

		if (isRelative)
		{
			var dir = Directory.GetCurrentDirectory();
			path = Path.GetFullPath(path, dir);
		}

		if (!Directory.Exists(path))
		{
			var dir = Directory.GetCurrentDirectory();
			throw new Error($"Failed to add package: Path must be a directory\n - find '{path}'\n - from '{dir}'");
		}

		var pathDirectory = path; // HACK TODO: Remove once we know this is the right direction!
		Console.WriteLine("----------");

		var pathName = Path.GetFileNameWithoutExtension(path);
		if (string.IsNullOrEmpty(pathName))
		{
			throw new Error("Failed to add package: Path name is invalid.");
		}

		var packageNameToken = newNameSourceToken(pathName);
		var packageKeyToken = newNameSourceToken("package");

		var package = new Package(packageKeyToken, packageNameToken, path);
		package.setDefinition(new CodeScope());

		var packageFileNames = getEzFiles(pathDirectory);
		var packageModuleNames = new List<string>(packageFileNames);

		for (int i = 0; i < packageFileNames.Length; i++)
		{
			var relativePath = Path.GetRelativePath(pathDirectory, packageFileNames[i]);
			packageModuleNames[i] = Path.ChangeExtension(relativePath, null).Replace('.', Path.DirectorySeparatorChar); // Remove `.ez`	but keep full path.
			Console.WriteLine($":: {packageModuleNames[i]}");
			Console.WriteLine($".. {relativePath}");
			Console.WriteLine("----------");
		}

		//if (isPathDirectory)
		//{
		//	package.setDefinition(new Scope());
		//}
		//else
		//{
		//	package.setDefinition(new SourceScope());
		//	//loadModuleSourceFiles(module, path);
		//}

		for (int i = 0; i < packageFileNames.Length; i++)
		{
			var pathSegments = packageModuleNames[i].Split(Path.DirectorySeparatorChar);
			loadSourceFiles(package, package, packageFileNames[i], pathSegments, 0);
		}

		loadConfigFiles(package);
		packages = packages.Add(package);

		//}
		//catch (Exception ex)
		//{
		//	throw new Error(ex.Message);
		//}

		return package;
	}

	private static void loadSourceFiles(Package ownPackage, Module ownModule, string path, string[] pathSegments, int pathSegmentIndex)
	{
		// Recursively find and create Module definitions per path.

		var ownScope = ownModule.definition as CodeScope;
		if (ownScope == null) throw new Error("loadSourceFilesRecursive: Definition is NOT a scope.");

		// Find or create the module for this segment.
		var moduleName = pathSegments[pathSegmentIndex].Split('-')[0]; // Namespace by filename text BEFORE hypen.
		var module = ownScope.modules?.FirstOrDefault(m => m.nameToken.isText(moduleName));
		if (module == null)
		{
			var moduleNameToken = newNameSourceToken(moduleName);
			var moduleKeyToken = newNameSourceToken("module");
			module = new Module(ownPackage, ownModule, ownModule, ownScope, moduleKeyToken, null, moduleNameToken, null);
			module.setDefinition(new SourceScope());
			ownScope.addNode(module);
		}

		// Do next load recurvise step.
		var nextSegmentIndex = pathSegmentIndex + 1;
		if (nextSegmentIndex >= pathSegments.Length)
		{
			loadModuleSourceFile(module, path);
		}
		else
		{
			// Recursively process the next segment.
			loadSourceFiles(ownPackage, module, path, pathSegments, nextSegmentIndex);
		}
	}

	private static void loadModuleSourceFile(Module module, string sourcePath)
	{
		//SourceScope moduleScope;
		//if (module.definition == null)
		//{
		//	moduleScope = new SourceScope();
		//	module.setDefinition(moduleScope);
		//}
		//else if (module.definition is SourceScope ms)
		//{
		//	moduleScope = ms;
		//}
		//else
		//{
		//	throw new Error("loadModuleSourceFiles: Found module who's definition is NOT a ScourceScope.");
		//}

		var moduleScope = module.definition as SourceScope;
		if (moduleScope == null) throw new Error("loadModuleSourceFiles: Found module who's definition is NOT a ScourceScope.");

		var modified = File.GetLastWriteTimeUtc(sourcePath);
		var moduleSource = new SourceFile(sourcePath, File.ReadAllText(sourcePath), moduleScope, modified);
		if (moduleSource.lastWriteUtc > module.latestSourceWriteUtc) module.latestSourceWriteUtc = moduleSource.lastWriteUtc;
		moduleScope.addSource(moduleSource);
	}

	private static void loadConfigFiles(Package package)
	{
		var packageScope = package.definition as CodeScope;
		if (packageScope == null) throw new Error("loadModuleSourceFiles: Found module who's definition is NOT a ScourceScope.");
		if (packageScope.modules == null) return; // Skip empty package.

		foreach (var module in packageScope.modules)
		{
			loadModuleConfigFile(module);
		}
	}

	private static void loadModuleConfigFile(Module module)
	{
		var moduleScope = module.definition as SourceScope;
		if (moduleScope == null) throw new Error("loadModuleSourceFiles: Found module who's definition is NOT a ScourceScope.");

		foreach (var sourceFile in moduleScope.sourceFiles)
		{
			var configPath = Path.ChangeExtension(sourceFile.path, ".ini");
			if (!File.Exists(configPath)) continue;

			var configLines = File.ReadAllLines(configPath);
			if (configLines.Length == 0) continue; // Ignore empty config files.

			//Console.WriteLine($"TEST ---------------> {configPath}");
			//foreach (var line in configLines) Console.WriteLine($" >> {line}");

			var moduleConfig = new ConfigFile(configLines, Path.GetDirectoryName(Path.GetFullPath(configPath))!);
			module.addConfig(moduleConfig);
		}

		if (moduleScope.modules != null)
		{
			foreach (var subModule in moduleScope.modules)
			{
				loadModuleConfigFile(subModule);
			}
		}
	}

	public static void setupLibraryPackage(Package package)
	{
		ezPackage = package;
		ezModule = package.findModule("Ez");
		ramModule = ezModule.findModule("RAM");
		cModule = package.findModule("C");

		if (ezModule == null) throw new Error("Failed to find Ez module.");
		if (ezModule == null) throw new Error("Failed to find C module.");

		// Ez types.
		ezType_Bool = ezModule.findTypeDefine("Bool");
		ezType_Unit = ezModule.findTypeDefine("Unit");
		ezType_Count = ezModule.findTypeDefine("Count");

		ezType_Byte = ezModule.findTypeDefine("Byte");
		ezType_Index = ezModule.findTypeDefine("Index");

		ezType_Int = ezModule.findTypeDefine("Int");
		ezType_Int8 = ezModule.findTypeDefine("Int8");
		ezType_Int16 = ezModule.findTypeDefine("Int16");
		ezType_Int32 = ezModule.findTypeDefine("Int32");
		ezType_Int64 = ezModule.findTypeDefine("Int64");

		ezType_UInt = ezModule.findTypeDefine("UInt");
		ezType_UInt8 = ezModule.findTypeDefine("UInt8");
		ezType_UInt16 = ezModule.findTypeDefine("UInt16");
		ezType_UInt32 = ezModule.findTypeDefine("UInt32");
		ezType_UInt64 = ezModule.findTypeDefine("UInt64");

		ezType_Num = ezModule.findTypeDefine("Num");
		ezType_Num32 = ezModule.findTypeDefine("Num32");
		ezType_Num64 = ezModule.findTypeDefine("Num64");

		ezType_Integer = ezModule.findTypeDefine("Integer");
		ezType_Number = ezModule.findTypeDefine("Number");

		ezType_Char = ezModule.findTypeDefine("Char");
		ezType_Text = ezModule.findTypeDefine("Text");

		ezType_Memory = ezModule.findTypeDefine("Memory");
		ezType_Object = ezModule.findTypeDefine("Object");
		ezType_Entity = ezModule.findTypeDefine("Entity");

		// C types.
		cType_Void = cModule.findTypeDefine("Void");
		cType_Char = cModule.findTypeDefine("Char");
		cType_Size = cModule.findTypeDefine("Size");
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

		if (mainModule == null) throw new Error("No top-level module declares an init() entry point.");
		if (mainModule.entryPoint == null) throw new Error($"Module '{mainModule.textPath()}' has no init() entry point.");
		
		var cacheParent = workingPath;
		string? buildPath = null;
		
		//ezType_Integer = null;
		//ezType_Number = null;
		
		if (mainModule.configFiles != null)
		{
			foreach (var config in mainModule.configFiles)
			{
				var configuredBuild = config.getValue("Ez", "BuildPath");
				if (buildDirectory == null && !string.IsNullOrWhiteSpace(configuredBuild))
				{
					buildPath = config.resolvePath(configuredBuild);
				}

				var configuredCache = config.getValue("Ez", "CachePath");
				if (cacheDirectory == null && !string.IsNullOrWhiteSpace(configuredCache))
				{
					cacheParent = config.resolvePath(configuredCache);
				}

				//var integer = config.getValue("Ez", "Integer");
				//if (!string.IsNullOrWhiteSpace(integer))
				//{
				//	if (integer != "Int8" && integer != "Int16" && integer != "Int32" && integer != "Int64")
				//		throw new Error("[Ez] Integer must be Int8, Int16, Int32, or Int64.");
				//	ezType_Integer = ezModule!.findTypeDefine(integer);
				//}

				//var number = config.getValue("Ez", "Number");
				//if (!string.IsNullOrWhiteSpace(number))
				//{
				//	if (number != "Num32" && number != "Num64")
				//		throw new Error("[Ez] Number must be Num32 or Num64.");
				//	ezType_Number = ezModule!.findTypeDefine(number);
				//}
			}
		}

		if (cacheDirectory != null)
		{
			cacheParent = Path.GetFullPath(cacheDirectory, workingPath);
		}

		workingCachePath = Path.Combine(cacheParent, ".ez");
		workingBuildPath = buildDirectory == null
			? buildPath ?? Path.Combine(workingCachePath, "bin")
			: Path.GetFullPath(buildDirectory, workingPath);
	}

	private static Token newNameSourceToken(string name)
	{
		var moduleNameSource = new Source(name);
		var moduleNameToken = Token.TypeName(moduleNameSource); // TODO: Detect lower-case/upper-case.
		return moduleNameToken;
	}

	// ---

	public static void parse()
	{
		stage = Stage.Parse;

		Console.WriteLine();
		Console.WriteLine("...PARSING...");

		foreach (var package in packages)
		{
			parseModulesRecursive(package, package);
		}

		//Console.WriteLine("---");
	}

	private static void parseModulesRecursive(Module module, Package package)
	{
		// Write module names.
		if (module is Package)
		{
			Console.WriteLine();
			Console.Write("Package: ");
			Console.WriteLine(module.textPath());
		}
		else
		{
			Console.Write("  Module: ");
			Console.WriteLine(module.textPath());
		}

		// Parse all sources.
		if (module.definition is CodeScope moduleScope)
		{
			if (module.definition is SourceScope moduleSourceScope)
			{
				foreach (var source in moduleSourceScope.sourceFiles)
				{
					moduleSourceScope.injectParsedSource(package, module, module, source, moduleScope);
				}
			}

			// Recursively parse sub modules.
			if (moduleScope.modules != null)
			{
				foreach (var m in moduleScope.modules)
				{
					parseModulesRecursive(m, package);
				}
			}
		}
		else
		{
			throw new Error($"Failed to parse Module '{module.nameToken.toError()}': Invalid definition.");
		}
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

		Console.WriteLine();
		Console.WriteLine("...INJECTING - All-Setup...");

		AllAction.injectAllSetup();
	}

	public static void setTargetCompiler(CCompiler compiler)
	{
		RamLayout.useMsvcLayout = compiler == CCompiler.MSVC;
	}

	public static void injectPreResolve()
	{
		stage = Stage.Inject;
		RamLayout.inject(ramModule!);

		var module = ezModule!;
		var moduleScope = (CodeScope)module.definition!;
		ezVar_freeDepth = moduleScope.injectVarDefine(ezToken_freeDepth, ezToken_uintPtr, null, module, module, true);

		Console.WriteLine();
		Console.WriteLine("...INJECTING - Pre-Resolve...");
		foreach (var package in packages)
			if (package.definition is CodeScope scope) ImplBlock.attachAll(scope);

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

		Console.WriteLine();
		Console.WriteLine("...INJECTING - Post-Resolve...");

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

		Console.WriteLine();
		Console.WriteLine("...RESOLVING - Structure...");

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

		Console.WriteLine();
		Console.WriteLine("...RESOLVING - Statements...");
		FreeScope.resolvedScopes.Clear();
		TakeAction.beginFunctionFlow();

		foreach (var package in packages)
		{
			if (package.definition is not CodeScope packageScope)
			{
				throw new Error($"Failed to resolve Package statements: scope is not Scope - {package.nameToken.toError()}");
			}

			package.resolveStatements(package, packageScope, null, null);
		}

		validateSpecializations();
		if (mainModule != null)
		{
			foreach (var plan in selectBuildModules(mainModule))
				foreach (var module in plan.modules)
					if (module.definition is CodeScope scope) prepareExitRoots(module, scope);
			foreach (var package in packages) resolveExitFinalizers(package);

			foreach (var plan in selectBuildModules(mainModule))
			{
				foreach (var module in plan.modules) module.addSpecializedMemberTypes();
			}
		}
		validateSpecializations();
		TakeAction.finishFunctionFlow();
		FreeScopeAnalysis.resolve();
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
					variable.hasAttribute<ExternAttribute>()) continue;
				
				var type = variable.getTypeName();
				if (type == null || type.isWeak() || type.hasPointerMarks()) continue;
				
				var owner = type.getTypeDefine()?.getTypeDefine();
				if (owner == null || owner.isEntity() || owner.prepareExitFinalizer() is not FuncDefine exit) continue;
				
				module.addUsedFuncDefine(exit);
				
				if (exit.ownModule != module) exit.isUsedByOtherModules = true;
				
				module.exitGlobals.Add(variable);
			}
		}
		
		if (scope.typeDefines != null)
		{
			foreach (var type in scope.typeDefines)
			{
				if (type.isEntity() && type != ezType_Entity && type.prepareExitFinalizer() != null)
					module.exitEntities.Add(type);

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
		FixedAllocator allocator = FixedAllocator.Ez,
		CCompiler compiler = CCompiler.GCC,
		bool rebuild = false)
	{
		stage = Stage.Build;
		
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

		if (!writeFiles && !buildFiles)
		{
			Console.WriteLine();
			Console.WriteLine("... BUILDING Skipped ...");
			return;
		}

		Console.WriteLine();
		Console.WriteLine($"... BUILDING - {language} ...");
		var timer = Stopwatch.StartNew();

		var buildPlans = selectBuildModules(mainModule);
		mainModule.exitModules.Clear();
		foreach (var plan in buildPlans)
		{
			foreach (var module in plan.modules)
			{
				if (module.hasExitFinalizers) mainModule.exitModules.Add(module);
			}
		}

		// Setup cache directory path for language.
		var cachePath = setupLanguageCachePath(language); // TODO: Handle per-module in the future.
		using var buildCache = language == Language.C ? new CBuildCache(cachePath, rebuild, buildFiles) : null;
		reportBuildTime("Build planning and cache setup", timer);

		// Setup multi-threading options.
		var maxThreads = Environment.ProcessorCount;
		var parallelOptions = new ParallelOptions { MaxDegreeOfParallelism = maxThreads };

		// Gather all modules in a flat list.
		var buildModules = new List<Module>();
		foreach (var plan in buildPlans)
		{
			Console.WriteLine();
			Console.Write("--- Building: ");
			plan.package.nameToken.write();
			//Console.WriteLine("' ---");

			double sortSeconds = 0;
			// Sort used types before emitting each module.
			foreach (var module in plan.modules)
			{
				//Console.WriteLine();
				//Console.Write("--- Sort Module: ");
				module.nameToken.write();
				//Console.WriteLine(" ---");

				//module.sortUsed_Quick();
				//module.sortUsed_Insertion();
				timer.Restart();
				module.sortUsed_Bubble();
				sortSeconds += timer.Elapsed.TotalSeconds;
			}

			//// Print out all modules being built.
			//foreach (var module in packagesModules)
			//{
			//	Console.Write("--- Building - Module '");
			//	Console.Write(module.textPath());
			//	Console.WriteLine("'");
			//}

			Console.WriteLine(useParallel ? $" ({maxThreads} threads) ---" : " (single thread) ---");
			Console.WriteLine(FormattableString.Invariant($"- Used type sorting completed in {sortSeconds:F2}s"));
			if (writeFiles)
			{
				timer.Restart();
				if (useParallel)
				{
					Parallel.ForEach(
						plan.modules,
						parallelOptions, m => writeModule(language, cachePath, m)
					);
				}
				else
				{
					foreach (var module in plan.modules)
					{
						writeModule(language, cachePath, module);
					}
				}
				reportBuildTime($"Writing {language} output", timer);
			}
			if (buildFiles)
			{
				timer.Restart();
				if (useParallel)
				{
					Parallel.ForEach(
						plan.modules,
						parallelOptions, m => buildModule(language, cachePath, m, cstd, mode, runtimePath, allocator, compiler, buildCache!)
					);
				}
				else
				{
					foreach (var module in plan.modules)
					{
						buildModule(language, cachePath, module, cstd, mode, runtimePath, allocator, compiler, buildCache!);
					}
				}
				reportBuildTime("Compiling output", timer);
			}

			buildModules.AddRange(plan.modules);
		}

		// Link all built modules into final executable.
		if (buildFiles)
		{
			Console.WriteLine();
			Console.WriteLine("--- Linking ---");
			timer.Restart();
			linkModules(language, cachePath, buildModules, cstd, mode, compiler, buildCache!);
			buildCache?.save();
			reportBuildTime("Linking", timer);
		}

		Console.WriteLine();
		Console.WriteLine("... BUILDING: Complete!");
	}

	private static void reportBuildTime(string step, Stopwatch timer)
	{
		Console.WriteLine(FormattableString.Invariant($"- {step} completed in {timer.Elapsed.TotalSeconds:F2}s"));
	}

	private struct BuildPlan
	{
		public Package package;
		public List<Module> modules;
	}

	private static List<BuildPlan> selectBuildModules(Module entryModule)
	{
		var selected = new HashSet<Module> { entryModule };
		var pending = new Queue<Module>();
		pending.Enqueue(entryModule);

		void addDependency(AttributedNode definition)
		{
			if (definition.ownModule is Module owner && !definition.hasAttribute<ExternAttribute>() && selected.Add(owner))
			{
				pending.Enqueue(owner);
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
								helper.isUsedByOtherModules = true;
								iteratorHelpers.Add(helper);
							}
					}
				}

				foreach (var helper in iteratorHelpers)
				{
					module.addUsedFuncDefine(helper);
				}
			}
		}

		// Preserve package and declaration order independently of dependency discovery.
		var buildPlan = new List<BuildPlan>();
		foreach (var package in packages)
		{
			var modules = new List<Module>();
			collectSelectedModules(package, modules);

			if (modules.Count != 0)
			{
				buildPlan.Add(new BuildPlan {
					package = package,
					modules = modules
				});
			}
		}
		return buildPlan;

		void collectSelectedModules(Module module, List<Module> modules)
		{
			if (module.definition is not CodeScope scope) return;
			
			if (selected.Contains(module))
			{
				modules.Add(module);
			}

			if (scope.modules != null)
			{
				foreach (var child in scope.modules)
				{
					collectSelectedModules(child, modules);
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

	private static void buildModule(Language language, string cachePath, Module module, CStandard cstd, BuildMode mode, string? runtimePath, FixedAllocator allocator, CCompiler compiler, CBuildCache buildCache)
	{
		var moduleScope = module.definition as CodeScope;
		if (moduleScope == null) return;

		if (isModuleBuildable(moduleScope))
		{
			switch (language)
			{
				case Language.C: Builder_C_CC.buildModuleLibrary(cachePath, module, cstd, mode, runtimePath!, allocator, compiler, buildCache); break;
				default: throw new Error($"Failed to build module `{module.nameToken.toError()}`: Invalid language option '{language.ToString()}'");
			}
		}
	}

	private static void linkModules(Language language, string cachePath, List<Module> modules, CStandard cstd, BuildMode mode, CCompiler compiler, CBuildCache buildCache)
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
			case Language.C: Builder_C_CC.linkModulesToExecutable(cachePath, buildPath, linkModules, cstd, mode, compiler, buildCache); break;
			default: throw new Error($"Failed to link executable: Invalid language option '{language.ToString()}'");
		}

		if (mainModule.configFiles != null)
		{
			foreach (var config in mainModule.configFiles)
			{
				var runtimeFiles = config.getValueList("C", "RuntimeFiles");
				if (runtimeFiles == null) continue;
				foreach (var runtimeFile in runtimeFiles)
				{
					var sourcePath = config.resolvePath(runtimeFile);
					var destinationPath = Path.Combine(workingBuildPath, Path.GetFileName(sourcePath));
					var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
					if (!string.Equals(sourcePath, destinationPath, comparison))
						File.Copy(sourcePath, destinationPath, overwrite: true);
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

				Console.WriteLine();
				Console.WriteLine($"... RUNNING: \"{Path.GetRelativePath(workingPath, buildPath)}\" ...");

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
				if (testProgram && process.ExitCode != 0)
				{
					Console.Error.WriteLine($"Program exited with non-zero code: {process.ExitCode}");
				}
				if (testProgram && process.ExitCode == 0 && errors.Length != 0) return 1;
				return process.ExitCode;
			}
		}
		catch (Exception ex)
		{
			throw new Error($"Failed to Run build: {ex.Message}");
		}
	}

	// ---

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
