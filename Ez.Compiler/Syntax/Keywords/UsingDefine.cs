namespace Ez;

public class UsingDefine : AttributedNode
{
	public Token keyToken;
	public Node? definition;
	public KeyDefine? define;

	public UsingDefine(
		Module? ownModule,
		KeyDefine? ownDefine,
		CodeScope? ownScope,
		Token keyToken,
		Node? definition,
		Attribute[]? attributes
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		attributes)
	{
		this.keyToken = keyToken;
		this.definition = definition;
	}

	public void resolveDefinition()
	{
		// Find and add to used extern attributes.
		var externAttr = this.getAttribute<ExternAttribute>();
		if (externAttr != null)
		{
			if (ownModule == null) throw new Compiler.Error("Owner module required.");

			ownModule.addUsedUseExtern(externAttr);
			return; // Externs don't have a define to resolve.
		}

		if (this.definition == null)
		{
			throw new Compiler.Error("Failed to resolve using statement: Null definition.");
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
		else if (node is DotOperator dotDefinition)
		{
			define = this.resolveDotOperator(dotDefinition, ownDefine);
		}
		else
		{
			throw new Compiler.Error("Failed to resolve using statement: Invalid definition type.");
		}

		return define;
	}

	private KeyDefine? resolveTopName(Name name)
	{
		var module = Compiler.findPackageModule(name.token);
		if (module != null) return module;

		ModuleLoader.failIfUnloaded(name.token);
		throw new Compiler.Error($"Failed to resolve using statement top '{name.token.toError()}': Was not found.");
	}

	private KeyDefine? resolveName(Name name, KeyDefine ownDefine)
	{
		if (ownDefine.definition is CodeScope ownScope && ownScope.modules != null)
		{
			foreach (var module in ownScope.modules)
			{
				if (module.nameToken.isText(name.token))
				{
					return module;
				}
			}
		}

		ModuleLoader.failIfUnloaded(name.token);
		throw new Compiler.Error($"Failed to resolve using statement '{name.token.toError()}': Was not found.");
	}

	private KeyDefine? resolveDotOperator(DotOperator oper, KeyDefine? ownDefine)
	{
		var defineA = this.resolveDefinitionNode(oper.nodeA, ownDefine);
		if (defineA == null) throw new Compiler.Error("Failed to resolve using statement operator: Node A not found.");

		var defineB = this.resolveDefinitionNode(oper.nodeB, defineA);
		if (defineB == null) throw new Compiler.Error("Failed to resolve using statement operator: Node B not found.");

		return defineB;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context) { }
	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller) { }
}
