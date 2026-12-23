namespace Ez;

internal sealed class ImplBlock(Token keyword, Module module, CodeScope lexicalScope, Node target, Parser bodyParser) : Node
{
	internal Node[] members = [];
	
	public override void resolveStructure(Module? module, Scope? scope, Node? context) { }
	private TypeDefine? extendedType; // The type, when it belongs to another module.

	public override void resolveStatements(Module? ownModule, Scope? scope, Node? context, Call? caller)
	{
		// The fields of the type are resolved by now, so their types can be declared for this module.
		if (this.extendedType != null) module.addUsedTypeDefine(this.extendedType);
	}
	
	internal static void attachAll(CodeScope scope)
	{
		foreach (var node in scope.nodes)
		{
			if (node is ImplBlock block)
			{
				block.attach();
			}
			else if (node is Module { definition: CodeScope child })
			{
				attachAll(child);
			}
		}
	}

	private void attach()
	{
		for (CodeScope? scope = lexicalScope; scope != null; scope = scope.owner?.ownScope as CodeScope)
		{
			if (scope.usingDefines != null)
			{
				foreach (var usingDefine in scope.usingDefines)
				{
					if (!usingDefine.hasAttribute<ExternAttribute>()) usingDefine.resolveDefinition();
				}
			}
		}
		
		target.resolveStructure(module, lexicalScope, null);
		
		if (target.getTypeDefine() is not TypeDefine { definition: CodeScope typeScope } type || type is GenericDefine)
			throw new Compiler.Error($"`impl` requires a concrete type declaration with a body: {keyword.toError()}");
		
		if (type.isGeneric() || target.getTypeName()?.hasDecorations() == true)
			throw new Compiler.Error($"`impl` requires an undecorated, non-generic type: {keyword.toError()}");
		
		bool sameModule = type.ownModule == module;
		if (!sameModule) this.extendedType = type;
		
		var body = bodyParser.parseImplBody(module, type);
		if (!sameModule) this.members = body.nodes;
		
		foreach (var node in body.nodes)
		{
			if (node is VarDefine field && field.isMember() && !sameModule)
				throw new Compiler.Error($"An `impl` cannot add an instance field outside the type's module: {field.nameToken.toError()}");
			
			if (node is not VarDefine && node is not FuncDefine)
				throw new Compiler.Error($"Only fields, globals, constants, and functions are allowed in `impl`: {keyword.toError()}");
			
			if (!sameModule && node is FuncDefine function && function.keyToken.kind is Token.Kind.InitKeyword or Token.Kind.FiniKeyword)
				throw new Compiler.Error($"`init` and `fini` must be declared in the type's module: {function.keyToken.toError()}");

			var namedNode = (NamedDefine)node;
			namedNode.ownScope = typeScope;
			
			if (!sameModule) namedNode.extensionScope = lexicalScope;
			
			typeScope.addNode(node);
		}
	}
}
