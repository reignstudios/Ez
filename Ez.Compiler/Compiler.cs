namespace Ez;

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using static Ez.Compiler;

public class Compiler
{
	public static List<Package> packages = new List<Package>();
	public static Module? mainModule; // !

	private static string workingPath = "";
	private static string workingCachePath = "";
	private static string workingBuildPath = "";

	internal static TypeDefine? literalType_Integer;
	internal static TypeDefine? literalType_Number;
	internal static TypeDefine? literalType_Text;

	// ---

	public enum Language { C, Ez }

	// ---

	private enum Stage { Load, Parse, Resolve, Build, Link, Run }
	private static Stage stage;
	internal static bool hasError;

	internal static void startError()
	{
		hasError = true;

		switch (stage)
		{
			case Stage.Load: Console.Write("LOAD"); break;
			case Stage.Parse: Console.Write("PARSE"); break;
			case Stage.Resolve: Console.Write("RESOLVE"); break;
			case Stage.Build: Console.Write("BUILD"); break;
			case Stage.Link: Console.Write("LINK"); break;
			case Stage.Run: Console.Write("RUN"); break;
		}

		Console.Write(" ERROR: ");
	}

	internal static void writeError(int number) { Console.Write(number); }
	internal static void writeError(float number) { Console.Write(number); }
	internal static void writeError(char character) { Console.Write(character); }
	internal static void writeError(string message) { Console.Write(message); }
	internal static void writeError(in Token token)
	{
		Console.Write('`');
		token.write();
		Console.Write("` (line ");
		Console.Write(token.line);
		if (token.source is SourceFile sourceFile)
		{
			Console.Write(" - '");
			Console.Write(sourceFile.name);
			Console.Write('\'');
		}
		Console.Write(')');
	}

	internal static void writeErrorLine(int number) { Console.WriteLine(number); }
	internal static void writeErrorLine(float number) { Console.WriteLine(number); }
	internal static void writeErrorLine(char character) { Console.WriteLine(character); }
	internal static void writeErrorLine(string message) { Console.WriteLine(message); }
	internal static void writeErrorLine(in Token token)
	{
		writeError(token);
		Console.WriteLine();
	}

	// ---

	private static string[] getEzFiles(string path)
	{
		if (string.IsNullOrEmpty(workingCachePath))
		{
			startError();
			writeErrorLine("Failed to get Ez Files: Empty working cache path.");
			return new string[0];
		}

		// This will find all Ez files INCLUDING the ones output in the local cache directory.
		//return Directory.GetFiles(path, "*.ez", SearchOption.AllDirectories);

		// This will find all Ez files EXCLUDING the ones output in the local cache directory.
		//var cachePath = Path.Combine(path, ".ez");
		return Directory
			.EnumerateFiles(path, "*.ez", SearchOption.AllDirectories)
			.Where(path => !path.StartsWith(workingCachePath)) // Exclude `.ez` cache path.
			.ToArray();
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
		workingCachePath = Path.Combine(path, ".ez");
		workingBuildPath = Path.Combine(workingCachePath, "bin");

		// Ensure we have a cache directory.
		if (!Directory.Exists(workingCachePath))
		{
			Console.WriteLine($"Creating cache directory: '{workingCachePath}'");
			Directory.CreateDirectory(workingCachePath);
		}

		// Ensure we have a build directory.
		if (!Directory.Exists(workingBuildPath))
		{
			Console.WriteLine($"Creating build directory: '{workingBuildPath}'");
			Directory.CreateDirectory(workingBuildPath);
		}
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

	public static void addPackage(string path)
	{
		try
		{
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

			if (!Directory.Exists(path))
			{
				startError();
				writeErrorLine("Failed to add package: Path must be a directory.");
				return;
			}

			var pathDirectory = path; // HACK TODO: Remove once we know this is the right direction!
			Console.WriteLine("----------");

			var pathName = Path.GetFileNameWithoutExtension(path);
			if (string.IsNullOrEmpty(pathName))
			{
				startError();
				writeErrorLine("Failed to add package: Path name is invalid.");
				return;
			}

			var packageNameToken = newNameSourceToken(pathName);
			var packageKeyToken = newNameSourceToken("package");

			var package = new Package(packageKeyToken, packageNameToken, path);
			package.setDefinition(new Scope());

			var packageFileNames = getEzFiles(pathDirectory);
			var packageModuleNames = new List<string>(packageFileNames);

			for (int i = 0; i < packageFileNames.Length; i++)
			{
				var relativePath = Path.GetRelativePath(pathDirectory, packageFileNames[i]);
				packageModuleNames[i] = Path.ChangeExtension(relativePath, null).Replace('.', Path.DirectorySeparatorChar); // Remove `.ez`	but keep full path.
				Console.WriteLine($">> {packageModuleNames[i]}");
				Console.WriteLine($":: {relativePath}");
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
				loadSourceFilesRecursive(package, packageFileNames[i], pathSegments, 0);
			}

			packages.Add(package);
		}
		catch (Exception ex)
		{
			startError();
			writeError($"Exception: {ex.Message}");
		}
	}

	public static void findEzTypes(Package package)
	{
		var ezModule = package.findModule("Ez");
		if (ezModule != null)
		{
			literalType_Integer = ezModule.findTypeDefine("Integer");
			literalType_Number = ezModule.findTypeDefine("Number");
			literalType_Text = ezModule.findTypeDefine("Text");
		}
	}

	public static void findMain(string mainName)
	{
		var workingPackage = packages[packages.Count - 1];
		if (workingPackage.definition is Scope moduleScope && moduleScope.modules != null)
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

	private static Token newNameSourceToken(string name)
	{
		var moduleNameSource = new Source(name);
		var moduleNameToken = new Token(moduleNameSource);
		moduleNameToken.kind = Token.Kind.UpperCaseWord; // TODO: Detect lower-case/upper-case.
		moduleNameToken.last = name.Length;
		return moduleNameToken;
	}

	private static void loadSourceFilesRecursive(Module ownModule, string path, string[] pathSegments, int pathSegmentIndex)
	{
		// Recursively find and create Module definitions per path.

		var ownScope = ownModule.definition as Scope;
		if (ownScope == null)
		{
			startError();
			writeErrorLine("loadSourceFilesRecursive: Definition is NOT a scope.");
			return;
		}

		// Find or create the module for this segment.
		var moduleName = pathSegments[pathSegmentIndex].Split('-')[0]; // Namespace by filename text BEFORE hypen.
		var module = ownScope.modules?.FirstOrDefault(m => m.nameToken.isText(moduleName));
		if (module == null)
		{
			var moduleNameToken = newNameSourceToken(moduleName);
			var moduleKeyToken = newNameSourceToken("module");
			module = new Module(ownModule, ownModule, ownScope, moduleKeyToken, null, moduleNameToken, null, null);
			module.setDefinition(new SourceScope());
			ownScope.addNode(module);
		}

		// Do next load recurvise step.
		var nextSegmentIndex = pathSegmentIndex + 1;
		if (nextSegmentIndex >= pathSegments.Length)
		{
			loadModuleSourceFiles(module, path);
		}
		else
		{
			// Recursively process the next segment.
			loadSourceFilesRecursive(module, path, pathSegments, nextSegmentIndex);
		}
	}

	private static void loadModuleSourceFiles(Module module, string path)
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
		//	startError();
		//	writeErrorLine("loadModuleSourceFiles: Found module who's definition is NOT a ScourceScope.");
		//	return;
		//}

		var moduleScope = module.definition as SourceScope;
		if (moduleScope == null)
		{
			startError();
			writeErrorLine("loadModuleSourceFiles: Found module who's definition is NOT a ScourceScope.");
			return;
		}

		var moduleSource = new SourceFile(path, File.ReadAllText(path), moduleScope);
		moduleScope.addSource(moduleSource);
	}

	// ---

	public static bool parse()
	{
		stage = Stage.Parse;

		Console.WriteLine();
		Console.WriteLine("...PARSING...");

		foreach (var package in packages)
		{
			if (!parseModulesRecursive(package)) return false;
		}

		Console.WriteLine("---");

		return true;
	}

	private static bool parseModulesRecursive(Module module)
	{
		// Write module names.
		if (module is Package) Console.Write(".. PACKAGE ");
		Console.WriteLine(module.textPath());

		// Parse all sources.
		if (module.definition is Scope moduleScope)
		{
			if (module.definition is SourceScope moduleSourceScope)
			{
				foreach (var source in moduleSourceScope.sourceFiles)
				{
					Console.Write("- ");
					Console.WriteLine(source.path);

					var parser = new Parser(source);
					while (!parser.isDone)
					{
						var node = parser.parseNode(module, module, moduleScope);
						if (node != null) moduleSourceScope.addNode(node);

						if (hasError) return false;
					}

					if (hasError) return false;
				}
			}

			// Recursively parse sub modules.
			if (moduleScope.modules != null)
			{
				foreach (var m in moduleScope.modules)
				{
					parseModulesRecursive(m);

					if (hasError) return false;
				}
			}
		}
		else
		{
			startError();
			writeError("Failed to parse Module '");
			writeError(module.nameToken);
			writeErrorLine("': Invalid definition.");
			return false;
		}

		return true;
	}

	// ---

	public static bool resolve()
	{
		stage = Stage.Resolve;

		Console.WriteLine();

		if (!resolveStructure()) return false;
		if (!resolveStatements()) return false;
		
		Console.WriteLine("---");

		return true;
	}

	private static bool resolveStructure()
	{
		Console.WriteLine("...RESOLVING (STRUCTURE)...");

		foreach (var package in packages)
		{
			if (package.definition is not Scope packageScope)
			{
				startError();
				writeError("Failed to resolve Package structure: scope is not Scope - ");
				writeErrorLine(package.nameToken);
				return false;
			}

			package.resolveStructure(package, packageScope);

			if (hasError) return false;
		}

		return true;
	}

	private static bool resolveStatements()
	{
		Console.WriteLine("...RESOLVING (FUNCTIONS)...");

		foreach (var package in packages)
		{
			if (package.definition is not Scope packageScope)
			{
				startError();
				writeError("Failed to resolve Package statements: scope is not Scope - ");
				writeErrorLine(package.nameToken);
				return false;
			}

			package.resolveStatements(package, packageScope, null, null);

			if (hasError) return false;
		}

		return true;
	}

	// ---

	public static bool build(Language language, BuildMode mode, bool writeFiles, bool buildFiles, bool useParallel)
	{
		stage = Stage.Build;

		if (!writeFiles && !buildFiles)
		{
			Console.WriteLine("--- Build Skipped ---");
			return true;
		}

		Console.WriteLine($"--- Build to {language} ---");

		// Setup cache directory path for language.
		var cachePath = setupLanguageCachePath(language); // TODO: Handle per-module in the future.

		// Gather all modules in a flat list.
		var buildModules = new List<Module>();
		foreach (var package in packages)
		{
			Console.Write("--- Package '");
			package.nameToken.write();
			Console.WriteLine("' ---");

			var packagesModules = buildModulesList(package);
			if (packagesModules == null)
			{
				startError();
				writeErrorLine("Failed to build package: No modules.");
				return false;
			}

			// Sort used modules.
			foreach (var module in packagesModules)
			{
				Console.Write("--- SORT ");
				module.nameToken.write();
				Console.WriteLine(" ---");

				//module.sortUsed_Quick();
				//module.sortUsed_Insertion();
				module.sortUsed_Bubble();

				if (hasError) return false;
			}

			//// Print out all modules being built.
			//foreach (var module in packagesModules)
			//{
			//	Console.Write("Building - Module '");
			//	Console.Write(module.textPath());
			//	Console.WriteLine("'");
			//}

			if (!useParallel)
			{
				// Build all modules in list (single-threaded).
				Console.WriteLine($"--- Building: Single-Threaded ---");
				
				if (writeFiles)
				{
					foreach (var module in packagesModules)
					{
						if (!hasError) writeModule(language, cachePath, module);
						else return false;
					}
				}

				if (buildFiles)
				{
					foreach (var module in packagesModules)
					{
						if (!hasError) buildModule(language, cachePath, module, mode);
						else return false;
					}
				}
			}
			else
			{
				// Build all modules in list (multi-threaded).
				var maxThreads = Environment.ProcessorCount;
				var parallelOptions = new ParallelOptions { MaxDegreeOfParallelism = maxThreads };

				Console.WriteLine($"--- Building: Multi-Threaded ({maxThreads} max threads) ---");
				if (writeFiles)
				{
					Parallel.ForEach(packagesModules, parallelOptions, m => writeModule(language, cachePath, m));

					if (hasError)
					{
						startError();
						writeErrorLine("--- Building: WRITE FAILED ---");
						return false;
					}
				}

				if (buildFiles)
				{
					Parallel.ForEach(packagesModules, parallelOptions, m => buildModule(language, cachePath, m, mode));

					if (hasError)
					{
						startError();
						writeErrorLine("--- Building: BUILD FAILED ---");
						return false;
					}
				}
			}

			buildModules.AddRange(packagesModules);
		}

		if (hasError)
		{
			startError();
			writeErrorLine("--- Building: FAILED ---");
			return false;
		}

		// Link all built modules into final executable.
		if (buildFiles)
		{
			Console.WriteLine("--- Building: Linking ---");
			linkModules(language, cachePath, buildModules, mode);
		}

		Console.WriteLine("--- Building: Complete! ---");

		if (mainModule != null)
		{
			Console.Write("MainModule is ");
			mainModule.nameToken.write();
			Console.WriteLine();
		}

		return true;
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

	private static void writeModule(Language language, string cachePath, Module module)
	{
		var moduleScope = module.definition as Scope;
		if (moduleScope == null) return;

		if (isModuleBuildable(moduleScope))
		{
			switch (language)
			{
				case Language.C: new Builder_C(cachePath, module); break;
				case Language.Ez: new Builder_Ez(cachePath, module); break;
				default:
					startError();
					writeError("Failed to write module `");
					writeError(module.nameToken);
					writeError("`: Invalid language option '");
					writeError(language.ToString());
					writeErrorLine("'");
					return;
			}
		}
	}

	private static void buildModule(Language language, string cachePath, Module module, BuildMode mode)
	{
		var moduleScope = module.definition as Scope;
		if (moduleScope == null) return;

		if (isModuleBuildable(moduleScope))
		{
			switch (language)
			{
				case Language.C: Builder_C_GCC.buildModuleLibrary(cachePath, module, mode); break;
				default:
					startError();
					writeError("Failed to build module `");
					writeError(module.nameToken);
					writeError("`: Invalid language option '");
					writeError(language.ToString());
					writeErrorLine("'");
					return;
			}
		}
	}

	private static void linkModules(Language language, string cachePath, List<Module> modules, BuildMode mode)
	{
		stage = Stage.Link;

		if (mainModule == null)
		{
			startError();
			writeErrorLine("Failed to link: No main module.");
			return;
		}

		var buildPath = executableBuildPath();

		var linkModules = new List<Module>();
		foreach (var module in modules)
		{
			var moduleScope = module.definition as Scope;
			if (moduleScope == null) continue;
			
			if (isModuleBuildable(moduleScope)) linkModules.Add(module);
		}

		switch (language)
		{
			case Language.C: Builder_C_GCC.linkModulesToExecutable(cachePath, buildPath, linkModules, mode); break;
			default:
				startError();
				writeError("Failed to link executable: Invalid language option '");
				writeError(language.ToString());
				writeErrorLine("'");
				return;
		}
	}

	// ---

	public static void run()
	{
		try
		{
			using (var process = new Process())
			{
				// Get program path.
				var buildPath = executableBuildPath();
				Console.Write("--- Running: ");
				Console.Write(buildPath);
				Console.WriteLine(" ---");

				// Set process info.
				process.StartInfo = new ProcessStartInfo
				{
					FileName = buildPath,
					Arguments = "",
					UseShellExecute = false, // Required for redirecting output.
					RedirectStandardOutput = true, // Capture the output.
					RedirectStandardError = true,  // Capture errors.
					CreateNoWindow = true // Don't show command window.
				};

				// Event handlers for output (async reading).
				process.OutputDataReceived += (sender, e) =>
				{
					if (e.Data != null)
					{
						Console.WriteLine(e.Data);
					}
				};
				process.ErrorDataReceived += (sender, e) =>
				{
					if (e.Data != null)
					{
						startError();
						writeErrorLine(e.Data);
					}
				};

				// Start process.
				process.Start();
				process.BeginOutputReadLine();
				process.BeginErrorReadLine();
				process.WaitForExit();
			}
		}
		catch (Exception ex)
		{
			startError();
			writeError("Failed to Run build: ");
			writeErrorLine(ex.Message);
		}
	}
}
