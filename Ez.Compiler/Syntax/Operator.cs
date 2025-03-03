namespace Ez;

using System;

public class Operator : Node
{
	public Token token;
	public Node nodeA;
	public Node nodeB;

	public Operator(Token token, Node nodeA, Node nodeB) : base()
	{
		this.token = token;
		this.nodeA = nodeA;
		this.nodeB = nodeB;
	}

	public override void resolveStructure(Module? ownModule, Scope? scope, bool findName = false)
	{
		this.nodeA.resolveStructure(ownModule, scope);
		this.nodeB.resolveStructure(ownModule, scope);
	}

	public override void resolveStatements(Module? ownModule, Scope? scope, Scope? subScope = null)
	{
		this.nodeA.resolveStatements(ownModule, scope, null);
		this.nodeB.resolveStatements(ownModule, scope, (this.token.kind == Token.Kind.DotOperator) ? getNodeScope(this.nodeA) : null);
	}

	private static Scope? getNodeScope(Node node)
	{
		if (node is not Name name)
		{
			Console.WriteLine("ERROR - Node in sequence is invalid type.");
			return null;
		}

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
		else if (name.define is TypedNode nameTypedDefine && nameTypedDefine.typeNode != null)
		{
			var typeName = TypeName.fromTypeNode(nameTypedDefine.typeNode);
			if (typeName == null)
			{
				Console.Write("ERROR - TypedNode in sequence has no typeName: '");
				name.token.write();
				Console.WriteLine("'");
				return null;
			}

			if (typeName.define == null)
			{
				Console.Write("ERROR - TypedNode in sequence has no typeName define: '");
				name.token.write();
				Console.WriteLine("'");
				return null;
			}

			if (typeName.define is KeyDefine keyTypedDefine)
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
}
