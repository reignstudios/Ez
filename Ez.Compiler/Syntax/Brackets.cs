namespace Ez;

using System.Collections.Generic;

public class Bracket : Node
{
	public Node node;
	public List<Node>? arguments;

	public Bracket(Node node, List<Node>? arguments)
	{
		this.node = node;
		this.arguments = arguments;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope)
	{
		if (this.arguments != null)
		{
			foreach (var argument in this.arguments)
			{
				argument.resolveStructure(ownModule, ownScope);
			}
		}

		// NOTE: We EXPLICITLY IGNORE calling `base.resolveStructure()` here BECAUSE calls aren't evaluated during structure resovle.
		// TODO: In the future we WILL need to detect if the node is a `func` lambda parameter.
		//
		// this.node.resolveStructure(ownModule, ownScope); // DONT DO!
		//
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Name? context, Call? caller)
	{
		// NOTE: Resolve arguments BEFORE name (for parameter matching).
		if (this.arguments != null)
		{
			foreach (var argument in this.arguments)
			{
				argument.resolveStatements(ownModule, ownScope, null, null);
			}
		}

		this.node.resolveStatements(ownModule, ownScope, context, caller);
	}

	public override TypeDefine? getTypeDefine()
	{
		return this.node.getTypeDefine();
	}
}

public class Call : Bracket
{
	//public Node node;
	//public List<Node>? arguments;
	public FuncDefine? funcDefine;

	public Call(Node node, List<Node>? arguments) : base(node, arguments)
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

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Name? context, Call? caller)
	{
		base.resolveStatements(ownModule, ownScope, context, this);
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
		var name = this.node.getAs<Name>();
		if (name == null)
		{
			Compiler.startError();
			Compiler.writeErrorLine("Failed to get FuncDefine from Call node: Node is not Name.");
			return;
		}

		if (name.define == null)
		{
			Compiler.startError();
			Compiler.writeErrorLine("Failed to get FuncDefine from Call node: Name define is null.'");
			return;
		}

		// Assign func define.
		if (name.define is FuncDefine funcDefine)
		{
			this.funcDefine = funcDefine;
		}
		else if (name.define is DefinedDefine defDefine)
		{
			this.funcDefine = defDefine.findFuncDefine(this, true);
			if (this.funcDefine != null) ownModule?.addUsedFuncDefine(this.funcDefine);
		}
		else
		{
			Compiler.startError();
			Compiler.writeError("Failed to get FuncDefine from Call node: Func is unexpected name define - ");
			Compiler.writeErrorLine(name.define.GetType().Name);
			return;
		}

		// Handle external use flag.
		if (this.funcDefine != null && this.funcDefine.ownModule != ownModule)
		{
			this.funcDefine.isUsedByOtherModules = true;
		}
	}

	public override TypeDefine? getTypeDefine()
	{
		return this.funcDefine?.getTypeDefine();
	}
}
