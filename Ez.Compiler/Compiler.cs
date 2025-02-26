namespace Ez;

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;

public class Compiler
{
	public static List<Package> packages = new List<Package>();
	public static Module? mainModule; // !

	private static string workingPath = "";
	private static string workingCachePath = "";

	// ---

	private static string[] getEzFiles(string path)
	{
		if (string.IsNullOrEmpty(workingCachePath))
		{
			Console.WriteLine("ERORR - Failed to get Ez Files: Empty working cache path.");
			return new string[0];
		}

		// This will find all Ez files INCLUDING the ones output in the local cache directory.
		//return Directory.GetFiles(path, "*.ez", SearchOption.AllDirectories);

		// This will find all Ez files EXCLUDING the ones output in the local cache directory.
		//var cachePath = Path.Combine(path, ".ez");
		return Directory
			.EnumerateFiles(path, "*.ez", SearchOption.AllDirectories)
			.Where(path => !path.StartsWith(workingCachePath)).ToArray(); // Exclude `.ez` cache path.
	}

	// ---

	public static void compile()
	{
		//read(mainName);
		parse();
		resolve();
	}

	// ---

	public static void setDirectory(string path)
	{
		workingPath = path;
		workingCachePath = Path.Combine(path, ".ez");
		
		// Ensure we have a cache directory.
		if (!Directory.Exists(workingCachePath))
		{
			Directory.CreateDirectory(workingCachePath);
		}
	}

	public static void addPackage(string path)
	{
		try
		{
			Console.WriteLine($"Add Package - {path}");

			////var workingPath = Directory.GetCurrentDirectory();
			//var workingMainPath = Path.Combine(path, mainName);
			//var workingMainName = workingMainPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
			//var workingMainFile = $"{workingMainName}.ez";

			bool isPathDirectory;
			string pathDirectory;
			if (Directory.Exists(path))
			{
				isPathDirectory = true;
				pathDirectory = path;
				Console.WriteLine("Path is a directory.");
			}
			else if (File.Exists(path))
			{
				var directory = Path.GetDirectoryName(path);
				if (directory == null)
				{
					Console.WriteLine("ERROR - Invalid path directory.");
					return;
				}

				isPathDirectory = false;
				pathDirectory = directory;
				Console.WriteLine("Path is a file.");
			}
			else
			{
				Console.WriteLine($"ERROR - Path does not exist.");
				return; // End compilation.
			}

			Console.WriteLine("----------");

			var pathName = Path.GetFileNameWithoutExtension(path);
			Console.WriteLine($"?????????????????????????> {pathName}");
			var pathToken = stringAsNameSourceToken(pathName ?? "");
			
			var module = new Module(null, null, null, null, null, pathToken, null, null);

			var packageFileNames = getEzFiles(pathDirectory);
			Console.WriteLine("????????????> !!");
			var packageModuleNames = new List<string>(packageFileNames);

			for (int i = 0; i < packageFileNames.Length; i++)
			{
				var relativePath = Path.GetRelativePath(pathDirectory, packageFileNames[i]);
				packageModuleNames[i] = Path.ChangeExtension(relativePath, null).Replace('.', Path.DirectorySeparatorChar); // Remove `.ez`	but keep full path.
				Console.WriteLine($">> {packageModuleNames[i]}");
				Console.WriteLine($":: {relativePath}");
				Console.WriteLine("----------");
			}

			if (isPathDirectory)
			{
				module.setDefinition(new Scope());
			}
			else
			{
				module.setDefinition(new SourceScope());
				//loadModuleSourceFiles(module, path);
			}

			for (int i = 0; i < packageFileNames.Length; i++)
			{
				var pathSegments = packageModuleNames[i].Split(Path.DirectorySeparatorChar);
				//loadSourceFilesRecursive(package, packageFileNames[i], pathSegments, 0);
				loadSourceFilesRecursive(module, packageFileNames[i], pathSegments, 0);
			}

			packages.Add(new Package(path, module));
			//packages.Add(package);
		}
		catch (Exception ex)
		{
			Console.WriteLine($"ERROR - Exception: {ex.Message}");
		}
	}

	public static void findMain(string mainName)
	{
		var workingModule = packages[packages.Count - 1].module;
		if (workingModule.definition is Scope moduleScope && moduleScope.modules != null)
		{
			foreach (var module in moduleScope.modules)
			{
				//Console.Write("FIND MAIN: '");
				//module.nameToken.write();
				//Console.Write("' - '");
				//Console.Write(mainName);
				//Console.WriteLine("'");

				if (module.nameToken.isText(mainName))
				{
					//Console.WriteLine("FOUND!");
					mainModule = module;
				}
			}
		}
	}

	private static Token stringAsNameSourceToken(string name)
	{
		var moduleNameSource = new Source(name);
		var moduleNameToken = new Token(moduleNameSource);
		moduleNameToken.kind = Token.Kind.UpperCaseWord; // TODO: Detect lower-case/upper-case.
		moduleNameToken.last = name.Length;
		return moduleNameToken;
	}

	private static void loadSourceFilesRecursive(Module topModule, string path, string[] pathSegments, int pathSegmentIndex)
	{
		// Recursively find and create Module definitions per path.

		//var scope = (hasModules is Scope s) ? s : null;
		var topScope = topModule.definition as Scope;
		if (topScope == null)
		{
			Console.WriteLine("ERROR - loadSourceFilesRecursive: Definition is NOT a scope.");
			return;
		}

		// Find or create the module for this segment.
		var moduleName = pathSegments[pathSegmentIndex].Split('-')[0]; // Namespace by filename text BEFORE hypen.
		var module = topModule.nameToken.isText(moduleName) ? topModule : topScope.modules?.FirstOrDefault(m => m.nameToken.isText(moduleName));
		if (module == null)
		{
			var ownModule = topScope.owner as Module;
			var ownDefine = topScope.owner as KeyDefine;

			var moduleNameToken = stringAsNameSourceToken(moduleName);
			module = new Module(ownModule, ownDefine, topScope, null, null, moduleNameToken, null, null);
			topScope.addNode(module);
		}

		// Do next load recurvise step.
		var nextSegmentIndex = pathSegmentIndex + 1;
		if (nextSegmentIndex >= pathSegments.Length)
		{
			loadModuleSourceFiles(module, path);
		}
		else
		{
			if (module.definition == null)
			{
				module.setDefinition(new Scope());
			}

			// Recursively process the next segment.
			loadSourceFilesRecursive(module, path, pathSegments, nextSegmentIndex);
		}
	}

	private static void loadModuleSourceFiles(Module module, string path)
	{
		SourceScope moduleScope;
		if (module.definition == null)
		{
			moduleScope = new SourceScope();
			module.setDefinition(moduleScope);
		}
		else if (module.definition is SourceScope ms)
		{
			moduleScope = ms;
		}
		else
		{
			Console.WriteLine("ERROR - loadModuleSourceFiles: Found module who's definition is NOT a ScourceScope.");
			return;
		}

		var moduleSource = new SourceFile(path, File.ReadAllText(path), moduleScope);
		moduleScope.addSource(moduleSource);
	}

	// ---

	private static void parse()
	{
		Console.WriteLine("...PARSING...");

		foreach (var package in packages)
		{
			parseModulesRecursive(package.module);
		}

		Console.WriteLine("---");
	}

	private static void parseModulesRecursive(Module module)
	{
		Console.Write("  ");
		module.nameToken.write();
		Console.WriteLine();

		// Parse all sources.
		if (module.definition is Scope moduleScope)
		{
			if (module.definition is SourceScope moduleSourceScope)
			{
				foreach (var source in moduleSourceScope.sourceFiles)
				{
					Console.WriteLine($"    `{source.path}`");

					var parser = new Parser(source);
					while (!parser.isDone)
					{
						var node = parser.parseNode(module, module, moduleScope);
						if (node != null) moduleSourceScope.addNode(node);
					}
				}
			}

			// Recursively parse sub modules.
			if (moduleScope.modules != null)
			{
				foreach (var m in moduleScope.modules)
				{
					parseModulesRecursive(m);
				}
			}
		}
		else
		{
			Console.Write("ERROR - Failed to parse Module '");
			module.nameToken.write();
			Console.WriteLine("': Invalid definition.");
		}
	}

	// ---

	private static void resolve()
	{
		Console.WriteLine("...RESOLVING (STRUCTURE)...");

		foreach (var package in packages)
		{
			var module = package.module;
			module.resolveStructure(module, module.definition as Scope);
		}

		Console.WriteLine("...RESOLVING (FUNCTIONS)...");

		foreach (var package in packages)
		{
			var module = package.module;
			module.resolveStatements(module, module.definition as Scope, null);
		}

		Console.WriteLine("---");
	}

	// ---

	public static void build(string language, bool useParallel = true)
	{
		Console.WriteLine($"--- Build to {language} ---");

		foreach (var package in packages) Console.WriteLine($"-- Root Module '{package.module.nameToken.toText()}'"); // <---------------------------------------------------------- TEST

		// Find cache directory path for language.
		var cachePath = Path.Combine(workingCachePath, language);
		if (!Directory.Exists(cachePath))
		{
			Console.WriteLine($"Creating cache directory: '{cachePath}'");
			Directory.CreateDirectory(cachePath);
		}

		// Gather all modules in a flat list.
		foreach (var package in packages)
		{
			Console.Write("--- Package '");
			package.module.nameToken.write();
			Console.WriteLine("' ---");

			var modulesList = buildModulesList(package.module);
			if (modulesList == null)
			{
				Console.WriteLine("ERROR - Failed to build package: No modules.");
				continue;
			}

			// Sort used modules.
			foreach (var module in modulesList) module.sortUsed();

			// Print out all modules being built.
			foreach (var module in modulesList)
			{
				Console.Write("Building - Module '");
				Console.Write(module.textPath());
				Console.WriteLine("'");
			}

			if (!useParallel)
			{
				// Build all modules in list (single-threaded).
				Console.WriteLine($"Building - Single-Threaded.");
				foreach (var module in modulesList) writeModule(language, cachePath, module);
				foreach (var module in modulesList) buildModule(language, cachePath, module);
			}
			else
			{
				// Build all modules in list (multi-threaded).
				var maxThreads = Environment.ProcessorCount;
				var parallelOptions = new ParallelOptions { MaxDegreeOfParallelism = maxThreads };

				Console.WriteLine($"Building - Multi-Threaded ({maxThreads} max threads)");
				Parallel.ForEach(modulesList, parallelOptions, m => writeModule(language, cachePath, m));
				Parallel.ForEach(modulesList, parallelOptions, m => buildModule(language, cachePath, m));
			}

			// Link all built modules into final executable.
			linkModules(language, cachePath, modulesList);
		}

		Console.WriteLine("Building - Complete!");

		if (mainModule != null)
		{
			Console.Write("MainModule is ");
			mainModule.nameToken.write();
			Console.WriteLine();
		}
	}

	private static List<Module>? buildModulesList(Module module)
	{
		var moduleScope = module.definition as Scope;
		if (moduleScope == null) return null;

		var modules = new List<Module>();

		// NOTE: Only write module if it has MORE than ZERO nodes.
		// NOTE: Only write module if it has MORE than just interenal modules (which will be output to their own files).
		if (moduleScope.nodes.Count > 0 && (
			moduleScope.modules == null ?
				(moduleScope.nodes.Count != 0) :
				(moduleScope.nodes.Count != moduleScope.modules.Count)
			))
		{
			modules.Add(module);
		}

		// Recursively write all sub-modules.
		if (moduleScope.modules != null)
		{
			foreach (var m in moduleScope.modules)
			{
				var subModules = buildModulesList(m);
				if (subModules != null) modules.AddRange(subModules);
			}
		}

		return modules;
	}

	private static bool isModuleBuildable(Scope moduleScope)
	{
		// NOTE: Only write module if it has MORE than ZERO nodes.
		// NOTE: Only write module if it has MORE than just interenal modules (which will be output to their own files).
		return moduleScope.nodes.Count > 0 && (
			moduleScope.modules == null ?
				(moduleScope.nodes.Count != 0) :
				(moduleScope.nodes.Count != moduleScope.modules.Count)
		);
	}

	private static void writeModule(string language, string cachePath, Module module)
	{
		var moduleScope = module.definition as Scope;
		if (moduleScope == null) return;

		if (isModuleBuildable(moduleScope))
		{
			switch (language)
			{
				case "c": new Builder_C(cachePath, module); break;
				case "ez": new Builder_Ez(cachePath, module); break;
				default:
					var moduleName = module.nameToken.toText();
					Console.WriteLine($"ERROR - Failed to write module `{moduleName}`: Invalid language option: '{language}'");
					return;
			}
		}
	}

	private static void buildModule(string language, string cachePath, Module module)
	{
		var moduleScope = module.definition as Scope;
		if (moduleScope == null) return;

		if (isModuleBuildable(moduleScope))
		{
			switch (language)
			{
				case "c": External_GCC.buildModuleLibrary(cachePath, module); break;
				default:
					var moduleName = module.nameToken.toText();
					Console.WriteLine($"ERROR - Failed to build module `{moduleName}`: Invalid language option: '{language}'");
					return;
			}
		}
	}

	private static void linkModules(string language, string cachePath, List<Module> modules)
	{
		if (mainModule == null)
		{
			Console.WriteLine("ERROR - Failed to link: No main module.");
			return;
		}

		var outputPath = Path.Combine(workingPath, mainModule.nameToken.toText());

		var linkModules = new List<Module>();
		foreach (var module in modules)
		{
			var moduleScope = module.definition as Scope;
			if (moduleScope == null) continue;
			
			if (isModuleBuildable(moduleScope)) linkModules.Add(module);
		}

		switch (language)
		{
			case "c": External_GCC.linkModulesToExecutable(cachePath, outputPath, linkModules); break;
			default:
				Console.WriteLine($"ERROR - Failed to link executable: Invalid language option: '{language}'");
				return;
		}
	}
}
