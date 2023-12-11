using System;
using System.IO;
using System.Collections.Generic;
using Ez.Compiler.Parsing;

namespace Ez.Compiler.Syntax
{
	public class Module : Node
	{
		//public Hash hash;
		public string path { get; private set; } // TODO: replace with Path type
		public string name { get; private set; }
		public string code { get; private set; }

		public Scope scope { get; private set; }

		public Module parentModule { get; private set; }
		public List<Module> childModules { get; private set; } = new List<Module>();

		// List of all modules used during compilation.
		public static List<Module> allModules = new List<Module>();

		public Module(Module context, string filePath) : base(context)
		{
			//hash = new Hash(name);
			path = filePath;
			name = Path.GetFileNameWithoutExtension(filePath);

			if (context != null)
			{
				parentModule = context;
				parentModule.childModules.Add(this);
			}

			if (string.IsNullOrWhiteSpace(path))
			{
				Console.WriteLine($"Failed to parse module `{name}`: Invalid path");
				return;
			}

			if (!File.Exists(path))
			{
				Console.WriteLine($"Failed to parse module `{name}`: File doesn't exist");
				return;
			}

			// Load text from file.
			code = File.ReadAllText(path);

			scope = new Scope(this);

			// Add modules to all modules list.
			allModules.Add(this);
		}

		public override void Parse(in string text, ref Parser parser)
		{
			parser.ReadNextToken(text);
			scope.Parse(text, ref parser);
		}

		public override void Print(int indentation)
		{
			scope.Print(indentation);
		}
	}
}
