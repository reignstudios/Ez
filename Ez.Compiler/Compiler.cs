namespace Ez.Compiler;

using System;
using System.IO;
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
				loadSourceFile(package, packageFileNames[i], pathSegments, 0);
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

	private static void loadSourceFile(HasModules context, string filePath, string[] pathSegments, int pathSegmentIndex)
	{
		// Recursively find and create Module definitions per filepath.

		// Find or create the module for this segment.
		var moduleName = pathSegments[pathSegmentIndex].Split('-')[0]; // Namespace by filename text BEFORE hypen.
		var module = context.modules?.FirstOrDefault(m => m.nameToken.isText(moduleName));
		if (module == null)
		{
			var moduleNameSource = new Source(moduleName);
			var moduleNameToken = new Token(moduleNameSource);
			moduleNameToken.kind = Token.Kind.UpperCaseWord; // TODO: Detect lower-case/upper-case.
			moduleNameToken.last = moduleName.Length;
			module = new Module(null, null, moduleNameToken);
			context.add(module);
		}

		var nextSegmentIndex = pathSegmentIndex + 1;
		if (nextSegmentIndex >= pathSegments.Length)
		{
			var source = new SourceFile(filePath, File.ReadAllText(filePath), module);
			module.addSource(source);
		}
		else
		{
			// Recursively process the next segment.
			loadSourceFile(module, filePath, pathSegments, nextSegmentIndex);
		}
	}

	// ---

	public static void parse()
	{
		Console.WriteLine("...");

		foreach (var package in packages)
		{
			Console.WriteLine(package.name);
			if (package.modules != null)
			{
				foreach (var module in package.modules)
				{
					parseDefineSources(module);
				}
			}
		}

		Console.WriteLine("!!!");
	}

	private static void parseDefineSources(SourceDefine define)
	{
		Console.Write("  ");
		define.nameToken.write();
		Console.WriteLine();

		// Parse all sources.
		foreach (var source in define.sources)
		{
			Console.WriteLine($"    `{source.path}`");

			var parser = new Parser(source);
			//var statements = new List<Statement>();
			while (!parser.isDone)
			{
				var statement = parser.parseStatement();
				if (statement != null) { define.add(statement); }
			}
			//define.setStatements(statements);
		}

		// Recursively parse sub modules.
		if (define.modules != null)
		{
			foreach (var module in define.modules)
			{
				parseDefineSources(module);
			}
		}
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

	public static void printTabs(int tabCount)
	{
		for (int i = 0; i < tabCount; i++)
		{
			//Console.Write('\t');
			Console.Write("    ");
		}
	}
}
