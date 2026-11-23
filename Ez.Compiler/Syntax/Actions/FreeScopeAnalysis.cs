namespace Ez;

using System.Collections.Generic;
using System.Linq;

internal sealed class FreeScopeAnalysis(FreeScope rootScope)
{
	private readonly Dictionary<string, TypeName> lostTypes = new();
	private readonly HashSet<(FuncDefine, string)> visited = new();
	private int callDepth;

	internal static void resolve()
	{
		foreach (var scope in FreeScope.resolvedScopes)
		{
			TypeName[] collect(TypeName? context)
			{
				var analysis = new FreeScopeAnalysis(scope);
				analysis.walkScope(scope.definition, context);
				var types = analysis.lostTypes.Values.ToArray();
				foreach (var type in types)
				{
					var owner = actualType(type);
					if (owner?.destroyFuncDefine is not { } destroy || scope.ownModule is not { } module) continue;
					var usedType = module.addUsedTypeDefine(owner);
					if (type.hasConcreteGenericArgs()) usedType?.findOrAddGenerics(type);
					module.addUsedFuncDefine(destroy);
					if (destroy.ownModule != module) destroy.isUsedByOtherModules = true;
				}
				return types;
			}
			if (scope.ownDefine?.ownDefine is TypeDefine genericOwner && genericOwner.isGeneric())
			{
				foreach (var specialization in genericOwner.usedGenerics ?? [])
				{
					var args = specialization.typeNames.Select(type => new Generic(type) { typeName = type }).ToArray();
					var context = new TypeName(genericOwner.nameToken, args, null) { define = genericOwner, usedGenerics = specialization };
					scope.specializedLostTypes.Add(specialization, collect(context));
				}
			}
			else scope.lostTypes = collect(null);
		}
	}

	private static TypeDefine? actualType(TypeName? type) => type?.getTypeDefine()?.getTypeDefine() ?? type?.getTypeDefine();

	private static string typeKey(TypeName? type)
	{
		if (type == null) return "";
		var definition = actualType(type);
		var name = definition is GenericDefine generic ? $"#{generic.index}" :
			$"{definition?.ownModule?.textPath()}.{definition?.nameToken.toText() ?? type.token.toText()}";
		return type.genericArgs == null ? name : name + "<" + string.Join(",", type.genericArgs.Select(arg => typeKey(arg.typeName))) + ">";
	}

	private void walkFunction(FuncDefine? function, TypeName? receiver, TypeName? context)
	{
		if (function == null) return;
		var type = receiver?.substituteGenerics(context);
		if (function.ownDefine is TypeDefine owner && function == owner.freeFuncDefine && owner.lostRoot != null)
		{
			type ??= owner.makeSelfTypeName();
			lostTypes.TryAdd(typeKey(type), type);
			// Its member drops run from _destroy after the depth is zero.
			return;
		}
		if (function.definition is CodeScope body && visited.Add((function, typeKey(type))))
		{
			++callDepth;
			walkScope(body, type);
			--callDepth;
		}
	}

	private void walkFrees(VarDefine[]? frees, TypeName? context, int count = int.MaxValue)
	{
		foreach (var local in (frees ?? []).Take(count))
		{
			var type = local.getTypeName()?.substituteGenerics(context);
			if (actualType(type) is { } owner && (owner.keyToken.kind == Token.Kind.ObjectKeyword || owner is GenericDefine) && type != null)
				lostTypes.TryAdd(typeKey(type), type);
		}
	}

	private void walkScope(CodeScope scope, TypeName? context)
	{
		foreach (var node in scope.nodes) walk(node, context);
		walkFrees(scope.scopeExitFrees, context);
	}

	private int countBeforeExit(List<(int, FreeScope)> exits)
	{
		if (callDepth != 0) return int.MaxValue;
		foreach (var (count, scope) in exits)
			if (scope == rootScope) return count;
		return int.MaxValue;
	}

	private void walk(Node? node, TypeName? context)
	{
		switch (node)
		{
			case BranchAction branch: walk(branch.condition, context); walkScope(branch.definition, context); break;
			case ForAction loop: walk(loop.condition, context); walkScope(loop.definition, context); break;
			case AllAction all: walkScope(all.definition, context); break;
			case VarDefine variable: walk(variable.assignment?.node, context); break;
			case ReturnAction ret: walk(ret.result, context); walkFrees(ret.scopeExitFrees, context, countBeforeExit(ret.freeScopeExits)); break;
			case BreakAction brk: walkFrees(brk.scopeExitFrees, context, countBeforeExit(brk.freeScopeExits)); break;
			case FreeAction free: walk(free.call, context); break;
			case CopyAction copy: if (copy.call != null) walk(copy.call, context); else walk(copy.node, context); break;
			case TakeAction take: walk(take.node, context); break;
			case Parentheses paren: walk(paren.node, context); break;
			case UnaryOperator unary:
				walk(unary.node, context);
				walkFunction(unary.funcDefine, unary.node.getTypeName(), context);
				break;
			case BinaryOperator binary:
				walk(binary.nodeA, context); walk(binary.nodeB, context);
				walkFunction(binary.funcDefine, binary.nodeA.getTypeName(), context);
				break;
			case DotOperator dot: walk(dot.nodeA, context); break;
			case Bracket bracket:
				walk(bracket.node, context);
				foreach (var arg in bracket.arguments ?? []) walk(arg, context);
				if (bracket is Call call)
					walkFunction(call.funcDefine, call.getGenericContextTypeName() ?? (call.node as DotOperator)?.nodeA.getTypeName(), context);
				break;
		}
	}
}
