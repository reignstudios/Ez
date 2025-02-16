namespace Ez;

using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

public static class Compiler
{
	public static List<Package> packages = new List<Package>();
	public static Module? mainModule;

	public static void compile(string mainName)
	{
		try
		{
			var workingDir = Directory.GetCurrentDirectory();
			var workingMainPath = Path.Combine(workingDir, mainName);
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
						mainModule = module;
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

	private static void loadSourceFilesRecursive(HasModules hasModules, string filePath, string[] pathSegments, int pathSegmentIndex)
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
				moduleScope = new Scope();//(scope);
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

	public static void parse()
	{
		Console.WriteLine("...PARSING...");

		foreach (var package in packages)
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

	public static void resolve()
	{
		Console.WriteLine("...RESOLVING...");

		foreach (var package in packages)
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

	public static void print()
	{
		foreach (var package in packages)
		{
			var builder = new Builder();
			builder.printPackage(package);
			//package.print();
		}

		if (mainModule != null)
		{
			Console.Write("MainModule is ");
			mainModule.nameToken.write();
			Console.WriteLine();
		}
	}
}
