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

	public override void resolveStructure(Module? ownModule, Scope? ownScope)
	{
		//this.nodeA.resolveStructure(ownModule, ownScope);
		
		if (this.token.kind != Token.Kind.DotOperator)
		{
			//this.nodeB.resolveStructure(ownModule, ownScope);
		}
		else if (this.nodeA is TypeName || this.nodeA is Operator)
		{
			this.nodeA.resolveStructure(ownModule, ownScope);

			var name = this.nodeA.getAs<Name>();
			if (name == null)
			{
				Console.WriteLine("ERROR - Failed to resolve structure: NodeA not Name");
				return;
			}

			if (name.define == null)
			{
				Console.Write("ERROR - Failed to resolve structure: NodeA's define is null - '");
				name.token.write();
				Console.WriteLine("'");
				return;
			}

			this.nodeB.resolveStructure(ownModule, name.getDefineScope());
		}
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Scope? subScope)
	{
		this.nodeA.resolveStatements(ownModule, ownScope, null);

		if (this.token.kind != Token.Kind.DotOperator)
		{
			this.nodeB.resolveStatements(ownModule, ownScope, null);
		}
		else
		{
			var name = this.nodeA.getAs<Name>();
			if (name == null)
			{
				Console.WriteLine("ERROR - Failed to resolve statement: NodeA not Name");
				return;
			}

			if (name.define == null)
			{
				Console.Write("ERROR - Failed to resolve structure: NodeA's define is null - '");
				name.token.write();
				Console.WriteLine("'");
				return;
			}

			this.nodeB.resolveStatements(ownModule, ownScope, name.getDefineScope());
		}
	}

	public override TypeDefine? getTypeDefine()
	{
		// HACK: Assume the return type is that of the second node in operation.
		// TODO: Operators are function calls and should be treated as such. Separate Dot operator from others and map syntax to Calls.
		return this.nodeB.getTypeDefine();
	}
}
