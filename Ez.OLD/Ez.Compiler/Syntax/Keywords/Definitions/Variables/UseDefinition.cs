using System;
using Ez.Compiler_OLD.Parsing;

namespace Ez.Compiler_OLD.Syntax
{
	public class UseDefinition : Node
	{
		public WordPath path;
		public Module pathModule;

		public bool IsResolved => (pathModule != null);
		
		// ---

		public UseDefinition(HasScope context) : base(context)
		{
		}

		// ---

		public override void parse(ref Parser parser)
		{
			parser.readNextToken();
			this.path = parser.parseWordPath();
			//parser.ReadNextToken();
			//setName(parser.token.GetText(), parser.token);
		}

		// ---

		public override void print(int indentation)
		{
			Console.WriteLine($"use {this.path}");
		}

		// ---

		//public void resolveModule()
		//{
		//	foreach (var module in Module.all)
		//	{
		//		if (string.Equals(module.path, this.path.ToString()))
		//		{
		//			pathModule = module;
		//			return;
		//		}
		//	}
		//}
	}
}
