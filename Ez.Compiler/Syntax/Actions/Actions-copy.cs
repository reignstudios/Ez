namespace Ez;

public class CopyAction : KeyAction
{
	public Node node;
	internal Call? call;
	internal bool isMemberCopy;

	public CopyAction(
		Module? ownModule,
		KeyDefine? ownDefine,
		CodeScope? ownScope,
		Token keyToken,
		Node node,
		bool isMemberCopy = false
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		keyToken
	)
	{
		this.node = node;
		this.isMemberCopy = isMemberCopy;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		this.node.resolveStructure(ownModule, ownScope, null);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		this.node.resolveStatements(ownModule, ownScope, null, caller);

		if (this.node.isTypeName() || (this.node is Literal lit && lit.token.kind == Token.Kind.NoneLiteral))
		{
			throw new Compiler.Error($"`copy` requires a value or `object` instance target: {this.keyToken.toError()}");
		}

		var nodeTypeName = this.node.getTypeName();
		var nodeTypeDef = this.node.getTypeDefine();
		if (nodeTypeName == null || nodeTypeDef == null)
		{
			throw new Compiler.Error($"Failed to resolve target type of `copy`: {this.keyToken.toError()}");
		}

		validateTargetType(nodeTypeName, nodeTypeDef, this.isMemberCopy, this.keyToken);

		var actualTypeDef = nodeTypeDef.getTypeDefine() ?? nodeTypeDef;
		if (findEnclosingGenericType(this.ownDefine) is TypeDefine ownerGenericType &&
			containsGenericParameter(nodeTypeName))
		{
			ownerGenericType.registerGenericCopyAction(this);
		}

		if (!nodeTypeName.isUnowned() &&
			!nodeTypeName.hasPointerMarks() &&
			actualTypeDef is not GenericDefine &&
			actualTypeDef.copyFuncDefine != null)
		{
			var copyFunc = actualTypeDef.copyFuncDefine;
			var copyFuncName = new Name(TypeDefine._copy_NameToken)
			{
				define = copyFunc
			};

			ownModule?.addUsedFuncDefine(copyFunc);
			if (copyFunc.ownModule != ownModule)
			{
				copyFunc.isUsedByOtherModules = true;
			}

			registerConcreteGenericCopyDeps(actualTypeDef, nodeTypeName);

			this.call = new Call(
				new DotOperator(
					Token.DotOperator,
					this.node,
					copyFuncName
				),
				Token.OpenParameter,
				Token.CloseParameter
			)
			{
				funcDefine = copyFunc
			};
		}
	}

	internal static TypeDefine? findEnclosingGenericType(KeyDefine? define)
	{
		var current = define;
		while (current != null)
		{
			if (current is TypeDefine typeDef && typeDef.isGeneric())
			{
				return typeDef;
			}
			current = current.ownDefine;
		}
		return null;
	}

	internal static bool containsGenericParameter(TypeName? typeName)
	{
		if (typeName == null) return false;
		if (typeName.getTypeDefine() is GenericDefine) return true;

		if (typeName.genericArgs != null)
		{
			foreach (var arg in typeName.genericArgs)
			{
				if (containsGenericParameter(arg.typeName)) return true;
			}
		}

		return false;
	}

	internal static void registerConcreteGenericCopyDeps(TypeDefine genericOwner, TypeName instantiatedTypeName)
	{
		if (instantiatedTypeName.genericArgs == null) return;

		foreach (var arg in instantiatedTypeName.genericArgs)
		{
			var argTypeName = arg.typeName;
			if (argTypeName == null || argTypeName.isUnowned() || argTypeName.hasPointerMarks()) continue;

			var argTypeDef = argTypeName.getTypeDefine();
			if (argTypeDef == null || argTypeDef is GenericDefine) continue;

			var actualArgTypeDef = argTypeDef.getTypeDefine() ?? argTypeDef;
			if (actualArgTypeDef.copyFuncDefine != null)
			{
				genericOwner.ownModule?.addUsedFuncDefine(actualArgTypeDef.copyFuncDefine);
				if (actualArgTypeDef.copyFuncDefine.ownModule != genericOwner.ownModule)
				{
					actualArgTypeDef.copyFuncDefine.isUsedByOtherModules = true;
				}
			}

			registerConcreteGenericCopyDeps(actualArgTypeDef, argTypeName);
		}
	}

	internal static void validateTargetType(TypeName resolvedTypeName, TypeDefine resolvedTypeDef, bool isMemberCopy, Token errorToken)
	{
		if (isMemberCopy) return;

		if (resolvedTypeName.isUnowned())
		{
			throw new Compiler.Error($"`copy` cannot be used on weak `!` bindings: {errorToken.toError()}");
		}

		if (resolvedTypeName.hasPointerMarks())
		{
			throw new Compiler.Error($"`copy` cannot be used on raw pointer `*` types: {errorToken.toError()}");
		}

		var actualTypeDef = resolvedTypeDef.getTypeDefine() ?? resolvedTypeDef;
		if (actualTypeDef is GenericDefine) return;

		switch (actualTypeDef.keyToken.kind)
		{
			case Token.Kind.ObjectKeyword:
				break;

			case Token.Kind.StructKeyword:
			case Token.Kind.EnumKeyword:
				if (resolvedTypeName.hasQuestionMark())
				{
					throw new Compiler.Error($"`copy` is not supported on optional (`?`) value types: {errorToken.toError()}");
				}
				break;

			default:
				throw new Compiler.Error($"`copy` is only valid on `object` and value types: {errorToken.toError()}");
		}
	}

	public override TypeName? getTypeName() { return this.node.getTypeName(); }
	public override TypeDefine? getTypeDefine() { return this.node.getTypeDefine(); }
	public override bool isTypeName() { return false; }
	public override bool hasMemoryAddress() { return false; }

	public override int getPointerDepth(DefineContext context, int depth)
	{
		var typeName = this.getTypeName();
		return (typeName != null) ? typeName.getPointerDepth(context, depth) : depth;
	}
}
