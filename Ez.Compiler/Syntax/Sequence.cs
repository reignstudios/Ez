namespace Ez;

using System;
using System.Collections.Generic;

public class Sequence : Node
{
	public struct Item
	{
		public Token? token;
		public Node node;
	}

	public List<Item> items;

	public Sequence() : base()
	{
		this.items = new List<Item>();
	}

	public override void resolve(Scope? scope, bool lookUp = true)
	{
		//Console.WriteLine("Resolve Sequence");

		this.items[0].node.resolve(scope);
		scope = tryGetNodeScope(scope, this.items[0].node);
		
		for (int i = 1; i < this.items.Count; ++i)
		{
			this.items[i].node.resolve(scope, false);
			scope = tryGetNodeScope(scope, this.items[i].node);
		}
	}

	private static Scope? tryGetNodeScope(Scope? scope, Node node)
	{
		if (node is KeyType keyType && keyType.definition is Scope nodeScope)
		{
			return nodeScope;
		}

		return scope;
	}
}
