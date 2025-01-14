//using System.IO;
//using System.Xml;
//using EzCompiler = Ez.Compiler.Compiler;

//using System.Reflection;

namespace Ez.Terminal
{
	static class CLI
	{
		//static void Main(string[] args)
		//{
		//	foreach (var arg in args) Console.WriteLine(arg);

		//	if (args.Length == 0)
		//	{
		//		Console.WriteLine("Ez Compiler CLI - v1.0");
		//		Console.WriteLine("");
		//		Console.WriteLine("Usage Example:");
		//		Console.WriteLine(" $ Ez <Module> <Arguments>");
		//		Console.WriteLine("");
		//		Console.WriteLine("Available Arguments:");
		//		Console.WriteLine(" -Run			Run after compile");
		//		Console.WriteLine(" -Debug		Compile for debugging");
		//		Console.WriteLine(" -Publish		Compile for release");
		//		Console.WriteLine(" -Optimize	Optimize build (default on publish)");
		//		Console.WriteLine("");
		//		return;
		//	}

		//	var mainModulePath = args[0];
		//	Console.WriteLine($"Compile: {mainModulePath}");

		//	EzCompiler.parseMainModule(mainModulePath);
		//	//EzCompiler.PrintMainModule();
		//	EzCompiler.printAllModules();
		//}

		static void Main(string[] args)
		{
			// Get command-line arguments for Ez source name.
			if (args.Length == 0)
			{
				Console.WriteLine("Please provide a file path.");
				return;
			}

			var argPath = args[0];
			Console.WriteLine($"Name - {argPath}");

			try
			{
				var workingDir = Directory.GetCurrentDirectory();
				var workingPath = Path.Combine(workingDir, argPath);
				var workingName = workingPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
				var workingFile = $"{workingName}.ez";

				if (Directory.Exists(workingPath))
				{
					Console.WriteLine("Path - is a directory.");
				}
				else if (File.Exists(workingFile))
				{
					Console.WriteLine("Path - is a file.");
				}
				else
				{
					Console.WriteLine($"Path - does not exist.");
					return; // End compilation.
				}

				Console.WriteLine("----------");
				var packageFileNames = Directory.GetFiles(workingDir, "*.ez", SearchOption.AllDirectories);
				var packageModuleNames = new List<string>(packageFileNames);
				for (int i = 0; i < packageFileNames.Length; i++)
				{
					var relativePath = Path.GetRelativePath(workingDir, packageFileNames[i]);
					packageModuleNames[i] = Path.ChangeExtension(relativePath, null).Replace('.', Path.DirectorySeparatorChar); // Remove `.ez`	but keep full path.
					Console.WriteLine($".. {relativePath}");
					Console.WriteLine($"-> {packageModuleNames[i]}\n");
				}
				Console.WriteLine("----------");

				var package = new Package(null, Path.GetFileName(workingDir));
				for (int i = 0; i < packageFileNames.Length; i++)
				{
					var pathSegments = packageModuleNames[i].Split(Path.DirectorySeparatorChar);
					BuildDefineTree(package, packageFileNames[i], pathSegments, 0);
					//foreach (var pathSegment in pathSegments)
					//{
					//	Console.WriteLine(pathSegment);
					//}
					//Console.WriteLine("---");
				}
				Console.WriteLine("----------");
				package.write();

				//var package = new Package(null, Path.GetFileName(workingDir)); // TODO: Get package name from Config file or working directory name.
				//Console.WriteLine("========== ========== ==========");
				//package.findDefines(workingDir);
				//Console.WriteLine("---------- ---------- ----------");
				//package.write();
				//Console.WriteLine("!!!!!!!!!! !!!!!!!!!! !!!!!!!!!!");
			}
			catch (Exception ex)
			{
				Console.WriteLine($"An error occurred: {ex.Message}");
			}
		}

		private static void BuildDefineTree(SourceDefine currentDefine, string filePath, string[] pathSegments, int pathSegmentIndex)
		{
			// Find or create the module for this segment.
			var currentSegment = pathSegments[pathSegmentIndex];
			var subModuleName = currentSegment.Split('-')[0];
			var subModule = currentDefine.modules.FirstOrDefault(m => string.Equals(m.name, subModuleName));
			if (subModule == null)
			{
				subModule = new Module(currentDefine, subModuleName);
				currentDefine.modules.Add(subModule);
			}

			var nextSegmentIndex = pathSegmentIndex + 1;
			if (nextSegmentIndex >= pathSegments.Length)
			{
				var source = new Source(filePath, currentSegment);
				subModule.sources.Add(source);
			}
			else
			{
				// Recursively process the next segment.
				BuildDefineTree(subModule, filePath, pathSegments, nextSegmentIndex);
			}
		}
	}

	// ---

	public interface IStatement
	{
		public Context? context { get; }
	}

	public interface IContext
	{
		// Owners
		public List<Statement> statements { get; }

		// References
		public List<Module> modules { get; }
		public List<TypeDef> typeDefs { get; }
		public List<FuncDef> funcDefs { get; }
		public List<VarDef> varDefs { get; }
	}

	public abstract class Statement : IStatement
	{
		public Context? context { get; private set; }
		public int index = -1;

		public Statement(Context? context)
		{
			this.context = context;
			if (context != null)
			{
				this.index = context.statements.Count;
				context.statements.Add(this);
			}
		}
	}

	public abstract class Context : Statement, IContext
	{
		// Owners
		public List<Statement> statements { get; private set; }

		// References
		public List<Module> modules { get; private set; }
		public List<TypeDef> typeDefs { get; private set; }
		public List<FuncDef> funcDefs { get; private set; }
		public List<VarDef> varDefs { get; private set; }

		public Context(Context? context) : base(context)
		{
			this.statements = new List<Statement>();

			this.modules = new List<Module>();
			this.typeDefs = new List<TypeDef>();
			this.funcDefs = new List<FuncDef>();
			this.varDefs = new List<VarDef>();
		}
	}

	public abstract class SourceContext : Context
	{
		public List<Source> sources;

		//private static readonly char[] SplitChars = { '-', '.' };

		public SourceContext(Context? context) : base(context)
		{ 
			this.sources = new List<Source>();
		}

		public void findDefines(string workingDir)
		{
			var ezFiles = Directory.GetFiles(workingDir, "*.ez", SearchOption.TopDirectoryOnly);

			foreach (var ezFile in ezFiles)
			{
				var fullName = Path.GetFileNameWithoutExtension(ezFile);
				var subNames = fullName.Split('.');
				var firstName = subNames[0].Split('-')[0];
				var lastName = subNames[subNames.Length - 1];

				var module = this.findModule(firstName);
				var source = new Source(ezFile, lastName);
				//var module = new Module(this, source.name);
				if (module == null)
				{
					module = new Module(this, firstName);
					this.statements.Add(module);
					this.modules.Add(module);

					Console.WriteLine($"NEW: {firstName} .. {lastName}");
				}
				else Console.WriteLine($"old: {firstName} .. {lastName}");
				module.sources.Add(source);

				var ezDefineName = Path.GetFileNameWithoutExtension(ezFile);
				var ezDefineDir = Path.Combine(workingDir, ezDefineName);
				if (Directory.Exists(ezDefineDir))
				{
					module.findDefines(ezDefineDir);
				}
			}
		}

		public Module? findModule(string name)
		{
			foreach (var module in this.modules)
			{
				if (string.Equals(module.name, name)) return module;
			}

			return null;
		}
	}

	public class Source
	{
		public string path;
		public string name;
		public string text;

		public Source(string path, string name) : base()
		{
			this.path = path;
			this.name = name;
			this.text = File.ReadAllText(path);
		}
	}

	// ---

	interface IDefine
	{
		public string name { get; }
	}

	public class Define : Statement, IDefine
	{
		public string name { get; private set; }

		public Define(Context? context, string name) : base(context)
		{
			this.name = name;
		}
	}

	public class ContextDefine : Context, IDefine
	{
		public string name { get; private set; }

		public ContextDefine(Context? context, string name) : base(context)
		{
			this.name = name;
		}
	}

	public class SourceDefine : SourceContext, IDefine
	{
		public string name { get; private set; }

		public SourceDefine(Context? context, string name) : base(context)
		{
			this.name = name;
		}

		public virtual void write(string tabStr = "")
		{
			if (this.sources.Count > 0)
			{
				foreach (var source in this.sources)
				{
					Console.WriteLine($"{tabStr}\t/{source.name}.ez");
					//Console.WriteLine(source.text);
					//Console.WriteLine("---");
				}
			}

			if (this.modules.Count > 0)
			{
				var subTabStr = tabStr + "\t";
				foreach (var module in this.modules)
				{
					module.write(subTabStr);
				}
			}
		}
	}

	// ---

	public class Module : SourceDefine
	{
		public Module(Context? context, string name) : base(context, name) { }

		public override void write(string tabStr = "")
		{
			Console.WriteLine($"{tabStr}{this.name}: Module {{");
			base.write(tabStr);
			Console.WriteLine($"{tabStr}}}");
		}
	}

	public class Package : SourceDefine
	{
		public Package(Context? context, string name) : base(context, name) { }

		public override void write(string tabStr = "")
		{
			Console.WriteLine($"{tabStr}{this.name}: Package {{");
			base.write(tabStr);
			Console.WriteLine($"{tabStr}}}");
		}
	}

	public class TypeDef : SourceDefine
	{
		public TypeDef(Context? context, string name) : base(context, name) { }
	}

	public class FuncDef : ContextDefine
	{
		public FuncDef(Context? context, string name) : base(context, name) { }
	}

	public class VarDef : Define
	{
		public VarDef(Context? context, string name) : base(context, name) { }
	}
}
