namespace Ez;

using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

public class Compiler
{
	public List<Package> packages = new List<Package>();
	public Module? mainModule; // !
	private string workingDir;
	private string workingCacheDir;

	public Compiler(string directory)
	{
		this.workingDir = directory;

		// Ensure we have a cache directory.
		workingCacheDir = Path.Combine(directory, ".ez");
		if (!Directory.Exists(workingCacheDir))
		{
			Directory.CreateDirectory(workingCacheDir);
		}

		// TODO: Load "last run" configuration and use it to avoid re-compiling unchanged files.
	}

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
			//var workingDir = Directory.GetCurrentDirectory();
			var workingMainPath = Path.Combine(this.workingDir, mainName);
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

			var package = new Package(Path.GetFileName(workingDir));
			var packageFileNames = Directory.GetFiles(workingDir, "*.ez", SearchOption.AllDirectories);
			var packageModuleNames = new List<string>(packageFileNames);

			for (int i = 0; i < packageFileNames.Length; i++)
			{
				var relativePath = Path.GetRelativePath(workingDir, packageFileNames[i]);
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
			var moduleNameSource = new Source(moduleName);
			var moduleNameToken = new Token(moduleNameSource);
			moduleNameToken.kind = Token.Kind.UpperCaseWord; // TODO: Detect lower-case/upper-case.
			moduleNameToken.last = moduleName.Length;
			module = new Module(scope, null, null, moduleNameToken, null, null);
			hasModules.addNode(module);
		}

		var nextSegmentIndex = pathSegmentIndex + 1;
		if (nextSegmentIndex >= pathSegments.Length)
		{
			SourceScope moduleScope;
			if (module.definition == null)
			{
				moduleScope = new SourceScope(scope);
				moduleScope.owner = module;
				module.definition = moduleScope;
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
				moduleScope.owner = module;
				module.definition = moduleScope;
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
						var node = parser.parseNode(moduleScope);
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
					module.resolve(null, null);
				}
			}
		}

		Console.WriteLine("---");
	}

	// ---

	public void build()
	{
		foreach (var package in this.packages)
		{
			this.printPackage(workingCacheDir, package);
		}

		if (this.mainModule != null)
		{
			Console.WriteLine("---");
			Console.Write("MainModule is ");
			this.mainModule.nameToken.write();
			Console.WriteLine();
		}
	}

	private void printPackage(string cacheDir, Package package)
	{
		Console.WriteLine($"--- {package.name} ---");
		//Console.Write(" {");

		Console.WriteLine($"Cache Directory: {cacheDir}");

		if (package.modules != null)
		{
			foreach (var module in package.modules)
			{
				this.printModule(cacheDir, package, module);
			}
		}

		Console.WriteLine();
		//Console.WriteLine('}');
	}

	private void printModule(string cacheDir, Package package, Module module)
	{
		if (module.definition is Scope moduleScope)
		{
			// NOTE: Only write module if it has MORE than just interenal modules (which will be output to their own files).
			if (moduleScope.nodes.Count > 0 && (
				moduleScope.modules == null ?
					(moduleScope.nodes.Count != 0) :
					(moduleScope.nodes.Count != moduleScope.modules.Count)
				))
			{
				// Write module to output file.
				var outputFileName = package.name + '_' + module.textPath() + ".c";
				var outputFilePath = Path.Combine(cacheDir, outputFileName);
		
				Console.WriteLine(outputFileName);

				using (var fileStream = new FileStream(outputFilePath, FileMode.Create, FileAccess.Write))
				{
					using (StreamWriter writer = new StreamWriter(fileStream))
					{
						var builder = new Builder_C(writer);
						builder.printModule(module, 0);
					}
				}
			}

			// Recursively write all sub-modules.
			if (moduleScope.modules != null)
			{
				foreach (var m in moduleScope.modules)
				{
					this.printModule(cacheDir, package, m);
				}
			}
		}
	}
}
