using System;
using System.IO;
using System.Collections.Generic;
using Ez.Compiler.Parsing;
using Ez.Compiler.Syntax;

namespace Ez.Compiler
{
	public class Module : Node, HasScope
	{
		public string directory { get; private set; }
		public string path { get; private set; }
		public string name { get; private set; }
		public string code { get; private set; }

		public Scope scope { get; private set; }

		public Module parentModule { get; private set; }
		public List<Module> childModules { get; private set; } = new List<Module>();

		// List of all modules used during compilation.
		public static List<Module> all { get; private set; } = new List<Module>();

		// ---

		public Module(string modulePath) : base(null)
		{
			// Set file info.
			path = modulePath;
			name = Path.GetFileNameWithoutExtension(modulePath);
			directory = Path.GetDirectoryName(modulePath);

			//if (context != null)
			//{
			//	parentModule = context;
			//	parentModule.childModules.Add(this);
			//}

			// Load text from file.
			code = File.ReadAllText(path);
			scope = new Scope(this);

			// Add modules to all modules list.
			all.Add(this);

			// Parse code and child modules.
			parseCode();
			parseChildren();
		}

		// ---

		public override void parse(ref Parser parser)
		{
			parser.readNextToken();
			scope.parse(ref parser);
		}

		private void parseCode()
		{
			var parser = new Parser(this);

			// Add implicit use statements.
			var ezUseDefinition = new UseDefinition(this);
			ezUseDefinition.path = new WordPath("Ez");
			scope.useDefinitions.Add(ezUseDefinition);

			parse(ref parser);
		}

		private void parseChildren()
		{
			foreach (var useDef in scope.useDefinitions)
			{
				var childModule = findOrParseModule(useDef.path.asEzFilePath());
				childModules.Add(childModule);
			}
		}

		// ---

		public override void print(int indentation)
		{
			Console.Write($"module {name} ");
			scope.print(indentation);
		}

		// ---

		public override void resolveTypeDefinitions() => scope.resolveTypeDefinitions();
		public override void resolveFuncDefinitions() => scope.resolveFuncDefinitions();
		public override void resolveVarDefinitions() => scope.resolveVarDefinitions();
		public override void resolveExpressions() => scope.resolveAllStatements();

		// ---

		private static Module findOrParseModule(string modulePath)
		{
			// Check path is valid.
			if (string.IsNullOrWhiteSpace(modulePath))
			{
				throw new Exception($"Failed to parse module `{modulePath}`: Invalid path");
			}

			// Find file in import paths.
			var fileExists = false;
			var absolutePath = "";
			//if (isMainModule)
			//{
			//	absolutePath = modulePath;
			//	fileExists = File.Exists(modulePath);
			//	Console.WriteLine($"MAIN: {absolutePath}");
			//}
			//else
			{
				foreach (var importPath in Compiler.importPaths)
				{
					absolutePath = $"{importPath}/{modulePath}";
					if (File.Exists(absolutePath))
					{
						fileExists = true;
						break;
					}
				}
			}

			if (!fileExists)
			{
				throw new Exception($"Failed to parse module `{absolutePath}`: File doesn't exist");
			}

			// First try to find a module with the same path.
			foreach (var module in all)
			{
				if (module.path == absolutePath)
				{
					return module;
				}
			}

			// Otherwise we should parse the module and add it.
			var newModule = new Module(absolutePath);
			Console.WriteLine($"-- NEW MODULE: {absolutePath}");
			return newModule;
		}
	}
}
