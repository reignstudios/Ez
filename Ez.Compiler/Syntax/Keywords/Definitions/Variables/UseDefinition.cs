using System;
using Ez.Compiler.Parsing;

namespace Ez.Compiler.Syntax
{
	public class UseDefinition : Definition
	{
		public WordPath path;
		public Module pathModule;

		public bool IsResolved => (pathModule != null);

		public UseDefinition(Node context, int index) : base(context, index)
		{
		}

		public override void Parse(in string code, ref Parser parser)
		{
			parser.ReadNextToken(code);
			path = ParseWordPath(code, ref parser);
			//parser.ReadNextToken(code);
			//SetName(parser.token.GetText(code), parser.token);
		}

		public override void Print(int indentation)
		{
			Console.WriteLine($"use {path}");
		}
	}
}
