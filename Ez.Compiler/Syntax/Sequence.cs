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

	public override void resolveStructure(Module? ownModule, Scope? scope, bool findName = false)
	{
		var firstNode = this.items[0].node;
		firstNode.resolveStructure(ownModule, scope);

		for (int i = 1; i < this.items.Count; ++i)
		{
			Console.Write(".");
			var nextNode = this.items[i].node;
			nextNode.resolveStructure(ownModule, scope);
		}
	}

	public override void resolveStatements(Module? ownModule, Scope? scope, Scope? subScope = null)
	{
		var firstNode = this.items[0].node;
		firstNode.resolveStatements(ownModule, scope, subScope);
		subScope = getNodeScope(firstNode);
		if (scope == null) return;

		for (int i = 1; i < this.items.Count; ++i)
		{
			Console.Write(".");
			var nextNode = this.items[i].node;
			nextNode.resolveStatements(ownModule, scope, subScope);
			subScope = getNodeScope(nextNode);
			if (scope == null) return;
		}
	}

	private static Scope? getNodeScope(Node node)
	{
		if (node is Name name)
		{
			if (name.define == null)
			{
				Console.Write("ERROR - Node in sequence has null define: '");
				name.token.write();
				Console.WriteLine("'");
				return null;
			}

			if (name.define is KeyDefine nameKeyDefine && nameKeyDefine.definition is Scope nameKeyScope)
			{
				return nameKeyScope;
			}
			else if (name.define is TypedNode nameTypedDefine)
			{
				if (nameTypedDefine.typeName == null)
				{
					Console.Write("ERROR - TypedNode in sequence has no typeName: '");
					name.token.write();
					Console.WriteLine("'");
					return null;
				}

				if (nameTypedDefine.typeName.define == null)
				{
					Console.Write("ERROR - TypedNode in sequence has no typeName define: '");
					name.token.write();
					Console.WriteLine("'");
					return null;
				}

				if (nameTypedDefine.typeName.define is KeyDefine keyTypedDefine)
				{
					if (keyTypedDefine.definition is Scope keyTypedScope)
					{
						return keyTypedScope;
					}
					else
					{
						Console.Write("ERROR - TypedNode in sequence has invalid typeName definition scope '");
						name.token.write();
						Console.WriteLine("'");
						return null;
					}
				}
				else
				{
					Console.Write("ERROR - TypedNode in sequence has invalid typeName define '");
					name.token.write();
					Console.WriteLine("'");
					return null;
				}
			}
			else
			{
				Console.Write("ERROR - Node in sequence has no definition scope: '");
				name.token.write();
				Console.WriteLine("'");
				return null;
			}
		}
		else
		{
			Console.WriteLine("ERROR - Node in sequence is invalid type.");
			return null;
		}
	}
}
