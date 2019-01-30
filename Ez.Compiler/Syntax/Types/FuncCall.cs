using System;
using System.Collections.Generic;
using System.Text;

namespace Ez.Compiler.Syntax.Types
{
	// Represents a function call.
	public class FuncCall : Node
	{
		public int index;
		public Node self;

		public Module module;
		public Word name;

		public List<Node> arguments;

		public bool isResolved;
		public FuncDef funcDef;
	}
}
