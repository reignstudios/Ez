namespace Ez;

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
		else if (this.nodeA is TypeName/* || this.nodeA is Operator*/)
		{
			this.nodeA.resolveStructure(ownModule, ownScope);

			var nameA = this.nodeA.getAs<Name>();
			if (nameA == null)
			{
				Compiler.startError();
				Compiler.writeErrorLine("Failed to resolve structure: NodeA not Name");
				return;
			}

			var nameAScope = nameA.getDefineScope();
			if (nameAScope == null)
			{
				Compiler.startError();
				Compiler.writeErrorLine("Failed to resolve structure: NameA has no Scope");
				return;
			}

			this.nodeB.resolveStructure(ownModule, nameAScope);
		}
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Name? context, Call? caller)
	{
		this.nodeA.resolveStatements(ownModule, ownScope, null, caller);

		if (this.token.kind != Token.Kind.DotOperator)
		{
			this.nodeB.resolveStatements(ownModule, ownScope, null, caller);
		}
		else
		{
			var nameA = this.nodeA.getAs<Name>();
			if (nameA == null)
			{
				Compiler.startError();
				Compiler.writeErrorLine("Failed to resolve statement: NodeA not Name");
				return;
			}

			//var nameAScope = nameA.getDefineScope();
			//if (nameAScope == null)
			//{
			//	Compiler.startError();
			//	Compiler.writeErrorLine("Failed to resolve statement: NameA has no Scope");
			//	return;
			//}

			this.nodeB.resolveStatements(ownModule, ownScope, nameA, caller);
			//this.nodeB.resolveStatements(ownModule, ownScope, nameAScope, caller);
		}
	}

	public override TypeDefine? getTypeDefine()
	{
		// HACK: Assume the return type is that of the second node in operation.
		// TODO: Operators are function calls and should be treated as such. Separate Dot operator from others and map syntax to Calls.
		return this.nodeB.getTypeDefine();
	}
}
