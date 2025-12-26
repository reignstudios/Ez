namespace Ez;

using System;
using System.Collections.Generic;

public class UseDefine : AttributedNode
{
	public Token keyToken;
	public Node? definition;
	public KeyDefine? define;

	public UseDefine(
		Module? ownModule,
		KeyDefine? ownDefine,
		Scope? ownScope,
		Token keyToken,
		Node? definition,
		List<Attribute>? attributes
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
			throw new Compiler.Error("Failed to resolve use statement: Null definition.");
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
			throw new Compiler.Error("Failed to resolve use statement: Invalid definition type.");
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

		throw new Compiler.Error($"Failed to resolve use statement top '{name.token.toError()}': Was not found.");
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

		throw new Compiler.Error($"Failed to resolve use statement '{name.token.toError()}': Was not found.");
	}

	private KeyDefine? resolveOperator(Operator oper, KeyDefine? ownDefine)
	{
		if (oper.token.kind != Token.Kind.DotOperator)
		{
			throw new Compiler.Error("Failed to resolve statement operator: Invalid operator.");
		}

		var defineA = this.resolveDefinitionNode(oper.nodeA, ownDefine);
		if (defineA == null) throw new Compiler.Error("Failed to resolve use statement operator: Node A not found.");

		var defineB = this.resolveDefinitionNode(oper.nodeB, defineA);
		if (defineB == null) throw new Compiler.Error("Failed to resolve use statement operator: Node B not found.");

		return defineB;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context) { }
	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller) { }
}
