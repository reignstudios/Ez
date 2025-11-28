namespace Ez;

public class UseDefine : Node
{
	public Token keyToken;
	public Node? definition;
	public KeyDefine? define;

	public UseDefine(Token keyToken, Node? definition) : base()
	{
		this.keyToken = keyToken;
		this.definition = definition;
	}

	public void resolveDefinition()
	{
		if (this.definition == null)
		{
			Compiler.startError();
			Compiler.writeErrorLine("Failed to resolve use statement: Null definition.");
			return;
		}

		this.define = this.resolveDefinitionNode(this.definition, null);
	}

	private KeyDefine? resolveDefinitionNode(Node node, KeyDefine? ownDefine)
	{
		KeyDefine? define;

		if (node is Name nameDefinition)
		{
			if (ownDefine != null) define = this.resolveName(nameDefinition, ownDefine);
			else define = this.resolveTopName(nameDefinition);
		}
		else if (node is Operator operDefinition)
		{
			define = this.resolveOperator(operDefinition, ownDefine);
		}
		else
		{
			Compiler.startError();
			Compiler.writeErrorLine("Failed to resolve use statement: Invalid definition type.");
			return null;
		}

		return define;
	}

	private KeyDefine? resolveTopName(Name name)
	{
		foreach (var package in Compiler.packages)
		{
			if (package.definition is Scope packageScope && packageScope.modules != null)
			{
				foreach (var module in packageScope.modules)
				{
					if (module.nameToken.isText(name.token))
					{
						return module;
					}
				}
			}
		}

		Compiler.startError();
		Compiler.writeError("Failed to resolve use statement top '");
		Compiler.writeError(name.token);
		Compiler.writeErrorLine("': Was not found.");
		return null;
	}

	private KeyDefine? resolveName(Name name, KeyDefine ownDefine)
	{
		if (ownDefine.definition is Scope ownScope && ownScope.modules != null)
		{
			foreach (var module in ownScope.modules)
			{
				if (module.nameToken.isText(name.token))
				{
					return module;
				}
			}
		}

		Compiler.startError();
		Compiler.writeError("Failed to resolve use statement '");
		Compiler.writeError(name.token);
		Compiler.writeErrorLine("': Was not found.");
		return null;
	}

	private KeyDefine? resolveOperator(Operator oper, KeyDefine? ownDefine)
	{
		if (oper.token.kind != Token.Kind.DotOperator)
		{
			Compiler.startError();
			Compiler.writeErrorLine("Failed to resolve statement operator: Invalid operator.");
			return null;
		}

		var defineA = this.resolveDefinitionNode(oper.nodeA, ownDefine);
		if (defineA == null)
		{
			Compiler.startError();
			Compiler.writeErrorLine("Failed to resolve use statement operator: Node A not found.");
			return null;
		}

		var defineB = this.resolveDefinitionNode(oper.nodeB, defineA);
		if (defineB == null)
		{
			Compiler.startError();
			Compiler.writeErrorLine("Failed to resolve use statement operator: Node B not found.");
			return null;
		}

		return defineB;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope) { }
	public override void resolveStatements(Module? ownModule, Scope? ownScope, Name? context, Call? caller) { }
}
