namespace Ez;

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;

public class Compiler
{
	public List<Package> packages = new List<Package>();
	public Module? mainModule; // !

	private string workingPath;
	private string workingCachePath;

	// ---

	public Compiler(string path)
	{
		this.workingPath = path;

		// Ensure we have a cache directory.
		workingCachePath = Path.Combine(path, ".ez");
		if (!Directory.Exists(workingCachePath))
		{
			Directory.CreateDirectory(workingCachePath);
		}

		// TODO: Load "last run" configuration and use it to avoid re-compiling unchanged files.
	}

	private string[] getEzFiles()
	{
		// This will find all Ez files INCLUDING the ones output in the local cache directory.
		//return Directory.GetFiles(workingPath, "*.ez", SearchOption.AllDirectories);

		// This will find all Ez files EXCLUDING the ones output in the local cache directory.
		var cachePath = Path.Combine(workingPath, ".ez");
		return Directory
			.EnumerateFiles(workingPath, "*.ez", SearchOption.AllDirectories)
			.Where(path => !path.StartsWith(cachePath)).ToArray(); // Exclude `.ez` cache path.
	}

	// ---

	public void compile(string mainName)
	{
		this.read(mainName);
		this.parse();
		this.resolve();
	}

	// ---

	private void read(string mainName)
	{
		try
		{
			//var workingPath = Directory.GetCurrentDirectory();
			var workingMainPath = Path.Combine(this.workingPath, mainName);
			var workingMainName = workingMainPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
			var workingMainFile = $"{workingMainName}.ez";

			if (Directory.Exists(workingMainPath))
			{
				Console.WriteLine("Path - is a directory.");
			}
			else if (File.Exists(workingMainFile))
			{
				Console.WriteLine("Path - is a file.");
			}
			else
			{
				Console.WriteLine($"Path - does not exist.");
				return; // End compilation.
			}

			Console.WriteLine("----------");

			var package = new Package(Path.GetFileName(workingPath));
			var packageFileNames = this.getEzFiles();
			var packageModuleNames = new List<string>(packageFileNames);

			for (int i = 0; i < packageFileNames.Length; i++)
			{
				var relativePath = Path.GetRelativePath(workingPath, packageFileNames[i]);
				packageModuleNames[i] = Path.ChangeExtension(relativePath, null).Replace('.', Path.DirectorySeparatorChar); // Remove `.ez`	but keep full path.
				Console.WriteLine($">> {packageModuleNames[i]}");
				Console.WriteLine($":: {relativePath}");
				Console.WriteLine("----------");
			}

			for (int i = 0; i < packageFileNames.Length; i++)
			{
				var pathSegments = packageModuleNames[i].Split(Path.DirectorySeparatorChar);
				loadSourceFilesRecursive(package, packageFileNames[i], pathSegments, 0);
			}

			packages.Add(package);

			// Find main module.
			if (package.modules != null)
			{
				foreach (var module in package.modules)
				{
					if (module.nameToken.isText(mainName))
					{
						this.mainModule = module;
						break;
					}
				}
			}
		}
		catch (Exception ex)
		{
			Console.WriteLine($"An error occurred: {ex.Message}");
		}
	}

	private void loadSourceFilesRecursive(HasModules hasModules, string filePath, string[] pathSegments, int pathSegmentIndex)
	{
		// Recursively find and create Module definitions per filepath.

		var scope = (hasModules is Scope s) ? s : null;

		// Find or create the module for this segment.
		var moduleName = pathSegments[pathSegmentIndex].Split('-')[0]; // Namespace by filename text BEFORE hypen.
		var module = hasModules.modules?.FirstOrDefault(m => m.nameToken.isText(moduleName));
		if (module == null)
		{
			var parentDefine = scope?.owner as KeyDefine;
			var moduleNameSource = new Source(moduleName);
			var moduleNameToken = new Token(moduleNameSource);
			moduleNameToken.kind = Token.Kind.UpperCaseWord; // TODO: Detect lower-case/upper-case.
			moduleNameToken.last = moduleName.Length;
			module = new Module(scope, null, null, moduleNameToken, null, parentDefine);
			hasModules.addNode(module);
		}

		var nextSegmentIndex = pathSegmentIndex + 1;
		if (nextSegmentIndex >= pathSegments.Length)
		{
			SourceScope moduleScope;
			if (module.definition == null)
			{
				moduleScope = new SourceScope(scope);
				//moduleScope.owner = module;
				//module.definition = moduleScope;
				module.setDefinition(moduleScope);
			}
			else if (module.definition is SourceScope ms)
			{
				moduleScope = ms;
			}
			else
			{
				Console.WriteLine("ERROR - loadSourceFile: Found module who's definition is NOT a ScourceScope.");
				return;
			}

			var moduleSource = new SourceFile(filePath, File.ReadAllText(filePath), moduleScope);
			moduleScope.addSource(moduleSource);
		}
		else
		{
			Scope moduleScope;
			if (module.definition == null)
			{
				moduleScope = new Scope();
				//moduleScope.owner = module;
				//module.definition = moduleScope;
				module.setDefinition(moduleScope);
			}
			else if (module.definition is Scope ms)
			{
				moduleScope = ms;
			}
			else
			{
				Console.WriteLine("ERROR - loadSourceFile: Invalid module definition.");
				return;
			}

			// Recursively process the next segment.
			loadSourceFilesRecursive(moduleScope, filePath, pathSegments, nextSegmentIndex);
		}
	}

	// ---

	private void parse()
	{
		Console.WriteLine("...PARSING...");

		foreach (var package in this.packages)
		{
			Console.WriteLine(package.name);
			if (package.modules != null)
			{
				foreach (var module in package.modules)
				{
					parseModulesRecursive(module);
				}
			}
		}

		Console.WriteLine("---");
	}

	private void parseModulesRecursive(Module module)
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
						var node = parser.parseNode(moduleScope, null);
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

	private void resolve()
	{
		Console.WriteLine("...RESOLVING...");

		foreach (var package in this.packages)
		{
			Console.WriteLine(package.name);
			if (package.modules != null)
			{
				foreach (var module in package.modules)
				{
					module.resolve(null, null, null);
				}
			}
		}

		Console.WriteLine("---");
	}

	// ---

	public void build(string language, bool useParallel = true)
	{
		Console.WriteLine($"--- Build to {language} ---");
		Console.WriteLine($"--- Cache at '{workingCachePath}' ---");

		foreach (var package in this.packages)
		{
			this.buildPackage(language, package);
		}
		
		Console.WriteLine("---");

		if (this.mainModule != null)
		{
			Console.Write("MainModule is ");
			this.mainModule.nameToken.write();
			Console.WriteLine();
		}
	}

	private void buildPackage(string language, Package package, bool useParallel = true)
	{
		Console.WriteLine($"Building - Package '{package.name}'");

		// Find cache directory path for language.
		var cachePath = Path.Combine(workingCachePath, language);
		if (!Directory.Exists(cachePath))
		{
			Console.WriteLine($"Creating cache directory: '{cachePath}'");
			Directory.CreateDirectory(cachePath);
		}

		if (package.modules != null)
		{
			var modules = new List<Module>();

			// Gather all modules in a flat list.
			foreach (var module in package.modules)
			{
				var subModules = this.buildModulesList(module);
				if (subModules != null) modules.AddRange(subModules);
			}

			// Print out all modules being built.
			foreach (var module in modules)
			{
				Console.Write("Building - Module '");
				Console.Write(module.textPath());
				Console.WriteLine("'");
			}

			if (!useParallel)
			{
				// Build all modules in list (single-threaded).
				Console.WriteLine($"Building - Single-Threaded.");
				foreach (var module in modules) this.buildModule(language, cachePath, package, module);
			}
			else
			{
				// Build all modules in list (multi-threaded).
				var maxThreads = Environment.ProcessorCount;
				var parallelOptions = new ParallelOptions { MaxDegreeOfParallelism = maxThreads };

				Console.WriteLine($"Building - Multi-Threaded ({maxThreads} max threads)");
				Parallel.ForEach(modules, parallelOptions, m => this.buildModule(language, cachePath, package, m));
			}
		}

		Console.WriteLine("Building - Complete!");
	}

	private List<Module>? buildModulesList(Module module)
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
				var subModules = this.buildModulesList(m);
				if (subModules != null) modules.AddRange(subModules);
			}
		}

		return modules;
	}

	private void buildModule(string language, string cachePath, Package package, Module module)
	{
		var moduleScope = module.definition as Scope;
		if (moduleScope == null) return;

		// NOTE: Only write module if it has MORE than ZERO nodes.
		// NOTE: Only write module if it has MORE than just interenal modules (which will be output to their own files).
		if (moduleScope.nodes.Count > 0 && (
			moduleScope.modules == null ?
				(moduleScope.nodes.Count != 0) :
				(moduleScope.nodes.Count != moduleScope.modules.Count)
			))
		{
			this.writeModule(language, cachePath, package, module);
		}

		//// Recursively write all sub-modules.
		//if (moduleScope.modules != null)
		//{
		//	foreach (var m in moduleScope.modules)
		//	{
		//		this.buildModule(language, package, m);
		//	}
		//}
	}

	private void writeModule(string language, string cachePath, Package package, Module module)
	{
		switch (language)
		{
			// Native output.
			//case "llvm": new Builder_LLVM(cachePath, package, module); break;
			//case "wasm": new Builder_WASM(cachePath, package, module); break;

			// Low-level languages.
			case "c": new Builder_C(cachePath, package, module); break;
			//case "cc": new Builder_Cpp(cachePath, package, module); break;

			// High-level langauges.
			case "ez": new Builder_Ez(cachePath, package, module); break;
			//case "cs": new Builder_Cs(cachePath, package, module); break;
			//case "js":  new Builder_Javascript(cachePath, package, module); break;

			// Shader langauges.
			//case "glsl": new Builder_GLSL(cachePath, package, module); break;
			//case "hlsl": new Builder_HLSL(cachePath, package, module); break;

			default:
				var moduleName = module.nameToken.toText();
				Console.WriteLine($"ERROR - Failed to compile module `{moduleName}`: Invalid language option: '{language}'");
				return;
		}
	}
}
