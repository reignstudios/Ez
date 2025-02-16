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

	public override void resolve(Scope? scope, Scope? subScope = null)
	{
		var firstNode = this.items[0].node;
		firstNode.resolve(scope, subScope);
		subScope = getNodeScope(firstNode);
		if (scope == null) return;

		for (int i = 1; i < this.items.Count; ++i)
		{
			Console.Write(".");
			var nextNode = this.items[i].node;
			nextNode.resolve(scope, subScope);
			subScope = getNodeScope(nextNode);
			if (scope == null) break;
		}
	}

	private static Scope? getNodeScope(Node node)
	{
		if (node is Name name)
		{
			if (name.define == null)
			{
				Console.Write("ERROR: Node in sequence has null define '");
				name.token.write();
				Console.WriteLine("'");
				return null;
			}

			if (name.define is KeyDefine keyDefine && keyDefine.definition is Scope keyScope)
			{
				return keyScope;
			}
			else if (name.define is TypedDefine typedDefine && typedDefine.typeName?.define is KeyDefine typedTypeDefine && typedTypeDefine.definition is Scope typedTypeScope)
			{
				return typedTypeScope;
			}
			else
			{
				Console.WriteLine("ERROR: Node in sequence has no definition scope.");
				return null;
			}
		}
		else
		{
			Console.WriteLine("ERROR: Node in sequence is invalid type.");
			return null;
		}
	}
}
