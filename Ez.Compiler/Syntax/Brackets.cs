namespace Ez;

using System.Collections.Generic;

public class Bracket : Node
{
	public Node node;
	public Token openToken;
	public Token closeToken;
	public List<Node>? arguments;

	public Bracket(Node node, Token openToken, Token closeToken, List<Node>? arguments)
	{
		this.node = node;
		this.openToken = openToken;
		this.closeToken = closeToken;
		this.arguments = arguments;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		if (this.arguments != null)
		{
			foreach (var argument in this.arguments)
			{
				argument.resolveStructure(ownModule, ownScope, null);
			}
		}

		// NOTE: We EXPLICITLY IGNORE calling `base.resolveStructure()` here BECAUSE calls aren't evaluated during structure resovle.
		// TODO: In the future we WILL need to detect if the node is a `func` lambda parameter.
		//
		// this.node.resolveStructure(ownModule, ownScope); // DONT DO!
		//
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		// NOTE: Resolve arguments BEFORE name (for parameter matching).
		if (this.arguments != null)
		{
			foreach (var argument in this.arguments)
			{
				argument.resolveStatements(ownModule, ownScope, null, null);
			}
		}

		this.node.resolveStatements(ownModule, ownScope, null, caller);
	}

	public override bool hasMemoryAddress() { return this.node.hasMemoryAddress(); }
	public override TypeName? getTypeName() { return this.node.getTypeName(); }
	public override TypeDefine? getTypeDefine() { return this.node.getTypeDefine(); }
}

public class Call : Bracket
{
	//public Node node;
	//public List<Node>? arguments;
	public FuncDefine? funcDefine;

	public Call(Node node, Token openToken, Token closeToken, List<Node>? arguments) : base(node, openToken, closeToken, arguments)
	{
		//this.node = node;
		//this.arguments = arguments;
	}

	//public override void resolveStructure(Module? ownModule, Scope? ownScope)
	//{
	//	if (this.arguments != null)
	//	{
	//		foreach (var argument in this.arguments)
	//		{
	//			argument.resolveStructure(ownModule, ownScope);
	//		}
	//	}

	//	// NOTE: We EXPLICITLY IGNORE calling `base.resolveStructure()` here BECAUSE calls aren't evaluated during structure resovle.
	//	// TODO: In the future we WILL need to detect if the node is a `func` lambda parameter.
	//	//
	//	// this.node.resolveStructure(ownModule, ownScope); // DONT DO!
	//	//
	//}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		base.resolveStatements(ownModule, ownScope, null, this);
		//// NOTE: Resolve arguments BEFORE name (for parameter matching).
		//if (this.arguments != null)
		//{
		//	foreach (var argument in this.arguments)
		//	{
		//		argument.resolveStatements(ownModule, ownScope, null, null);
		//	}
		//}

		//this.node.resolveStatements(ownModule, ownScope, context, this);
		//	this.resolveFuncDefine(ownModule);
		//}

		//private void resolveFuncDefine(Module? ownModule)
		//{
		// Get name from node.
		var name = this.node.findTail<Name>();
		if (name == null) throw new Compiler.Error("Failed to get FuncDefine from Call node: Node is not Name.");
		if (name.define == null) throw new Compiler.Error("Failed to get FuncDefine from Call node: Name define is null.'");

		// Assign func define.
		if (name.define is FuncDefine funcDefine)
		{
			this.funcDefine = funcDefine;
		}
		else if (name.define is KeyDefine keyDefine)
		{
			this.funcDefine = keyDefine.findFuncDefine(this, true);
			
			if (ownModule != null) ownModule.addUsedFuncDefine(this.funcDefine); // XXX: Should this be moved to the bottom as a "catch all"?
		}
		else
		{
			throw new Compiler.Error($"Failed to get FuncDefine from Call node: Func is unexpected name define - {name.define.GetType().Name}");
		}

		if (this.funcDefine == null)
		{
			throw new Compiler.Error("Failed to get FuncDefine from Defined node.");
		}

		// Handle external use flag.
		if (this.funcDefine.ownModule != ownModule)
		{
			this.funcDefine.isUsedByOtherModules = true;
		}
	}

	public override bool hasMemoryAddress() { return this.funcDefine!.hasMemoryAddress(); }
	public override TypeName? getTypeName() { return this.funcDefine!.getTypeName(); }
	public override TypeDefine? getTypeDefine() { return this.funcDefine!.getTypeDefine(); }
}
