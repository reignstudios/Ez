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
		var externAttr = this.getAttribute<CAttribute>();
		if (externAttr != null)
		{
			if (ownModule == null) throw new Compiler.Error("Owner module required." + Compiler.guide("using"));

			ownModule.addUsedUseExtern(externAttr);
			return; // Externs don't have a define to resolve.
		}

		if (this.definition == null)
		{
			throw new Compiler.Error("Failed to resolve using statement: Null definition.");
		}

		// `using Lib.Table<Thing>` looks `Thing` up from here, which reads the `using` lines again: not this one.
		if (this.isResolving || this.define != null) return;
		this.isResolving = true;
		try { this.define = this.resolveDefinitionNode(this.definition, null); }
		finally { this.isResolving = false; }
	}

	private bool isResolving;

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

		// A module declared in a block, an alias, or a generic module with its arguments: found from here.
		if (name is TypeName written && this.ownScope is CodeScope scope)
		{
			var found = ModuleBinding.usedDefine(scope.findNameDefine(name.token, true, null), written, this.ownModule, scope);
			if (found is Module { isTemplate: true } template) throw ModuleBinding.unbound(written, template);
			if (found is Module local) return local;
		}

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
					if (module.isAlias) return ModuleBinding.targetOf(module);
					if (name is not TypeName written) return module;
					var found = ModuleBinding.usedDefine(module, written, this.ownModule, this.ownScope as CodeScope);
					if (found is Module { isTemplate: true } template) throw ModuleBinding.unbound(written, template);
					return found as KeyDefine;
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
