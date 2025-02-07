using System;
using System.IO;
using System.Collections.Generic;
using Ez.Compiler_OLD.Parsing;
using Ez.Compiler_OLD.Syntax;

namespace Ez.Compiler_OLD
{
	public class Module : Node, HasScope
	{
		//public Package package { get; private set; }

		//public string directory { get; private set; }
		public string path { get; private set; }
		public string name { get; private set; }
		public string code { get; private set; }

		public Scope scope { get; private set; }

		public Module parentModule { get; private set; }
		public Dictionary<string, Module> childModules { get; private set; } = new Dictionary<string, Module>();

		// List of all modules used during compilation.
		public static List<Module> all { get; private set; } = new List<Module>();

		// ---

		public Module(string modulePath) : base(null)
		{
			// Set file info.
			this.path = modulePath;
			this.name = Path.GetFileNameWithoutExtension(modulePath);
			//this.directory = Path.GetDirectoryName(modulePath);

			//if (this.context != null)
			//{
			//	this.parentModule = context;
			//	this.parentModule.childModules.Add(this);
			//}

			// Load text from file.
			this.code = File.ReadAllText(this.path);
			this.scope = new Scope(this);

			// Add modules to all modules list.
			all.Add(this);

			// Parse code and child modules.
			this.parseCode();
			this.parseUseStatements();
		}

		// ---

		public override void parse(ref Parser parser)
		{
			parser.readNextToken();
			this.scope.parse(ref parser);
		}

		private void parseCode()
		{
			var parser = new Parser(this);

			// Add implicit use statements.
			var ezUseDefinition = new UseDefinition(this);
			ezUseDefinition.path = new WordPath("Ez");
			this.scope.useDefinitions.Add(ezUseDefinition);

			this.parse(ref parser);
		}

		private void parseUseStatements()
		{
			foreach (var useDef in this.scope.useDefinitions)
			{
				useDef.pathModule = findOrParseModule(useDef.path.asEzFilePath());
				if (useDef.pathModule == null) throw new Exception($"Failed to find or parse module ${useDef.path}");

				this.childModules[useDef.pathModule.name] = useDef.pathModule;
			}
		}

		// ---

		public override void print(int indentation)
		{
			Console.Write($"module {this.name} ");
			scope.print(indentation);
		}

		// ---

		public override void resolveTypeDefinitions() => this.scope.resolveTypeDefinitions();
		public override void resolveFuncDefinitions() => this.scope.resolveFuncDefinitions();
		public override void resolveVarDefinitions() => this.scope.resolveVarDefinitions();
		public override void resolveExpressions() => this.scope.resolveAllStatements();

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
