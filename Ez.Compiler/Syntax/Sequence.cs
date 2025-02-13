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

	public override void resolve(Node? context)
	{
		Console.WriteLine("Resolve Sequence");
	}
}
