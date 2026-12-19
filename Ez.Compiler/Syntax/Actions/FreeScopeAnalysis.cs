namespace Ez;

using System.Linq;
using System.Collections.Generic;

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
					var owner = findActualType(type);
					if (owner?.killFuncDefine is not { } killFunc || scope.ownModule is not { } module) continue;
					
					var usedType = module.addUsedTypeDefine(owner);
					if (type.hasConcreteGenericArgs())
					{
						usedType?.findOrAddGenerics(type);
					}
					
					module.addUsedFuncDefine(killFunc);
					if (killFunc.ownModule != module)
					{
						killFunc.isUsedByOtherModules = true;
					}
				}
				
				return types;
			}

			if (scope.ownDefine?.ownDefine is TypeDefine genericOwner && genericOwner.isGeneric())
			{
				foreach (var specialization in genericOwner.usedGenerics ?? [])
				{
					var args = specialization.arguments;
					var context = new TypeName(genericOwner.nameToken, args, null) { define = genericOwner, usedGenerics = specialization };
					scope.specializedLostTypes.Add(specialization, collect(context));
				}
			}
			else
			{
				scope.lostTypes = collect(null);
			}
		}
	}

	private static TypeDefine? findActualType(TypeName? typeDef)
	{
		return typeDef?
			.getTypeDefine()?
			.getTypeDefine() ??
				typeDef?.getTypeDefine();
	}

	private static string newTypeKeyText(TypeName? typeDef)
	{
		if (typeDef == null) return "";

		var actualDef = findActualType(typeDef);
		var name = actualDef is GenericDefine genericDef ?
			$"#{genericDef.index}" :
			$"{actualDef?.ownModule?.textPath()}.{actualDef?.nameToken.toText() ?? typeDef.token.toText()}";
		
		return (typeDef.genericArgs == null) ?
			name :
			name + "<" + string.Join(",", typeDef.genericArgs.Select(arg => newTypeKeyText(arg.typeName))) + ">";
	}

	private void walkFunction(FuncDefine? function, TypeName? receiver, TypeName? context)
	{
		if (function == null) return;

		var type = receiver?.substituteGenerics(context);
		if (function.ownDefine is TypeDefine owner && function == owner.freeFuncDefine && owner.lostRoot != null)
		{
			type ??= owner.selfTypeName;
			lostTypes.TryAdd(newTypeKeyText(type), type);
			// Its member drops run from _kill, after this scope has handed its lost lists back.
			return;
		}

		if (function.definition is CodeScope body && visited.Add((function, newTypeKeyText(type))))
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
			if (findActualType(type) is { } owner && owner.isOwningModifierAllowed())
			{
				walkFunction(owner.freeFuncDefine, type, null);
			}
		}
	}

	private void walkScope(CodeScope scope, TypeName? context)
	{
		foreach (var node in scope.nodes)
		{
			walk(node, context);
		}
		walkFrees(scope.scopeExitFrees, context);
	}

	private int countBeforeExit(List<(int, FreeScope)> exits)
	{
		if (callDepth != 0) return int.MaxValue;

		foreach (var (count, scope) in exits)
		{
			if (scope == rootScope) return count;
		}
		
		return int.MaxValue;
	}

	private void walk(Node? node, TypeName? context)
	{
		switch (node)
		{
			case BranchAction branch:
				walk(branch.condition, context);
				walkScope(branch.definition, context);
				break;
			case MatchAction match:
				walk(match.value, context);
				foreach (var matchCase in match.cases) walkScope(matchCase.definition, context);
				break;
			case ForAction loop:
				walk(loop.condition, context);
				walkScope(loop.definition, context);
				break;
			case AllAction all:
				walkScope(all.definition, context);
				break;
			
			case VarDefine variable:
				walk(variable.assignment?.node, context);
				break;
			
			case ReturnAction ret:
				walk(ret.result, context);
				walkFrees(ret.scopeExitFrees, context, countBeforeExit(ret.freeScopeExits));
				break;

			case BreakAction brk:
				walkFrees(brk.scopeExitFrees, context, countBeforeExit(brk.freeScopeExits));
				break;
			
			case FailAction fail:
				walkFrees(fail.scopeExitFrees, context, countBeforeExit(fail.freeScopeExits));
				break;

			case FaultAction fault:
				walk(fault.value, context);
				walkFrees(fault.scopeExitFrees, context, countBeforeExit(fault.freeScopeExits));
				break;

			case FaultHandler faultHandler:
				walk(faultHandler.node, context);
				if (faultHandler.propagates) walkFrees(faultHandler.scopeExitFrees, context, countBeforeExit(faultHandler.freeScopeExits));
				walk(faultHandler.handler, context);
				if (faultHandler.block != null) walkScope(faultHandler.block, context);
				break;

			case FailHandler failHandler:
				walk(failHandler.node, context);
				walk(failHandler.handler, context);
				if (failHandler.block != null) walkScope(failHandler.block, context);
				break;
			
			case FreeAction free:
				walk(free.call, context);
				break;
			case TakeAction take:
				walk(take.node, context);
				break;
			case CopyAction copy:
				if (copy.call != null)
					walk(copy.call, context);
				else
					walk(copy.node, context);
				break;
			
			case Parentheses paren:
				walk(paren.node, context);
				break;
			case Bracket bracket:
				walk(bracket.node, context);
				if (bracket.arguments != null)
					foreach (var arg in bracket.arguments)
						walk(arg, context);
				if (bracket is Call { propagatesFault: true } faulting)
					walkFrees(faulting.faultFrees, context, countBeforeExit(faulting.faultExits));
				if (bracket is Call call)
					walkFunction(call.funcDefine, call.getGenericContextTypeName() ?? (call.node as DotOperator)?.nodeA.getTypeName(), context);
				break;
			
			case UnaryOperator unary:
				walk(unary.node, context);
				walkFunction(unary.funcDefine, unary.node.getTypeName(), context);
				break;
			case BinaryOperator binary:
				walk(binary.nodeA, context); walk(binary.nodeB, context);
				if (binary.previousDrop is PreviousDrop.Always or PreviousDrop.IfSet)
				{
					var replaced = binary.nodeA.getTypeName()?.substituteGenerics(context);
					if (findActualType(replaced) is { } replacedOwner && replacedOwner.isOwningModifierAllowed())
					{
						walkFunction(replacedOwner.freeFuncDefine, replaced, null);
					}
				}
				walkFunction(binary.funcDefine, binary.nodeA.getTypeName(), context);
				break;
			case DotOperator dot:
				walk(dot.nodeA, context);
				break;
		}
	}
}
