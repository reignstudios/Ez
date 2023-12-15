using System;
using Ez.Compiler.Parsing;

namespace Ez.Compiler.Syntax
{
	public class UseDefinition : Node
	{
		public WordPath path;
		public Module pathModule;

		public bool IsResolved => (pathModule != null);

		public UseDefinition(Node context) : base(context)
		{
		}

		public override void parse(ref Parser parser)
		{
			parser.readNextToken();
			path = parseWordPath(ref parser);
			//parser.ReadNextToken();
			//SetName(parser.token.GetText(), parser.token);
		}

		public override void print(int indentation)
		{
			Console.WriteLine($"use {path}");
		}

		public override void resolve()
		{
			throw new NotImplementedException();
		}
	}
}
