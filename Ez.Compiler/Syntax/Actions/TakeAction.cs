namespace Ez;

using System.Collections.Generic;

public class TakeAction : KeyAction
{
	public Node node;
	internal bool isNullingField;
	internal bool isConsuming; // `take local.field` on a non-optional field: the rest of the instance is destroyed.
	internal VarDefine? consumedLocal;
	internal VarDefine? consumedField;

	public TakeAction(
		Module? ownModule,
		KeyDefine? ownDefine,
		CodeScope? ownScope,
		Token keyToken,
		Node node
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		keyToken
	)
	{
		this.node = node;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		this.node.resolveStructure(ownModule, ownScope, null);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		validateOwnershipOperand(this.node, this.keyToken);
		this.node.resolveStatements(ownModule, ownScope, null, caller);
		this.resolveTarget(ownModule);
		AccessAnalysis.validateWrite(this.node, AccessAnalysis.userModule(ownModule, ownScope), this.keyToken, "`take`");
	}

	private void resolveTarget(Module? ownModule)
	{
		var target = unwrapParentheses(this.node);

		if (target is Name targetName && targetName is not TypeName && !targetName.isMe &&
			targetName.define is DataDefine { } data && (data is ParamDefine || data.isLocal()))
		{
			var isLocalOut =
				targetName.define is VarDefine localVar &&
				localVar.isLocal() &&
				localVar.meToken == null &&
				localVar.isOut();
			
			var isParamIn =
				targetName.define is ParamDefine paramDef &&
				paramDef.isIn();

			if (!isLocalOut && !isParamIn)
			{
				throw new Compiler.Error($"`take` on a local or parameter is only valid on `out` variables and `in` parameters: {this.keyToken.toError()}" + Compiler.guide("take"));
			}

			this.isNullingField = false;
			return;
		}

		// An element of a raw array is unchecked storage: the value moves out and the slot is left as it was.
		// The code that owns the array is responsible for treating the slot as empty.
		if (target is Bracket { indexCall: null, openToken.kind: Token.Kind.OpenBracket } and not Call)
		{
			this.isNullingField = false;
			return;
		}

		var bindingName = target is DotOperator dot ? dot.nodeB as Name : target as Name;
		if (bindingName?.define is VarDefine memberVar &&
			(memberVar.isGlobal() || target is DotOperator && memberVar.isMember()))
		{
			if (!memberVar.isVar() && !(memberVar.isOut() && memberVar.ownDefine is TypeDefine owner &&
				owner.keyToken.kind == Token.Kind.TupleKeyword))
			{
				throw new Compiler.Error($"`take` on a member field requires an owning `var` field or an `out` tuple field: {this.keyToken.toError()}" + Compiler.guide("take"));
			}

			var fieldTypeName = this.node.getTypeName();
			var fieldTypeDef = this.node.getTypeDefine();
			if (fieldTypeName == null || fieldTypeDef == null)
			{
				throw new Compiler.Error($"Failed to resolve target type of `take`: {this.keyToken.toError()}");
			}

			// An `@unsafe` field is managed by hand: the value moves out and the storage is left as it was.
			if (memberVar.hasAttribute<UnsafeAttribute>() && !memberVar.isGlobal())
			{
				if (fieldTypeName.isWeak() || fieldTypeName.hasPointerMarks())
					throw new Compiler.Error($"`take` requires a strong-owned binding: {this.keyToken.toError()}" + Compiler.guide("take"));
				this.isNullingField = false;
				return;
			}

			if (this.tryResolveConsumingTake(target, memberVar, fieldTypeName, fieldTypeDef)) return;

			validateFieldType(fieldTypeName, fieldTypeDef, this.keyToken);

			var actualTypeDef = fieldTypeDef.getTypeDefine() ?? fieldTypeDef;
			if (CopyAction.findEnclosingGenericType(this.ownDefine) is TypeDefine ownerGenericType &&
				CopyAction.containsGenericParameter(fieldTypeName))
			{
				ownerGenericType.registerGenericTakeAction(this);
			}

			if (actualTypeDef is not GenericDefine)
			{
				actualTypeDef.usesMemberTake = true;
				var usedType = ownModule?.addUsedTypeDefine(actualTypeDef);
				if (usedType != null && fieldTypeName.hasConcreteGenericArgs())
				{
					actualTypeDef.findOrAddGenerics(fieldTypeName);
					usedType.findOrAddGenerics(fieldTypeName);
				}
			}

			this.isNullingField = true;
			return;
		}

		throw new Compiler.Error($"`take` requires an `out` local, an `in` parameter, or an optional (`?`) owning field or global: {this.keyToken.toError()}" + Compiler.guide("take"));
	}

	// `take local.field` on a non-optional owning field moves the field out and destroys the rest of the instance,
	// which ends the `var` local that owned it.
	private bool tryResolveConsumingTake(Node target, VarDefine field, TypeName fieldTypeName, TypeDefine fieldTypeDef)
	{
		if (fieldTypeName.hasQuestionMark() || fieldTypeName.isWeak() || fieldTypeName.hasPointerMarks() || !field.isVar()) return false;
		var actualFieldType = fieldTypeDef.getTypeDefine() ?? fieldTypeDef;
		if (actualFieldType is not GenericDefine { valueType: null } && !actualFieldType.isOwningModifierAllowed()) return false;
		if (target is not DotOperator { nodeA: Name holderName } || holderName is TypeName || holderName.isMe) return false;

		if (holderName.define is not VarDefine holder || !holder.isLocal() || !holder.isVar() || holder.meToken != null || holder.isIteratorBinding)
			throw new Compiler.Error($"`take` of a non-optional field consumes its owner, which must be a `var` local: {this.keyToken.toError()}" + Compiler.guide("take"));

		var holderType = holder.getTypeDefine();
		holderType = holderType?.getTypeDefine() ?? holderType;
		if (holderType == null || holderType.keyToken.kind != Token.Kind.ObjectKeyword || holderType.hasAttribute<CAttribute>() || holderType.deadRoot == null)
			throw new Compiler.Error($"`take` of a non-optional field consumes its owner, which must be an `object`: {this.keyToken.toError()}" + Compiler.guide("take"));

		for (TypeDefine? type = holderType; type != null; type = type.getBaseDefine())
		{
			if (type.finalizer != null)
				throw new Compiler.Error($"Cannot `take` a non-optional field of `{holderType.nameToken.toText()}`: its `fini` would run on an instance without the field: {this.keyToken.toError()}" + Compiler.guide("take"));
		}

		this.isConsuming = true;
		this.isNullingField = false;
		this.consumedLocal = holder;
		this.consumedField = field;
		holder.isConsumedByTake = true;
		return true;
	}

	internal static TakeAction? tryImplicitTake(Node value, Module? module, KeyDefine? owner, CodeScope? scope, Token token)
	{
		var target = unwrapParentheses(value);
		if (target is Name name && name is not TypeName &&
			isTakeTrackedBinding(name.define, out _))
		{
			Strict.checkMove(module, token);
			return new TakeAction(module, owner, scope, token, value);
		}

		if (target is not DotOperator { nodeB: Name { define: VarDefine field } } ||
			!field.isMember() || field.hasAttribute<UnsafeAttribute>() ||
			(!field.isVar() && !(field.isOut() && field.ownDefine is TypeDefine tuple && tuple.keyToken.kind == Token.Kind.TupleKeyword))) return null;

		var type = target.getTypeName();
		if (type == null || !type.hasQuestionMark() || type.isWeak() || type.hasPointerMarks()) return null;
		var take = new TakeAction(module, owner, scope, token, value);
		take.resolveTarget(module);
		Strict.checkMove(module, token);
		return take;
	}

	internal static Node moveFromOwningField(Node value, DataDefine destination, Module? module, KeyDefine? owner, CodeScope? scope, Token token)
	{
		if (unwrapParentheses(value) is not DotOperator || destination.hasAttribute<UnsafeAttribute>()) return value;
		var type = destination.getTypeName();
		if (type == null || type.isWeak() || type.hasPointerMarks()) return value;
		var typeDefine = type.getTypeDefine();
		if ((typeDefine?.getTypeDefine() ?? typeDefine)?.isOwningModifierAllowed() != true) return value;
		if (destination.getEffectiveKeyKind() is not (Token.Kind.VarKeyword or Token.Kind.OutKeyword or Token.Kind.InKeyword)) return value;
		return tryImplicitTake(value, module, owner, scope, token) ?? value;
	}

	internal static void validateFieldType(TypeName resolvedTypeName, TypeDefine resolvedTypeDef, Token errorToken)
	{
		if (!resolvedTypeName.hasQuestionMark() ||
			resolvedTypeName.isWeak() ||
			resolvedTypeName.hasPointerMarks())
		{
			throw new Compiler.Error($"`take` on a field or global requires an optional (`?`) strong-owned binding: {errorToken.toError()}" + Compiler.guide("take"));
		}

		var actualTypeDef = resolvedTypeDef.getTypeDefine() ?? resolvedTypeDef;
		if (actualTypeDef is GenericDefine) return;

		if (!actualTypeDef.isOwningHeapType())
		{
			throw new Compiler.Error($"`take` on a field or global requires an optional (`?`) strong-owned binding: {errorToken.toError()}" + Compiler.guide("take"));
		}
	}

	internal static Node unwrapParentheses(Node expr)
	{
		while (expr is Parentheses paren)
		{
			expr = paren.node;
		}
		return expr;
	}

	internal static void validateOwnershipOperand(Node operand, Token actionToken)
	{
		if (unwrapParentheses(operand) is CopyAction or TakeAction or FreeAction)
			throw new Compiler.Error($"`free`, `take`, and `copy` cannot be nested directly: {actionToken.toError()}" + Compiler.guide("free"));
	}

	private static bool isTakeTrackedBinding(NamedDefine? define, out DataDefine trackedDefine)
	{
		if (define is DataDefine data && data.hasAttribute<UnsafeAttribute>())
		{
			trackedDefine = null!;
			return false;
		}
		if (define is ParamDefine paramDef && paramDef.isIn())
		{
			trackedDefine = paramDef;
			return true;
		}

		if (define is VarDefine localVar &&
			localVar.isLocal() &&
			localVar.meToken == null &&
			localVar.nameToken.kind != Token.Kind.MeKeyword &&
			localVar.isOut())
		{
			trackedDefine = localVar;
			return true;
		}

		trackedDefine = null!;
		return false;
	}

	private sealed class FunctionFlow
	{
		public readonly Dictionary<FuncDefine, HashSet<ValidityPath>> calls = new();
		public readonly HashSet<ValidityPath> entry = new();
		public readonly HashSet<VarDefine> writes = new();
		// What the function may destroy: any instance at all, or instances of these types.
		// `destroyCalls` are the functions that run when those instances go (`free`, `fini`).
		public bool destroysAny;
		public readonly HashSet<TypeDefine> destroys = new();
		public readonly HashSet<FuncDefine> destroyCalls = new();
		// In a function of a generic type: the parameters of that type it may destroy a value of (`Item` in
		// `List<Item>.clear`). What that is depends on the call, so each call fills it in from its receiver.
		public readonly HashSet<GenericDefine> destroysParams = new();
		// For each called function of a generic type: the types it was called on (`List<Text>`), by `typeKey`.
		// `bareCalls` are those called at least once with no such type to read.
		public readonly Dictionary<FuncDefine, Dictionary<string, TypeName>> receivers = new();
		public readonly HashSet<FuncDefine> bareCalls = new();
		public bool unknownWrites;
		public readonly HashSet<ValidityPath> whenTrue = new(), whenFalse = new();
		public HashSet<ValidityPath>? trueReturns, falseReturns;
	}

	private static readonly Dictionary<FuncDefine, FunctionFlow> functionFlows = new();
	private static readonly HashSet<FuncDefine> escapedFunctions = new();
	private static readonly HashSet<Call> resolvedCalls = new();
	private static readonly HashSet<Call> visitedCalls = new();
	private static FunctionFlow? currentFlow;
	private static bool collectingFlow;

	// A text that is the same for two type names that mean the same type, arguments included.
	private static readonly Dictionary<TypeDefine, int> typeIds = new();
	private static string typeKey(TypeName typeName)
	{
		var define = typeName.getTypeDefine();
		define = define?.getTypeDefine() ?? define;
		string text;
		if (define == null) text = "?" + typeName.token.toText();
		else
		{
			if (!typeIds.TryGetValue(define, out var id))
			{
				id = typeIds.Count;
				typeIds.Add(define, id);
			}
			text = id.ToString();
		}
		if (typeName.genericArgs != null)
		{
			text += "<";
			foreach (var generic in typeName.genericArgs)
			{
				if (generic.typeName != null) text += typeKey(generic.typeName);
				text += ",";
			}
			text += ">";
		}
		if (typeName.isWeak()) text += "!";
		if (typeName.hasPointerMarks()) text += "*";
		return text;
	}

	// The type a call is made on: `names` in `names.clear()`, and the type itself in `List<Text>()`.
	private static TypeName? receiverOf(Call? call)
	{
		if (call == null) return null;
		if (call.node is DotOperator dot) return dot.nodeA.getTypeName();
		if (call.node is TypeName constructed) return constructed;
		return null;
	}

	private static void recordReceiver(FunctionFlow flow, FuncDefine callee, TypeName? receiver)
	{
		if (callee.ownDefine is not TypeDefine owner || !owner.isGeneric()) return;
		if (receiver == null || receiver.genericArgs == null)
		{
			flow.bareCalls.Add(callee);
			return;
		}
		if (!flow.receivers.TryGetValue(callee, out var types))
		{
			types = new Dictionary<string, TypeName>();
			flow.receivers.Add(callee, types);
		}
		types.TryAdd(typeKey(receiver), receiver);
	}

	internal static void beginFunctionFlow()
	{
		typeIds.Clear();
		BaseFreeAnalysis.begin();
		functionFlows.Clear();
		escapedFunctions.Clear();
		resolvedCalls.Clear();
		visitedCalls.Clear();
	}

	internal static void registerFunction(FuncDefine function)
	{
		if (function.definition is CodeScope) functionFlows.TryAdd(function, new FunctionFlow());
	}

	internal static void recordFunctionEscape(FuncDefine function) => escapedFunctions.Add(function);
	internal static void recordResolvedCall(Call call) => resolvedCalls.Add(call);

	// `-flowStats`: what the analysis of weak references costs, and how much of it is generic.
	public static bool reportStats;
	private static int collectPasses, carryPasses;
	private static readonly System.Diagnostics.Stopwatch collectTimer = new(), carryTimer = new();
	private static readonly HashSet<FuncDefine> genericCallees = new();
	private static readonly HashSet<string> genericReceivers = new(), genericPairs = new();
	private static int genericCallsBare;

	private static string describeType(TypeName typeName)
	{
		var text = typeName.token.toText();
		if (typeName.genericArgs != null)
		{
			text += "<";
			for (var i = 0; i < typeName.genericArgs.Length; ++i)
			{
				if (i > 0) text += ", ";
				var argument = typeName.genericArgs[i].typeName;
				if (argument != null) text += describeType(argument);
			}
			text += ">";
		}
		if (typeName.isWeak()) text += "!";
		return text;
	}

	private static void countGenericCall(FuncDefine callee, TypeName? receiver)
	{
		if (callee.ownDefine is not TypeDefine owner || !owner.isGeneric()) return;
		genericCallees.Add(callee);
		if (receiver == null || receiver.genericArgs == null)
		{
			++genericCallsBare; // An operator, an implied `init`, a type named by an alias (`Vec3`).
			return;
		}
		var text = describeType(receiver);
		genericReceivers.Add(text);
		genericPairs.Add(text + "." + callee.nameToken.toText() + "#" + callee.GetHashCode());
	}

	private static void reportFlowStats(System.Diagnostics.Stopwatch total)
	{
		var generic = 0;
		var any = 0;
		var ofParameter = 0;
		var bare = 0;
		foreach (var (function, flow) in functionFlows)
		{
			if (function.ownDefine is TypeDefine owner && owner.isGeneric()) ++generic;
			if (flow.destroysAny) ++any;
			if (flow.destroysParams.Count > 0) ++ofParameter;
			if (flow.bareCalls.Count > 0) ++bare;
		}
		System.Console.WriteLine(System.FormattableString.Invariant($"║ ├ # {total.Elapsed.TotalSeconds:F3}s - Weak reference flow: {collectTimer.Elapsed.TotalSeconds:F3}s in {collectPasses} walks of every function, {carryTimer.Elapsed.TotalSeconds:F4}s in {carryPasses} rounds of carrying effects to callers."));
		System.Console.WriteLine($"║ │   {functionFlows.Count} functions, {generic} of a generic type, {any} destroy anything, {ofParameter} a value of a type parameter; {bare} call a function of a generic type with no type to read.");
		System.Console.WriteLine($"║ │   {genericCallees.Count} functions of generic types are called, on {genericReceivers.Count} receiver types, in {genericPairs.Count} pairs; {genericCallsBare} such calls have no type to read (an operator, an implied `init`).");
	}

	internal static void finishFunctionFlow()
	{
		var totalTimer = System.Diagnostics.Stopwatch.StartNew();
		collectPasses = carryPasses = 0;
		collectTimer.Reset();
		carryTimer.Reset();
		genericCallees.Clear();
		genericReceivers.Clear();
		genericPairs.Clear();
		genericCallsBare = 0;

		flowsSettled = false;
		filledEffects.Clear();
		collectFunctionFlow();
		bool changed;
		carryTimer.Start();
		do
		{
			++carryPasses;
			changed = false;
			foreach (var flow in functionFlows.Values)
			{
				foreach (var callee in flow.calls.Keys)
				{
					if (!functionFlows.TryGetValue(callee, out var effects)) continue;
					foreach (var global in effects.writes) changed |= flow.writes.Add(global);
					if (effects.unknownWrites && !flow.unknownWrites)
					{
						flow.unknownWrites = true;
						changed = true;
					}
					changed |= mergeDestroys(flow, effects);
					changed |= fillInParams(flow, callee, effects);
				}
				// A function that runs because a value goes was found by walking the type of that value, with
				// its arguments: what it destroys of its type's parameters is in the flow already.
				foreach (var callee in new List<FuncDefine>(flow.destroyCalls))
				{
					if (!functionFlows.TryGetValue(callee, out var effects))
					{
						if (!flow.destroysAny) { flow.destroysAny = true; changed = true; }
						continue;
					}
					foreach (var global in effects.writes) changed |= flow.writes.Add(global);
					if (effects.unknownWrites && !flow.unknownWrites)
					{
						flow.unknownWrites = true;
						changed = true;
					}
					changed |= mergeDestroys(flow, effects);
				}
			}
		} while (changed);
		carryTimer.Stop();
		flowsSettled = true;
		filledEffects.Clear();

		// Infer guarantees without caller entry facts.
		do
		{
			changed = false;
			foreach (var flow in functionFlows.Values)
			{
				flow.calls.Clear();
				flow.trueReturns = flow.falseReturns = null;
			}
			collectFunctionFlow();
			foreach (var flow in functionFlows.Values)
			{
				if (flow.trueReturns != null)
					foreach (var fact in flow.trueReturns) changed |= flow.whenTrue.Add(fact);
				if (flow.falseReturns != null)
					foreach (var fact in flow.falseReturns) changed |= flow.whenFalse.Add(fact);
			}
		} while (changed);

		foreach (var flow in functionFlows.Values) flow.calls.Clear();
		collectFunctionFlow();
		foreach (var call in resolvedCalls)
			if (!visitedCalls.Contains(call) && call.funcDefine is FuncDefine callee) escapedFunctions.Add(callee);

		do
		{
			changed = false;
			// Start with no caller assumptions, so recursive calls cannot establish
			// facts by relying on their own inferred entry conditions.
			var incoming = new Dictionary<FuncDefine, HashSet<ValidityPath>>();
			foreach (var flow in functionFlows.Values)
			{
				foreach (var (callee, facts) in flow.calls)
				{
					if (incoming.TryGetValue(callee, out var previous)) previous.IntersectWith(facts);
					else incoming.Add(callee, new HashSet<ValidityPath>(facts));
				}
			}
			foreach (var (function, flow) in functionFlows)
			{
				if (function.keyToken.kind == Token.Kind.FuncKeyword &&
					!function.hasAttribute<CAttribute>() && !escapedFunctions.Contains(function) &&
					incoming.TryGetValue(function, out var facts))
					foreach (var fact in facts) changed |= flow.entry.Add(fact);
			}
			if (changed)
			{
				foreach (var flow in functionFlows.Values) flow.calls.Clear();
				collectFunctionFlow();
			}
		} while (changed);
		foreach (var function in functionFlows.Keys) validateFunctionInvalidation(function);
		validateDefaultInits();
		BaseFreeAnalysis.finish();
		if (reportStats) reportFlowStats(totalTimer);
	}

	private static void recordReturnFacts(Node result, OwnershipState state, bool hasCleanup,
		bool outcome, ref HashSet<ValidityPath>? facts)
	{
		result = unwrapBooleanCondition(result, ref outcome);
		if (result is Literal literal && literal.token.kind == (outcome ? Token.Kind.FalseLiteral : Token.Kind.TrueLiteral)) return;
		
		var exit = new OwnershipState(state);
		if (hasCleanup) exit.valid.Clear();
		else if (canRefineReturnCondition(result))
			refineNilCondition(result, exit, outcome);
		
		exit.valid.RemoveWhere(path => path.parent != null || !isGlobalFact(path));
		
		if (facts == null) facts = exit.valid;
		else facts.IntersectWith(exit.valid);
	}

	private static Node unwrapBooleanCondition(Node condition, ref bool outcome)
	{
		while (true)
		{
			condition = unwrapParentheses(condition);
			if (condition is UnaryOperator { token.kind: Token.Kind.ExclamationMark, funcDefine: null } negation)
			{
				outcome = !outcome;
				condition = negation.node;
				continue;
			}
			
			if (condition is not BinaryOperator { funcDefine: null } comparison ||
				comparison.token.kind is not (Token.Kind.IsEqualOperator or Token.Kind.NotEqualOperator)) return condition;
			
			var left = unwrapParentheses(comparison.nodeA);
			var right = unwrapParentheses(comparison.nodeB);
			if (left is Literal { token.kind: Token.Kind.TrueLiteral or Token.Kind.FalseLiteral }) (left, right) = (right, left);
			if (right is not Literal { token.kind: Token.Kind.TrueLiteral or Token.Kind.FalseLiteral } literal) return condition;
			
			if ((literal.token.kind == Token.Kind.TrueLiteral) != (comparison.token.kind == Token.Kind.IsEqualOperator))
				outcome = !outcome;
			
			condition = left;
		}
	}

	private static bool canRefineReturnCondition(Node condition)
	{
		if (unwrapParentheses(condition) is not BinaryOperator comparison) return true;
		if (comparison.token.kind is not (Token.Kind.AndKeyword or Token.Kind.OrKeyword)) return true;

		return isPureNilCondition(comparison);
	}

	private static bool isPureNilCondition(Node condition)
	{
		if (unwrapParentheses(condition) is not BinaryOperator comparison || comparison.funcDefine != null)
			return false;
		
		if (comparison.token.kind is Token.Kind.AndKeyword or Token.Kind.OrKeyword)
			return isPureNilCondition(comparison.nodeA) && isPureNilCondition(comparison.nodeB);
		
		if (comparison.token.kind is not (Token.Kind.IsEqualOperator or Token.Kind.NotEqualOperator)) return false;
		
		var left = unwrapParentheses(comparison.nodeA);
		var right = unwrapParentheses(comparison.nodeB);
		return
			(left is Name && right is Literal { token.kind: Token.Kind.NoneLiteral }) ||
			(right is Name && left is Literal { token.kind: Token.Kind.NoneLiteral });
	}

	private static void collectFunctionFlow()
	{
		collectingFlow = true;
		++collectPasses;
		collectTimer.Start();
		try
		{
			foreach (var (function, flow) in functionFlows)
			{
				currentFlow = flow;
				validateFunctionInvalidation(function);
			}
		}
		finally { collectingFlow = false; currentFlow = null; collectTimer.Stop(); }
	}

	// What a call of `callee` on each type it was called on destroys of the parameters of its type.
	private static bool fillInParams(FunctionFlow flow, FuncDefine callee, FunctionFlow effects)
	{
		if (effects.destroysParams.Count == 0 || flow.destroysAny) return false;
		var before = flow.destroys.Count + flow.destroysParams.Count + flow.destroyCalls.Count;
		if (flow.bareCalls.Contains(callee) || !flow.receivers.TryGetValue(callee, out var types)) flow.destroysAny = true;
		else
		{
			foreach (var receiver in types.Values) fillIn(flow, effects, receiver);
		}
		return flow.destroysAny || before != flow.destroys.Count + flow.destroysParams.Count + flow.destroyCalls.Count;
	}

	// `effects` are those of a function of a generic type, called on a value of type `receiver`: each parameter
	// it destroys a value of is the argument `receiver` has in that place. An argument that is weak owns nothing,
	// and one that is a parameter where the call is written stays a parameter there.
	private static void fillIn(FunctionFlow into, FunctionFlow effects, TypeName? receiver)
	{
		if (effects.destroysParams.Count == 0) return;
		var define = receiver?.getTypeDefine();
		define = define?.getTypeDefine() ?? define;
		foreach (var parameter in effects.destroysParams)
		{
			TypeName? argument = null;
			if (define != null && parameter.ownDefine == define && receiver!.genericArgs != null && parameter.index < receiver.genericArgs.Length)
				argument = receiver.genericArgs[parameter.index].typeName;
			if (argument == null)
			{
				into.destroysAny = true; // Called on another type than its own, or on one named without its arguments.
				return;
			}
			addDestroyed(into, argument);
		}
	}

	// The effects of calling `callee` on a value of type `receiver`, for a function of a generic type.
	private static bool flowsSettled;
	private static readonly Dictionary<(FuncDefine, string), FunctionFlow> filledEffects = new();
	private static FunctionFlow filledIn(FuncDefine callee, FunctionFlow effects, TypeName? receiver)
	{
		var key = (callee, receiver == null ? "" : typeKey(receiver));
		if (flowsSettled && filledEffects.TryGetValue(key, out var known)) return known;

		var filled = new FunctionFlow();
		filled.destroysAny = effects.destroysAny;
		filled.unknownWrites = effects.unknownWrites;
		filled.destroys.UnionWith(effects.destroys);
		filled.writes.UnionWith(effects.writes);
		fillIn(filled, effects, receiver);
		// What goes with the arguments runs its `fini` and `free` too.
		foreach (var destroyCall in new List<FuncDefine>(filled.destroyCalls))
		{
			if (!functionFlows.TryGetValue(destroyCall, out var called))
			{
				filled.destroysAny = true;
				continue;
			}
			mergeDestroys(filled, called);
			filled.writes.UnionWith(called.writes);
			if (called.unknownWrites) filled.unknownWrites = true;
		}
		if (flowsSettled) filledEffects.Add(key, filled);
		return filled;
	}

	// Takes over what `from` destroys. Its type parameters come along only inside one function (`sameFunction`):
	// across a call they are filled in from the receiver, by `fillInParams`.
	private static bool mergeDestroys(FunctionFlow into, FunctionFlow from, bool sameFunction = false)
	{
		var changed = false;
		if (from.destroysAny && !into.destroysAny)
		{
			into.destroysAny = true;
			changed = true;
		}
		foreach (var type in from.destroys) changed |= into.destroys.Add(type);
		if (sameFunction)
		{
			foreach (var parameter in from.destroysParams) changed |= into.destroysParams.Add(parameter);
		}
		foreach (var call in from.destroyCalls) changed |= into.destroyCalls.Add(call);
		return changed;
	}

	// A value of this type goes: the type itself, and what it owns through its fields and type arguments.
	private static void addDestroyed(FunctionFlow flow, TypeName? typeName, int depth = 0, bool viaField = false)
	{
		if (typeName == null || typeName.isWeak()) return;
		if (depth > 16)
		{
			flow.destroysAny = true;
			return;
		}
		if (typeName.genericArgs != null)
		{
			foreach (var generic in typeName.genericArgs) addDestroyed(flow, generic.typeName, depth + 1, viaField);
		}
		if (typeName.hasPointerMarks()) return;
		var define = typeName.getTypeDefine();
		define = define?.getTypeDefine() ?? define;
		if (define == null)
		{
			flow.destroysAny = true; // A tuple or another type with no definition to walk.
			return;
		}
		// A field whose type is a parameter of its own type is covered by the type arguments of the value.
		if (viaField && define is GenericDefine) return;
		var hasArguments = typeName.genericArgs != null && define.genericDefines != null && typeName.genericArgs.Length == define.genericDefines.Length;
		addDestroyedType(flow, define, depth, hasArguments);
	}

	// `hasArguments`: the type was named with its arguments, which `addDestroyed` has walked.
	private static void addDestroyedType(FunctionFlow flow, TypeDefine type, int depth, bool hasArguments = false)
	{
		if (type is GenericDefine generic)
		{
			if (generic.valueType != null) return;
			// A parameter of a type is filled in at each call, from the type the function is called on.
			if (generic.ownDefine is TypeDefine) flow.destroysParams.Add(generic);
			else flow.destroysAny = true; // A parameter of a function may be anything.
			return;
		}
		if (type.isUnion()) return; // A `union` never destructs and holds no owner.
		if (type.isTrait())
		{
			flow.destroysAny = true; // An owned trait binding holds any type that implements it.
			return;
		}
		// What a generic type destroys of its parameters is known only with its arguments.
		if (type.isGeneric() && !hasArguments) flow.destroysAny = true;
		if (!flow.destroys.Add(type)) return;

		if (type.freeFuncDefine != null) flow.destroyCalls.Add(type.freeFuncDefine);
		if (type.killFuncDefine != null) flow.destroyCalls.Add(type.killFuncDefine);

		TypeDefine? current = type;
		while (current != null)
		{
			if (current != type && current.isGeneric()) flow.destroysAny = true; // The arguments of a base are not walked.
			if (current.definition is CodeScope code)
			{
				if (code.funcDefines != null)
				{
					foreach (var function in code.funcDefines)
					{
						if (function.keyToken.kind == Token.Kind.FiniKeyword) flow.destroyCalls.Add(function);
					}
				}
				if (code.varDefines != null)
				{
					foreach (var field in code.varDefines)
					{
						if (!field.isMember() || field.isRef()) continue;
						addDestroyed(flow, field.getTypeName(), depth + 1, true);
					}
				}
			}
			current = current.getBaseDefine();
		}
	}

	// What a `free` of this expression may destroy.
	private static void addFreed(FunctionFlow flow, Node node)
	{
		var types = AllLoopAnalysis.freedTypes(node);
		if (types.Count == 0)
		{
			var define = node.getTypeName()?.getTypeDefine();
			define = define?.getTypeDefine() ?? define;
			if (define == null || define.isTrait()) flow.destroysAny = true;
			else addDestroyed(flow, node.getTypeName());
			return;
		}

		// The owner of an `all` loop is an entity the loop visits, so only a type that has the loop's aspects.
		AllAction? loop = null;
		if (unwrapParentheses(node) is Name { define: VarDefine binding }) loop = AllAction.loopOfOwner(binding);
		foreach (var type in types)
		{
			if (loop != null && !loop.mayVisit(type)) continue;
			addDestroyedType(flow, type, 0);
		}
	}

	// Whether a weak reference of type `reference` may point at an instance of one of the destroyed types.
	private static bool mayPointAt(TypeName? reference, FunctionFlow effects)
	{
		if (effects.destroysAny || effects.destroysParams.Count > 0) return true; // A type parameter may be anything.
		if (effects.destroys.Count == 0) return false;
		var define = reference?.getTypeDefine();
		define = define?.getTypeDefine() ?? define;
		if (define == null || define is GenericDefine || define.isTrait()) return true;
		foreach (var destroyed in effects.destroys)
		{
			if (destroyed == define || destroyed.isDerivedFrom(define) || define.isDerivedFrom(destroyed)) return true;
		}
		return false;
	}

	// The destroy effects of one statement, with those of the functions that run for it.
	private static FunctionFlow closeDestroys(FunctionFlow local)
	{
		foreach (var callee in new List<FuncDefine>(local.destroyCalls))
		{
			if (functionFlows.TryGetValue(callee, out var effects)) mergeDestroys(local, effects);
			else local.destroysAny = true;
		}
		return local;
	}

	// After something was destroyed, a checked weak variable stays checked only if it cannot point at it.
	private static void forgetDestroyed(OwnershipState state, FunctionFlow effects)
	{
		state.valid.RemoveWhere(path =>
			path.parent != null ||
			path.binding is not VarDefine variable ||
			variable.getTypeName()?.isWeak() != true ||
			mayPointAt(variable.getTypeName(), effects)
		);
	}

	private static bool isGlobalFact(ValidityPath path) =>
		(path.parent == null) &&
		path.binding is VarDefine variable &&
		variable.isGlobal();

	// `receiver` is the type of the value a destructor runs for, where there is no `call` to read it from.
	private static void analyzeCallEffect(FuncDefine? callee, OwnershipState state, Call? call = null, TypeName? receiver = null)
	{
		// A function of a `@flags` set is integer operations written where it is called: nothing else runs.
		if (callee != null && callee.flagsOp != FlagsOp.None) return;

		// A call through a trait runs one of the functions that implement it.
		if (callee != null && !functionFlows.ContainsKey(callee) && AllLoopAnalysis.implementationsOf(callee) is { } targets)
		{
			foreach (var target in targets) analyzeCallEffect(target, state, call, receiver);
			return;
		}

		if (collectingFlow && currentFlow != null && callee != null)
		{
			if (call != null) visitedCalls.Add(call);
			if (receiver == null) receiver = receiverOf(call);
			if (reportStats && collectPasses == 1) countGenericCall(callee, receiver);
			recordReceiver(currentFlow, callee, receiver);
			
			var facts = new HashSet<ValidityPath>(state.valid);
			facts.RemoveWhere(path => !isGlobalFact(path));
			
			if (currentFlow.calls.TryGetValue(callee, out var previous)) previous.IntersectWith(facts);
			else currentFlow.calls.Add(callee, facts);
		}
		
		if (callee != null && functionFlows.TryGetValue(callee, out var effects))
		{
			if (effects.destroysParams.Count > 0) effects = filledIn(callee, effects, receiver ?? receiverOf(call));
			state.valid.RemoveWhere(path =>
				isGlobalFact(path) &&
				path.binding is VarDefine global && (
					effects.unknownWrites ||
					effects.writes.Contains(global) ||
					global.getTypeName()?.isWeak() == true &&
					mayPointAt(global.getTypeName(), effects)
				)
			);
		}
		else if (callee?.hasAttribute<CAttribute>() != true)
		{
			if (currentFlow != null) currentFlow.unknownWrites = true;
			state.valid.RemoveWhere(isGlobalFact);
		}
	}

	internal static void validateFunctionInvalidation(FuncDefine funcDef)
	{
		if (funcDef.definition is not CodeScope codeScope) return;

		var invalidated = new OwnershipState();
		if (functionFlows.TryGetValue(funcDef, out var flow)) invalidated.valid.UnionWith(flow.entry);

		var frame = new ExitFrame(null, false);
		if (funcDef.parameters != null)
		{
			foreach (var param in funcDef.parameters)
			{
				if (param.isIn()) frame.bindings.Add(param);
			}
		}
		
		var outerFunction = analyzedFunction;
		analyzedFunction = funcDef;
		var outerInitOwner = fallibleInitOwner;
		var outerInitMe = fallibleInitMe;
		fallibleInitOwner = null;
		fallibleInitMe = null;
		if (Lowering.initReports(funcDef))
		{
			fallibleInitOwner = funcDef.ownDefine as TypeDefine;
			if (fallibleInitOwner != null && fallibleInitOwner.abortFuncDefine != null && fallibleInitOwner.isStorageHost())
			{
				funcDef.ownModule?.addUsedFuncDefine(fallibleInitOwner.abortFuncDefine);
				if (fallibleInitOwner.ownModule != funcDef.ownModule) fallibleInitOwner.abortFuncDefine.isUsedByOtherModules = true;
			}
			if (fallibleInitOwner != null && (fallibleInitOwner.isObject() || fallibleInitOwner.isMemory() || fallibleInitOwner.isEntity()) && fallibleInitOwner.getBaseDefine() != null && funcDef.constructorSetup.Length != 0)
				fallibleInitMe = funcDef.constructorSetup[0] as VarDefine;
		}
		try
		{
			if (funcDef.initSetupBefore != null) funcDef.initSetupBefore.Clear();
			if (funcDef.defaultInits != null) funcDef.defaultInits.Clear();
			if (funcDef.genericDefaults != null) funcDef.genericDefaults.Clear();
			var outerStatement = setupStatement;
			setupStatement = null;
			try
			{
				if (analyzeScope(codeScope, invalidated, null, frame)) checkInitExit(invalidated, null);
			}
			finally { setupStatement = outerStatement; }
			funcDef.isInitSetupAnalyzed = true;
		}
		finally
		{
			fallibleInitOwner = outerInitOwner;
			fallibleInitMe = outerInitMe;
			analyzedFunction = outerFunction;
		}
	}

	// The type whose fallible `init` is being analyzed: its owning fields are tracked like locals.
	private static TypeDefine? fallibleInitOwner;

	private static bool isOwningField(VarDefine field)
	{
		if (!field.isMember() || field.hasAttribute<UnsafeAttribute>()) return false;
		if (field.getTypeName() is not TypeName type || type.isWeak() || type.hasPointerMarks()) return false;
		if (field.isIndirectRef(type)) return false;
		if (type.getTypeDefine() is not TypeDefine typeDef) return false;
		var actualType = typeDef.getTypeDefine() ?? typeDef;
		return actualType.isOwningModifierAllowed() && !actualType.hasAttribute<CAttribute>();
	}

	private static void recordFieldAssignment(Node lhs, OwnershipState state, bool isGenerated)
	{
		// Every `init` tracks its fields, so a second assignment can drop the first; only a fallible one frees them on failure.
		if (analyzedFunction == null || analyzedFunction.keyToken.kind != Token.Kind.InitKeyword) return;
		if (analyzedFunction.ownDefine is not TypeDefine initOwner) return;
		if (lhs is not DotOperator dot || unwrapParentheses(dot.nodeA) is not Name { isMe: true }) return;
		if (dot.nodeB is not Name { define: VarDefine field } || field.ownDefine != initOwner) return;
		// The generated binding of an aspect field to its slot builds nothing; only `me.field = Aspect(args)` does.
		if (isOwningField(field) || (!isGenerated && isAspectField(field))) state.assignField(field);
	}

	// An aspect built by `me.field = Aspect(args)` is dropped again when the entity's `init` fails later.
	private static bool isAspectField(VarDefine field)
	{
		if (!field.isMember() || field.getTypeName() is not TypeName type || type.isWeak() || type.hasPointerMarks()) return false;
		var typeDef = type.getTypeDefine();
		var actualType = typeDef?.getTypeDefine() ?? typeDef;
		return actualType != null && actualType.isAspect() && actualType.freeFuncDefine != null;
	}

	// A failure exit of a fallible `init` also drops the owning fields of `me` assigned so far.
	private static VarDefine[] withFieldFrees(VarDefine[] frees, OwnershipState state, Token where)
	{
		if (fallibleInitOwner == null || fallibleInitOwner.definition is not CodeScope scope) return frees;

		var all = new List<VarDefine>(frees);
		var fieldCount = scope.varDefines == null ? 0 : scope.varDefines.Length;
		for (var i = fieldCount - 1; i >= 0; --i)
		{
			var field = scope.varDefines![i];
			if (!state.fieldMayBeAssigned(field)) continue;
			if (!state.fieldIsAssigned(field))
				throw new Compiler.Error($"Field `{field.nameToken.toText()}` is assigned on only some paths to this failure: {where.toError()}" + Compiler.guide("definiteAssignment"));

			all.Add(field);
			var typeDef = field.getTypeName()!.getTypeDefine()!;
			var actualType = typeDef.getTypeDefine() ?? typeDef;
			if (actualType.freeFuncDefine is FuncDefine destructor)
			{
				if (collectingFlow) analyzeCallEffect(destructor, new OwnershipState(state), null, field.getTypeName());
				field.ownModule?.addUsedFuncDefine(destructor);
				if (destructor.ownModule != field.ownModule) destructor.isUsedByOtherModules = true;
			}
		}

		// `me` in the list stands for the base part, which a successful base call completed.
		if (fallibleInitMe != null && state.fieldMayBeAssigned(fallibleInitMe))
		{
			if (!state.fieldIsAssigned(fallibleInitMe))
				throw new Compiler.Error($"The base `init` has run on only some paths to this failure: {where.toError()}" + Compiler.guide("init"));
			all.Add(fallibleInitMe);
			// A `memory` type releases its allocation instead.
			if (!fallibleInitOwner.isMemory()) markBaseDestructors(fallibleInitOwner, state);
		}
		return all.ToArray();
	}

	private static VarDefine? fallibleInitMe; // The `me` of a fallible `init` whose type has a base part.

	private static void markBaseDestructor(TypeDefine owner, FuncDefine destructor, OwnershipState state)
	{
		if (collectingFlow) analyzeCallEffect(destructor, new OwnershipState(state));
		owner.ownModule?.addUsedFuncDefine(destructor);
		if (destructor.ownModule != owner.ownModule) destructor.isUsedByOtherModules = true;
	}

	private static void markBaseDestructors(TypeDefine owner, OwnershipState state)
	{
		for (var type = owner.getBaseDefine(); type != null; type = type.getBaseDefine())
		{
			if (type.finalizer != null) markBaseDestructor(owner, type.finalizer, state);
			if (type.definition is not CodeScope scope || scope.varDefines == null) continue;
			foreach (var field in scope.varDefines)
			{
				if (!isOwningField(field) || field.isOut()) continue;
				var typeDef = field.getTypeName()!.getTypeDefine()!;
				var actualType = typeDef.getTypeDefine() ?? typeDef;
				if (actualType.freeFuncDefine != null) markBaseDestructor(owner, actualType.freeFuncDefine, state);
			}
		}
	}

	// The handlers of a failed base call start with the base part not built.
	private static void clearFailedBase(Node left, OwnershipState state)
	{
		if (fallibleInitMe == null) return;
		var node = unwrapParentheses(left);
		while (node is FailHandler inner) node = unwrapParentheses(inner.node);
		if (node is Call { baseInitOwner: not null }) state.unassignField(fallibleInitMe);
	}

	private sealed class OwnershipState
	{
		public readonly HashSet<ValidityPath> valid = new();
		private readonly HashSet<VarDefine> unset = new();
		private readonly HashSet<VarDefine> assigned = new();

		// A local of a `struct`, `union` or `tuple` declared without a value. It may be filled field by field, or by
		// a function it is lent to, so it is read only after the first of those.
		private readonly HashSet<VarDefine> blank = new();
		public void fill(VarDefine local) { blank.Remove(local); }
		public bool isBlank(VarDefine local) => blank.Contains(local);

		public void declare(VarDefine local)
		{
			if (tracksBlank(local)) blank.Add(local);
			else blank.Remove(local);
			if (!tracksAssignment(local)) return;

			unset.Add(local);
			assigned.Remove(local);
		}

		public void write(VarDefine local)
		{
			unset.Remove(local);
			assigned.Add(local);
		}

		public void read(VarDefine local, Token token)
		{
			if (blank.Contains(local))
			{
				var name = local.nameToken.toText();
				throw new Compiler.Error($"Local `{name}` is read before anything was assigned to it. Assign it (`{name} = ...`), or a field of it, first: {token.toError()}" + Compiler.guide("definiteAssignment"));
			}
			if (unset.Contains(local))
			{
				var hint = "";
				var type = local.getTypeDefine();
				type = type?.getTypeDefine() ?? type;
				var typeName = local.getTypeName();
				if (type != null && typeName != null && typeName.hasPointerMarks() != true && isBuiltByInit(type))
				{
					var name = local.nameToken.toText();
					hint = $" A `piece` is built by its `init`: write `{local.keyToken.toText()} {name} = {type.nameToken.toText()}(...)`, with the type's arguments if it is generic.";
				}
				throw new Compiler.Error($"Local `{local.nameToken.toText()}` must be assigned before use.{hint} {token.toError()}" + Compiler.guide("definiteAssignment"));
			}
		}

		public bool mayBeUnset(VarDefine local) => unset.Contains(local);
		public bool mayBeAssigned(VarDefine local) => !unset.Contains(local) || assigned.Contains(local);
		public void leave(VarDefine local) { unset.Remove(local); assigned.Remove(local); blank.Remove(local); }

		private readonly HashSet<object> maybeConsumed = new();
		private readonly HashSet<object> definitelyHandled = new();

		private readonly HashSet<VarDefine> fieldsAssigned = new(); // On every path.
		private readonly HashSet<VarDefine> fieldsMaybeAssigned = new(); // On some path.

		public void assignField(VarDefine field) { fieldsAssigned.Add(field); fieldsMaybeAssigned.Add(field); }
		public void unassignField(VarDefine field) { fieldsAssigned.Remove(field); fieldsMaybeAssigned.Remove(field); }
		public bool fieldIsAssigned(VarDefine field) => fieldsAssigned.Contains(field);
		public bool fieldMayBeAssigned(VarDefine field) => fieldsMaybeAssigned.Contains(field);

		// Full setup of `me` in an `init`: every field of the type, and the base part (`InitSetup.basePart`).
		private readonly HashSet<object> setupAll = new(); // Set up on every path.
		private readonly HashSet<object> setupSome = new(); // Set up on some path.

		public void setUp(object part) { setupAll.Add(part); setupSome.Add(part); }
		public bool isSetUp(object part) => setupAll.Contains(part);
		public bool mayBeSetUp(object part) => setupSome.Contains(part);

		public OwnershipState() {}
		public OwnershipState(OwnershipState other)
		{
			setupAll.UnionWith(other.setupAll);
			setupSome.UnionWith(other.setupSome);
			fieldsAssigned.UnionWith(other.fieldsAssigned);
			fieldsMaybeAssigned.UnionWith(other.fieldsMaybeAssigned);
			valid.UnionWith(other.valid);
			unset.UnionWith(other.unset);
			assigned.UnionWith(other.assigned);
			blank.UnionWith(other.blank);
			maybeConsumed.UnionWith(other.maybeConsumed);
			definitelyHandled.UnionWith(other.definitelyHandled);
		}
		
		public bool Contains(object binding) => maybeConsumed.Contains(binding);
		public bool isHandled(object binding) => definitelyHandled.Contains(binding);
		public void markNil(object binding) => definitelyHandled.Add(binding);
		public void Add(object binding) { maybeConsumed.Add(binding); definitelyHandled.Add(binding); }
		public void Remove(object binding) { maybeConsumed.Remove(binding); definitelyHandled.Remove(binding); }
		public bool IsSubsetOf(OwnershipState other) => maybeConsumed.IsSubsetOf(other.maybeConsumed) && other.valid.IsSubsetOf(valid) &&
			unset.IsSubsetOf(other.unset) && assigned.IsSubsetOf(other.assigned) && blank.IsSubsetOf(other.blank) &&
			other.definitelyHandled.IsSubsetOf(definitelyHandled) &&
			fieldsMaybeAssigned.IsSubsetOf(other.fieldsMaybeAssigned) && other.fieldsAssigned.IsSubsetOf(fieldsAssigned) &&
			setupSome.IsSubsetOf(other.setupSome) && other.setupAll.IsSubsetOf(setupAll);
		
		public void merge(OwnershipState other)
		{
			valid.IntersectWith(other.valid);
			unset.UnionWith(other.unset);
			blank.UnionWith(other.blank);
			assigned.UnionWith(other.assigned);
			maybeConsumed.UnionWith(other.maybeConsumed);
			definitelyHandled.IntersectWith(other.definitelyHandled);
			fieldsAssigned.IntersectWith(other.fieldsAssigned);
			fieldsMaybeAssigned.UnionWith(other.fieldsMaybeAssigned);
			setupAll.IntersectWith(other.setupAll);
			setupSome.UnionWith(other.setupSome);
		}

		public void replace(OwnershipState other)
		{
			valid.Clear();
			valid.UnionWith(other.valid);
			unset.Clear();
			unset.UnionWith(other.unset);
			blank.Clear();
			blank.UnionWith(other.blank);
			assigned.Clear();
			assigned.UnionWith(other.assigned);
			maybeConsumed.Clear();
			definitelyHandled.Clear();
			maybeConsumed.UnionWith(other.maybeConsumed);
			definitelyHandled.UnionWith(other.definitelyHandled);
			fieldsAssigned.Clear();
			fieldsAssigned.UnionWith(other.fieldsAssigned);
			fieldsMaybeAssigned.Clear();
			fieldsMaybeAssigned.UnionWith(other.fieldsMaybeAssigned);
			setupAll.Clear();
			setupAll.UnionWith(other.setupAll);
			setupSome.Clear();
			setupSome.UnionWith(other.setupSome);
		}
	}

	// --- Full setup of `me` in an `init`.
	// At every exit that is not a failure, every field of the type is set up and the base part is built exactly once.
	// A field no path assigns takes its default, written at the exit, or earlier where `me` is first used as a whole.

	private static readonly object initBasePart = new();
	private static readonly object initDelegated = new();
	private static bool readsFieldOfMe; // The `me` being visited is the left side of a field access, not a use of the whole instance.
	private static Node? setupStatement; // The innermost statement being analyzed: defaults a whole use needs are written before it.

	// A first walk over a statement of the `init` body that holds other statements (a branch, a loop). When `me` is used
	// as a whole somewhere inside, the defaults of the fields the statement does not assign are written before the whole
	// statement, so that a use in one branch, or in a loop, does not leave a field set up on some paths only.
	private sealed class SetupDiscovery
	{
		internal readonly HashSet<VarDefine> needed = new();
		internal readonly HashSet<VarDefine> assigned = new();
		internal bool needsBase;
		internal bool hasInitCall;
		internal Token? firstUse;
		internal string firstUseWhere = "";
	}
	private static SetupDiscovery? setupDiscovery;

	// The type whose `init` is being analyzed, when its fields are subject to the full-setup rules.
	private static TypeDefine? setupOwner()
	{
		if (analyzedFunction == null || analyzedFunction.keyToken.kind != Token.Kind.InitKeyword) return null;
		// A named initializer (`init unit = T(1, 0)`) builds through another `init`.
		if (analyzedFunction.isAlias || analyzedFunction.ownDefine is not TypeDefine owner) return null;
		if (owner.isUnion() || InitDefault.isHeaderType(owner)) return null;
		return owner;
	}

	private static bool isSetupField(VarDefine field, TypeDefine owner)
	{
		if (field.hasAttribute<UnsetAttribute>()) return false; // Left as it is on purpose, such as padding in an external layout.
		return field.meToken != null && !field.isDef() && !field.isCompilerGenerated && field.flexibleArrayToken == null && field.ownDefine == owner;
	}

	// The `init()` of the base type, or null when the base part needs nothing or needs arguments.
	private static bool needsBaseCall(TypeDefine owner, out FuncDefine? baseDefault)
	{
		baseDefault = null;
		if (owner.isMemory()) return true;
		var baseType = owner.getBaseDefine();
		if (baseType == null || InitDefault.isHeaderType(baseType) || baseType.definition is not CodeScope scope || scope.funcDefines == null) return false;
		var hasInit = false;
		foreach (var function in scope.funcDefines)
		{
			if (function.keyToken.kind == Token.Kind.InitKeyword && function.nameToken.kind != Token.Kind.LowerCaseWord && function.extensionScope == null) hasInit = true;
		}
		if (!hasInit) return false;
		var found = InitDefault.findInit(baseType);
		if (found != null && !Lowering.initReports(found)) baseDefault = found;
		return true;
	}

	private static void markUsedInit(FuncDefine init, OwnershipState state)
	{
		if (collectingFlow) analyzeCallEffect(init, new OwnershipState(state));
		var user = analyzedFunction!;
		var module = user.ownModule;
		module?.addUsedFuncDefine(init, true);
		if (init.ownModule != module) init.isUsedByOtherModules = true;
		if (user.defaultInits == null) user.defaultInits = new List<FuncDefine>();
		if (!user.defaultInits.Contains(init)) user.defaultInits.Add(init);
	}

	// After every `init` is analyzed: an `init()` the compiler could not write is an error once something constructs with it.
	// (Defaults cannot construct each other without end: a type that holds itself through plain fields is rejected as a type.)
	private static void validateDefaultInits()
	{
		// A field of a generic parameter's type has the default of the type each specialization binds it to.
		foreach (var function in functionFlows.Keys)
		{
			if (function.genericDefaults == null || function.ownDefine is not TypeDefine owner || owner.usedGenerics == null) continue;
			if (function.isInjectedInit && !function.isInjectedInitUsed) continue;
			foreach (var bindings in owner.usedGenerics)
			{
				foreach (var field in function.genericDefaults)
				{
					var bound = field.getTypeName()?.substituteGenerics(owner, bindings);
					var kind = InitDefault.of(field, bound, out var boundInit);
					if (kind == InitDefaultKind.Unknown) continue; // Bound to another generic parameter; its own specializations are checked.
					if (kind == InitDefaultKind.None)
					{
						var reason = InitDefault.describeMissing(field, bound);
						throw new Compiler.Error($"`{owner.nameToken.toText()}` leaves `{field.nameToken.toText()}` to its default, and {reason}. Assign it in the `init`, or use a type with an `init()`: {field.nameToken.toError()}" + Compiler.guide("init"));
					}
					if (boundInit == null) continue;
					owner.ownModule?.addUsedFuncDefine(boundInit, true);
					if (boundInit.ownModule != owner.ownModule) boundInit.isUsedByOtherModules = true;
					if (function.defaultInits == null) function.defaultInits = new List<FuncDefine>();
					if (!function.defaultInits.Contains(boundInit)) function.defaultInits.Add(boundInit);
				}
			}
		}

		// A compiler-written `init()` that would run one the compiler could not write cannot be written either.
		bool changed;
		do
		{
			changed = false;
			foreach (var function in functionFlows.Keys)
			{
				if (!function.isInjectedInit || function.injectedInitError != null || function.defaultInits == null) continue;
				foreach (var init in function.defaultInits)
				{
					if (init.injectedInitError == null) continue;
					function.injectedInitError = init.injectedInitError;
					changed = true;
					break;
				}
			}
		} while (changed);

		var pending = new List<FuncDefine>();
		foreach (var function in functionFlows.Keys)
		{
			if (function.defaultInits == null) continue;
			if (!function.isInjectedInit || function.isInjectedInitUsed) pending.Add(function);
		}
		var reached = new HashSet<FuncDefine>(pending);
		for (int i = 0; i < pending.Count; ++i)
		{
			if (pending[i].defaultInits == null) continue;
			foreach (var init in pending[i].defaultInits!)
			{
				if (init.isInjectedInit) init.isInjectedInitUsed = true;
				if (reached.Add(init)) pending.Add(init);
			}
		}
		foreach (var function in functionFlows.Keys)
		{
			if (function.isInjectedInitUsed && function.injectedInitError != null) throw function.injectedInitError;
		}

	}

	// A `memory` type has no storage before `me.base(size)`.
	private static void requireMemoryBase(TypeDefine owner, OwnershipState state, Token where)
	{
		if (setupDiscovery == null && owner.isMemory() && !state.isSetUp(initBasePart))
			throw new Compiler.Error($"`me.base(size)` must run before `me` is used; it obtains the storage: {where.toError()}");
	}

	private static void recordFieldSetup(Node lhs, OwnershipState state)
	{
		if (setupOwner() is not TypeDefine owner) return;
		if (nodeFieldOfMe(lhs) is VarDefine nodeField && isRequiredNodeField(nodeField))
		{
			state.setUp(nodeField);
			return;
		}
		if (lhs is not DotOperator dot || unwrapParentheses(dot.nodeA) is not Name { isMe: true }) return;
		if (usesInheritedField(dot, owner, state)) return;
		if (dot.nodeB is not Name { define: VarDefine field } || !isSetupField(field, owner)) return;
		requireMemoryBase(owner, state, dot.token);
		if (setupDiscovery != null) setupDiscovery.assigned.Add(field);
		state.setUp(field);
	}

	private static void recordInitCall(Call call, OwnershipState state)
	{
		if (setupOwner() is not TypeDefine owner || call.baseInitOwner == null) return;
		// An expression can be visited more than once on one path; the call itself marks that it was counted.
		if (state.mayBeSetUp(call)) return;
		state.setUp(call);
		if (setupDiscovery != null)
		{
			setupDiscovery.hasInitCall = true;
			state.setUp(initBasePart);
			return;
		}
		if (call.isDelegatingInit)
		{
			if (state.mayBeSetUp(initDelegated))
				throw new Compiler.Error($"`me(...)` may run twice: another `init` sets up everything, once: {call.openToken.toError()}" + Compiler.guide("construction"));
			if (state.mayBeSetUp(initBasePart))
				throw new Compiler.Error($"`me(...)` must come first: `me.base(...)` has already run, and the `init` it calls builds the base part too: {call.openToken.toError()}" + Compiler.guide("construction"));
			if (owner.definition is CodeScope { varDefines: not null } scope)
			{
				foreach (var field in scope.varDefines)
				{
					if (!isSetupField(field, owner)) continue;
					if (state.mayBeSetUp(field))
						throw new Compiler.Error($"`me(...)` must come first: `{field.nameToken.toText()}` is used before it, and the `init` it calls sets up every field: {call.openToken.toError()}" + Compiler.guide("construction"));
					state.setUp(field);
				}
			}
			state.setUp(initBasePart);
			state.setUp(initDelegated);
			return;
		}
		if (state.mayBeSetUp(initBasePart))
			throw new Compiler.Error($"`me.base(...)` may run twice; the base part is built once: {call.openToken.toError()}" + Compiler.guide("construction"));
		state.setUp(initBasePart);
	}

	// A field of a node that has no default, where the node declares no `init()` of its own: the node's defaults
	// leave it out, and the `init` of the host assigns it (`me.moon.mesh = MeshInstance3D(mesh)`).
	internal static bool isRequiredNodeField(VarDefine field)
	{
		if (field.ownDefine is not TypeDefine { nodeHost: not null } node || !isSetupField(field, node)) return false;
		if (field.getTypeDefine()?.nodeHost != null) return false;
		var written = InitDefault.findInit(node);
		if (written != null && !written.isInjectedInit) return false;
		return InitDefault.of(field, field.getTypeName(), out _) == InitDefaultKind.None;
	}

	// The fields of the nodes of `owner` that an `init` of it must assign, with the path each is written by.
	private static void requiredNodeFields(TypeDefine owner, string path, List<(VarDefine field, string path)> into, int depth)
	{
		if (depth > 16 || owner.definition is not CodeScope { varDefines: not null } scope) return;
		foreach (var field in scope.varDefines)
		{
			if (!isSetupField(field, owner)) continue;
			var name = path + "." + field.nameToken.toText();
			var type = field.getTypeDefine();
			if (type != null && type.nodeHost != null)
			{
				var written = InitDefault.findInit(type);
				if (written == null || written.isInjectedInit) requiredNodeFields(type, name, into, depth + 1);
			}
			else if (depth != 0 && isRequiredNodeField(field)) into.Add((field, name));
		}
	}

	// `me.moon.mesh`: the field of a node of the instance an `init` is building, or null.
	private static VarDefine? nodeFieldOfMe(Node node)
	{
		if (node is not DotOperator dot || dot.nodeB is not Name { define: VarDefine field }) return null;
		if (field.ownDefine is not TypeDefine { nodeHost: not null }) return null;
		Node root = dot.nodeA;
		while (unwrapParentheses(root) is DotOperator inner) root = inner.nodeA;
		if (unwrapParentheses(root) is not Name { isMe: true }) return null;
		return field;
	}

	// A node (`var me.body { ... }`) has no type to construct it with, so it is never assigned as a whole:
	// it gets its defaults before the first statement that uses a part of it.
	private static bool defaultNodeField(VarDefine field, DotOperator dot, OwnershipState state)
	{
		if (field.getTypeDefine()?.nodeHost == null || setupStatement == null) return false;
		var name = field.nameToken.toText();
		if (setupDiscovery != null)
		{
			if (setupDiscovery.firstUse == null)
			{
				setupDiscovery.firstUse = dot.token;
				setupDiscovery.firstUseWhere = $"before a part of `{name}` is used";
			}
			setupDiscovery.needed.Add(field);
			state.setUp(field);
			return true;
		}
		var kind = InitDefault.of(field, field.getTypeName(), out var defaultInit);
		if (kind == InitDefaultKind.None)
			throw new Compiler.Error($"The node `{name}` cannot get its defaults: {InitDefault.describeMissing(field, field.getTypeName())}: {dot.token.toError()}");
		if (defaultInit != null) markUsedInit(defaultInit, state);
		var setup = new InitSetup();
		setup.fields.Add(field);
		state.setUp(field);
		recordSetupBefore(setupStatement, setup);
		return true;
	}

	// A field read, or written in part, before it was assigned as a whole.
	private static void recordFieldRead(DotOperator dot, OwnershipState state)
	{
		if (setupOwner() is not TypeDefine owner || dot.token.isGenerated()) return;
		if (setupDiscovery == null && nodeFieldOfMe(dot) is VarDefine nodeField && isRequiredNodeField(nodeField) && !state.isSetUp(nodeField))
			throw new Compiler.Error($"`{nodeField.nameToken.toText()}` is used before it is assigned. It has no default, so assign it as a whole first; its parts can be changed after that: {dot.token.toError()}");
		if (unwrapParentheses(dot.nodeA) is not Name { isMe: true }) return;
		if (usesInheritedField(dot, owner, state)) return;
		if (dot.nodeB is not Name { define: VarDefine field } || !isSetupField(field, owner)) return;
		requireMemoryBase(owner, state, dot.token);
		if (state.isSetUp(field)) return;
		if (defaultNodeField(field, dot, state)) return;
		if (setupDiscovery == null)
		{
			var name = field.nameToken.toText();
			if (state.mayBeSetUp(field))
				throw new Compiler.Error($"`{name}` is assigned on some paths before it is used here but not on others: {dot.token.toError()}");

			throw new Compiler.Error($"`{name}` is used before it is assigned. Assign it as a whole first (`me.{name} = ...`); its parts can be changed after that: {dot.token.toError()}");
		}
		state.setUp(field);
	}

	// The fields and the base part that still need their default where `state` stands, in declaration order.
	// With `hoist`, only what its walk found to be needed inside the statement and not assigned there.
	private static InitSetup pendingSetup(TypeDefine owner, OwnershipState state, Token where, string point, SetupDiscovery? hoist = null)
	{
		var setup = new InitSetup();
		if (owner.definition is CodeScope { varDefines: not null } scope)
		{
			foreach (var field in scope.varDefines)
			{
				if (!isSetupField(field, owner) || state.isSetUp(field)) continue;
				if (hoist != null && (!hoist.needed.Contains(field) || hoist.assigned.Contains(field) || state.mayBeSetUp(field))) continue;
				var name = field.nameToken.toText();
				if (state.mayBeSetUp(field))
					throw new Compiler.Error($"`{name}` is assigned on some paths {point} but not on others; assign it on every path or on none: {where.toError()}");
				var kind = InitDefault.of(field, field.getTypeName(), out var defaultInit);
				if (kind == InitDefaultKind.None)
				{
					var reason = InitDefault.describeMissing(field, field.getTypeName());
					if (analyzedFunction!.isInjectedInit && owner.nodeHost != null)
					{
						// The defaults of a node leave out a field that has none: the `init` of the host assigns it.
						state.setUp(field);
						continue;
					}
					if (analyzedFunction!.isInjectedInit)
						throw new Compiler.Error($"`{owner.nameToken.toText()}` needs an `init` that assigns `{name}`: {reason}: {field.nameToken.toError()}");
					throw new Compiler.Error($"Assign `{name}` {point}: {reason}: {where.toError()}");
				}
				if (defaultInit != null) markUsedInit(defaultInit, state);
				if (kind == InitDefaultKind.Unknown)
				{
					var function = analyzedFunction!;
					if (function.genericDefaults == null) function.genericDefaults = new List<VarDefine>();
					if (!function.genericDefaults.Contains(field)) function.genericDefaults.Add(field);
				}
				setup.fields.Add(field);
				state.setUp(field);
				// A default counts as assigned: a later failure drops it, and a later assignment replaces it.
				if (isOwningField(field) || isAspectField(field)) state.assignField(field);
			}
		}
		if (hoist != null && (!hoist.needsBase || hoist.hasInitCall || state.mayBeSetUp(initBasePart))) return setup;

		// What the nodes left for this `init` to assign.
		if (hoist == null && !(analyzedFunction!.isInjectedInit && owner.nodeHost != null) && !state.isSetUp(initDelegated))
		{
			var required = new List<(VarDefine field, string path)>();
			requiredNodeFields(owner, owner.nodeHost != null ? "it" : "me", required, 0);
			foreach (var entry in required)
			{
				if (Lowering.initReports(analyzedFunction!))
					throw new Compiler.Error($"An `init` that can fail cannot build `{entry.path}` yet: `{entry.field.getTypeName()!.token.toText()}` has no `init()`, so the node cannot be given back half-built. Give the type an `init()`, or the node an `init()` of its own: {where.toError()}" + Compiler.guide("init"));
				if (state.isSetUp(entry.field)) continue;
				var reason = InitDefault.describeMissing(entry.field, entry.field.getTypeName());
				throw new Compiler.Error($"Assign `{entry.path}` {point}: {reason}: {where.toError()}");
			}
		}

		setup.basePart = pendingBase(owner, state, where, point);
		return setup;
	}

	// True when the base part is still to be built where `state` stands, by the base type's `init()`.
	private static bool pendingBase(TypeDefine owner, OwnershipState state, Token where, string point)
	{
		if (!needsBaseCall(owner, out var baseDefault) || state.isSetUp(initBasePart)) return false;
		if (state.mayBeSetUp(initBasePart))
			throw new Compiler.Error($"`me.base(...)` runs on some paths {point} but not on others: {where.toError()}" + Compiler.guide("construction"));
		if (baseDefault == null)
		{
			if (owner.isMemory()) throw new Compiler.Error($"Call `me.base(size)` {point}; it obtains the storage: {where.toError()}");
			throw new Compiler.Error($"Call `me.base(...)` {point}: the base type `{owner.getBaseDefine()!.nameToken.toText()}` has no `init()`: {where.toError()}" + Compiler.guide("construction"));
		}
		markUsedInit(baseDefault, state);
		state.setUp(initBasePart);
		if (fallibleInitMe != null) state.assignField(fallibleInitMe);
		return true;
	}

	// A field the base type declares is part of the base part: that is built before the field is read or written.
	private static bool usesInheritedField(DotOperator dot, TypeDefine owner, OwnershipState state)
	{
		if (dot.nodeB is not Name { define: VarDefine field } || field.meToken == null || field.isDef()) return false;
		if (field.ownDefine is not TypeDefine fieldOwner || fieldOwner == owner || owner.getBaseDepth(fieldOwner) <= 0) return false;
		if (InitDefault.isHeaderType(fieldOwner) || dot.token.isGenerated() || state.isSetUp(initBasePart)) return true;
		if (setupDiscovery != null)
		{
			if (setupDiscovery.firstUse == null) setupDiscovery.firstUse = dot.token;
			setupDiscovery.needsBase = true;
			state.setUp(initBasePart);
			return true;
		}
		if (setupStatement == null) return true;
		var setup = new InitSetup();
		setup.basePart = pendingBase(owner, state, dot.token, $"before `{field.nameToken.toText()}`, a field of the base type, is used");
		recordSetupBefore(setupStatement, setup);
		return true;
	}

	// `me` used as a whole: a function called on it, or `me` passed or stored. It must be complete, so the defaults are written first.
	private static void recordWholeUse(Name me, OwnershipState state)
	{
		recordWholeUse(me.token, state, "before `me` is used here");
	}

	// An `all` loop in an entity `init` can reach the entity being built, which is in its storage already.
	private static void recordAllLoop(AllAction loop, OwnershipState state)
	{
		if (setupOwner() is not TypeDefine owner || !owner.isEntity() || !loop.mayVisit(owner)) return;
		recordWholeUse(loop.keyToken, state, "before this `all` loop, which visits the entity being built");
	}

	private static void recordWholeUse(Token token, OwnershipState state, string where)
	{
		if (setupOwner() is not TypeDefine owner || setupStatement == null) return;
		if (setupDiscovery != null)
		{
			if (setupDiscovery.firstUse == null)
			{
				setupDiscovery.firstUse = token;
				setupDiscovery.firstUseWhere = where;
			}
			if (owner.definition is CodeScope { varDefines: not null } scope)
			{
				foreach (var field in scope.varDefines)
				{
					if (!isSetupField(field, owner) || state.isSetUp(field)) continue;
					setupDiscovery.needed.Add(field);
					state.setUp(field);
				}
			}
			if (needsBaseCall(owner, out _) && !state.isSetUp(initBasePart))
			{
				setupDiscovery.needsBase = true;
				state.setUp(initBasePart);
			}
			return;
		}
		recordSetupBefore(setupStatement, pendingSetup(owner, state, token, where));
	}

	private static void recordSetupBefore(Node statement, InitSetup setup)
	{
		if (setup.fields.Count == 0 && !setup.basePart) return;
		var function = analyzedFunction!;
		if (function.initSetupBefore == null) function.initSetupBefore = new Dictionary<Node, InitSetup>();
		if (function.initSetupBefore.TryGetValue(statement, out var earlier))
		{
			// A second use in one statement, on another path through it.
			foreach (var field in setup.fields)
				if (!earlier.fields.Contains(field)) earlier.fields.Add(field);
			earlier.basePart |= setup.basePart;
			return;
		}
		function.initSetupBefore.Add(statement, setup);
	}

	// See `SetupDiscovery`. `nodes[index]` is a statement of the `init` body that holds other statements.
	private static void hoistSetup(TypeDefine owner, CodeScope scope, Node[] nodes, int index, OwnershipState state, ExitFrame frame)
	{
		var end = index + 1;
		if (nodes[index] is IfAction)
		{
			while (end < nodes.Length && nodes[end] is ElseAction) ++end;
		}
		var statement = new Node[end - index];
		System.Array.Copy(nodes, index, statement, 0, statement.Length);

		var discovery = new SetupDiscovery();
		setupDiscovery = discovery;
		try
		{
			analyzeStatements(scope, statement, new OwnershipState(state), null, frame);
		}
		finally
		{
			setupDiscovery = null;
			setupStatement = nodes[index];
		}
		if (discovery.firstUse == null) return;
		recordSetupBefore(nodes[index], pendingSetup(owner, state, discovery.firstUse.Value, discovery.firstUseWhere, discovery));
	}

	private static void checkInitExit(OwnershipState state, ReturnAction? exit)
	{
		if (setupOwner() is not TypeDefine owner || setupDiscovery != null) return;
		var where = exit == null || exit.keyToken.isGenerated() ? analyzedFunction!.keyToken : exit.keyToken;
		if (analyzedFunction!.isInjectedInit)
		{
			// A type nothing constructs this way may have fields without a default; the error waits for a use.
			analyzedFunction.injectedInitError = null;
			try
			{
				exit!.initSetup = pendingSetup(owner, state, owner.nameToken, "in an `init`");
			}
			catch (Compiler.Error error)
			{
				exit!.initSetup = null;
				analyzedFunction.injectedInitError = error;
			}
			return;
		}
		var setup = pendingSetup(owner, state, where, "before this `init` ends");
		if (exit != null) exit.initSetup = setup;
		else if (setup.fields.Count != 0 || setup.basePart)
			throw new Compiler.Error($"Internal: an `init` body has no final exit to write defaults at: {where.toError()}" + Compiler.guide("init"));
	}

	private static bool tracksBlank(VarDefine local)
	{
		if (local.hasAttribute<UnsafeAttribute>() || !local.isLocal() || local.isCompilerGenerated || local.isIteratorBinding ||
			local.isFaultBinding || local.meToken != null || local.assignment != null || local.isRef() || local.nameToken.isGenerated())
			return false;
		var typeName = local.getTypeName();
		if (typeName == null || typeName.hasPointerMarks() || local.flexibleArrayToken != null) return false;
		var type = local.getTypeDefine();
		type = type?.getTypeDefine() ?? type;
		if (type == null || type is GenericDefine || type.hasAttribute<CAttribute>() || type.isNumeric) return false;
		if (type.keyToken.kind is not (Token.Kind.StructKeyword or Token.Kind.UnionKeyword or Token.Kind.TupleKeyword)) return false;
		// A type without fields has nothing to read.
		for (var current = type; current != null; current = current.getBaseDefine())
		{
			if (current.definition is not CodeScope scope || scope.varDefines == null) continue;
			foreach (var field in scope.varDefines)
			{
				if (field.isMember()) return true;
			}
		}
		return false;
	}

	// The local that `node` names, or names a part of.
	private static VarDefine? rootLocal(Node? node)
	{
		while (node != null)
		{
			node = unwrapParentheses(node);
			if (node is DotOperator dot) node = dot.nodeA;
			else if (node is Bracket bracket and not Call) node = bracket.node;
			else break;
		}
		return node is Name name and not TypeName ? name.define as VarDefine : null;
	}

	// A blank local that a call is lent may be filled by it: as a `ref` or pointer argument, or as the receiver of
	// a function that gives nothing back.
	private static void fillLent(Call call, OwnershipState state)
	{
		var callee = call.funcDefine;
		if (call.arguments != null)
		{
			for (var i = 0; i < call.arguments.Length; ++i)
			{
				var lent = rootLocal(call.arguments[i]);
				if (lent == null || !state.isBlank(lent)) continue;
				var byValue = false;
				if (callee?.parameters != null && i < callee.parameters.Length && callee.parameters[i] is not VarArgsParamDefine)
				{
					var parameter = callee.parameters[i];
					var type = parameter.getTypeName();
					byValue = type != null && !type.hasPointerMarks() && (type.isConst() || !parameter.isIndirectRef(type));
				}
				if (!byValue) state.fill(lent);
			}
		}
		if (call.node is DotOperator receiver && rootLocal(receiver.nodeA) is VarDefine target && state.isBlank(target) &&
			(callee == null || callee.returnDefine?.getTypeName() == null || callee.isIndexSetter()))
			state.fill(target);
	}

	private static bool tracksAssignment(VarDefine local)
	{
		if (local.hasAttribute<UnsafeAttribute>() ||
			!local.isLocal() ||
			local.isCompilerGenerated ||
			local.isIteratorBinding ||
			local.isFaultBinding ||
			local.meToken != null ||
			local.assignment != null)
			return false;

		// Inline aggregates can be initialized member by member, unless the type is built by an `init`.
		var type = local.getTypeDefine();
		type = type?.getTypeDefine() ?? type;
		return
			local.getTypeName()?.hasPointerMarks() == true ||
			(type != null && isBuiltByInit(type)) ||
			type?.isNumeric == true ||
			type?.keyToken.kind is not (
				Token.Kind.StructKeyword or
				Token.Kind.UnionKeyword or
				Token.Kind.PieceKeyword or
				Token.Kind.TupleKeyword
			);
	}

	// A `piece` owns what it holds, so it is a value only after an `init` ran: a function called on one that was
	// never built works on whatever the stack held. A `struct`, `union` or `tuple` is plain data and may still be
	// filled field by field, and an external type is filled by C.
	private static bool isBuiltByInit(TypeDefine type)
	{
		if (type is GenericDefine || type.hasAttribute<CAttribute>()) return false;
		return type.keyToken.kind == Token.Kind.PieceKeyword;
	}

	private static TypeDefine? tupleType(DataDefine binding)
	{
		var type = binding.getTypeDefine();
		type = type?.getTypeDefine() ?? type;
		return (type?.keyToken.kind == Token.Kind.TupleKeyword) ? type : null;
	}

	private static IEnumerable<VarDefine> tupleOutFields(DataDefine binding)
	{
		for (var type = tupleType(binding); type != null; type = type.getBaseDefine())
		{
			if (type.definition is CodeScope scope)
			{
				foreach (var field in scope.varDefines ?? [])
				{
					if (field.isMember() && field.isOut() && !field.hasAttribute<UnsafeAttribute>()) yield return field;
				}
			}
		}
	}

	private static void checkTupleFields(DataDefine binding, OwnershipState state)
	{
		if (binding is VarDefine { isCompilerGenerated: true }) return;

		foreach (var field in tupleOutFields(binding))
		{
			if (!state.isHandled((binding, field)))
			{
				throw new Compiler.Error($"Unhandled `out` field `{binding.nameToken.toText()}.{field.nameToken.toText()}`; use `take` or `free` before the tuple's lifetime ends: {binding.nameToken.toError()}");
			}
		}
	}

	private static bool tryTupleField(Node node, out (DataDefine binding, VarDefine field) key)
	{
		if (node is DotOperator dot &&
			unwrapParentheses(dot.nodeA) is Name { isMe: false, define: DataDefine binding } &&
			dot.nodeB is Name { define: VarDefine field } &&
			!binding.hasAttribute<UnsafeAttribute>() && !field.hasAttribute<UnsafeAttribute>() &&
			field.isOut() &&
			tupleType(binding) != null &&
			binding is not VarDefine { isCompilerGenerated: true } && (
				binding is VarDefine { isCompilerGenerated: false } &&
				binding.isLocal() &&
				binding.isVar() ||
				isTakeTrackedBinding(binding, out _)
			))
		{
			key = (binding, field);
			return true;
		}

		key = default;
		return false;
	}

	private sealed class ExitFrame(ExitFrame? outerFrame, bool isLoop, FreeScope? freeScope = null, ForAction? iterator = null)
	{
		private readonly ExitFrame? parent = outerFrame;
		private readonly FreeScope? freeScopeNode = freeScope;
		public readonly List<DataDefine> bindings = new();
		private readonly bool loop = isLoop;

		public ForAction? breakTarget() =>
			loop ? iterator : parent?.breakTarget();

		public bool inLoop()
		{
			for (ExitFrame? frame = this; frame != null; frame = frame.parent)
			{
				if (frame.loop) return true;
			}
			return false;
		}

		public void leaveLoopBindings(OwnershipState state)
		{
			for (ExitFrame? frame = this; frame != null; frame = frame.parent)
			{
				foreach (var binding in frame.bindings)
				{
					if (binding is VarDefine local) state.leave(local);
				}

				if (frame.loop) break;
			}
		}

		public VarDefine[] collect(OwnershipState state, bool unwind, bool stopAtLoop, List<(int, FreeScope)>? freeExits = null)
		{
			var frees = new List<VarDefine>();
			for (ExitFrame? frame = this; frame != null; frame = frame.parent)
			{
				for (var i = frame.bindings.Count - 1; i >= 0; --i)
				{
					var binding = frame.bindings[i];
					if (binding.hasAttribute<UnsafeAttribute>()) continue;
					if (binding is VarDefine variable && state.mayBeUnset(variable))
					{
						if (state.mayBeAssigned(variable))
							throw new Compiler.Error($"Local `{variable.nameToken.toText()}` must be assigned on all paths to this scope exit: {variable.nameToken.toError()}");
						
						if (!collectingFlow && !variable.reportedUnset)
						{
							System.Console.WriteLine($"WARNING: Unset variable `{variable.nameToken.toText()}`: {variable.nameToken.toError()}");
							variable.reportedUnset = true;
						}

						continue;
					}

					if (binding is VarDefine { isCompilerGenerated: false } && binding.isVar())
					{
						checkTupleFields(binding, state);
					}

					if (isTakeTrackedBinding(binding, out _) && !state.isHandled(binding) &&
						(binding is not VarDefine unsetLocal || state.mayBeAssigned(unsetLocal)))
						throw new Compiler.Error($"Unhandled `{binding.keyToken.toText()}` binding `{binding.nameToken.toText()}` at scope exit; use `take` or `free`: {binding.nameToken.toError()}");
					
					if (binding is VarDefine local &&
						local.isVar() && state.mayBeAssigned(local) &&
						local.getTypeName() is TypeName type &&
						!type.isWeak() &&
						!type.hasPointerMarks() &&
						type.getTypeDefine() is TypeDefine typeDef)
					{
						var actualType = typeDef.getTypeDefine() ?? typeDef;
						if (!local.isCompilerGenerated && (actualType is GenericDefine || (actualType.isOwningModifierAllowed() && !actualType.hasAttribute<CAttribute>())))
						{
							frees.Add(local);
							// Inline storage cannot itself be a weak target. Its destructor's
							// effects still account for any owned members it destroys.
							if (currentFlow != null &&
								!actualType.isOwningInlineType() && (
									actualType is not GenericDefine parameter ||
									parameter.mayDropSpecializedOwner()
								))
								addDestroyed(currentFlow, type);
							
							if (actualType.freeFuncDefine is FuncDefine destructor)
							{
								if (collectingFlow) analyzeCallEffect(destructor, new OwnershipState(state), null, type);
								local.ownModule?.addUsedFuncDefine(destructor);

								if (destructor.ownModule != local.ownModule)
									destructor.isUsedByOtherModules = true;
							}
						}
					}
				}

				if (frame.freeScopeNode is { } exit)
				{
					freeExits?.Add((frees.Count, exit));
				}

				if (!unwind || (stopAtLoop && frame.loop)) break;
			}
			return frees.ToArray();
		}
	}

	// The frame and loop an expression is analyzed under, for a `!?` handler that leaves the scope.
	private static ExitFrame? activeFrame;
	private static List<OwnershipState>? activeBreakStates;
	// The states at the `continue` statements of the innermost loop being analyzed.
	private static List<OwnershipState>? activeContinueStates;

	private static bool analyzeScope(CodeScope scope, OwnershipState invalidated, List<OwnershipState>? loopBreakStates, ExitFrame frame)
	{
		var outerFrame = activeFrame;
		var outerBreakStates = activeBreakStates;
		activeFrame = frame;
		activeBreakStates = loopBreakStates;
		try
		{
			return analyzeScopeNodes(scope, invalidated, loopBreakStates, frame);
		}
		finally
		{
			activeFrame = outerFrame;
			activeBreakStates = outerBreakStates;
		}
	}

	// Analyzes a statement that ends the path. Returns false when `node` is not one.
	private static bool analyzeExit(Node node, OwnershipState invalidated, List<OwnershipState>? loopBreakStates, ExitFrame frame)
	{
		if (node is ReturnAction { isYield: false } returnAction)
		{
			if (returnAction.result != null)
			{
				var returnDefine = (returnAction.ownDefine as FuncDefine)?.returnDefine;
				// A `return` of a local is the end of it, so it is no implied `take` for `Strict = Move`.
				analyzeOwningValue(returnAction.result, returnDefine, invalidated, null);
				rejectSharedOwner(returnAction.result, returnDefine, returnDefine?.getTypeName(), returnAction.keyToken);
				rejectOwningUpcast(returnAction.result, returnDefine, returnDefine?.getTypeName(), returnAction.keyToken);
				BaseFreeAnalysis.recordConversion(analyzedFunction, returnAction.result, returnDefine?.getTypeName(), returnAction.keyToken);
			}

			returnAction.freeScopeExits.Clear();
			returnAction.scopeExitFrees = frame.collect(invalidated, true, false, returnAction.freeScopeExits);
			checkInitExit(invalidated, returnAction);

			if (currentFlow != null && returnAction.result is Node result &&
				result.getTypeDefine()?.getTypeDefine() is TypeDefine resultType &&
				resultType == Compiler.ezType_Bool?.getTypeDefine())
			{
				bool hasCleanup = returnAction.scopeExitFrees.Length != 0 || returnAction.freeScopeExits.Count != 0;
				recordReturnFacts(result, invalidated, hasCleanup, true, ref currentFlow.trueReturns);
				recordReturnFacts(result, invalidated, hasCleanup, false, ref currentFlow.falseReturns);
			}

			return true;
		}

		// `fatal` ends the path without cleanup.
		if (node is FatalAction) return true;

		if (node is FailAction failAction)
		{
			failAction.freeScopeExits.Clear();
			failAction.scopeExitFrees = withFieldFrees(frame.collect(invalidated, true, false, failAction.freeScopeExits), invalidated, failAction.keyToken);
			return true;
		}

		if (node is FaultAction faultAction)
		{
			// The pending list takes the error, so a named source must be able to give it up.
			analyzeExpr(faultAction.value, invalidated);
			if (unwrapParentheses(faultAction.value) is Name source && source is not TypeName)
			{
				if (!isTakeTrackedBinding(source.define, out var raised))
					throw new Compiler.Error($"`fault` takes ownership of the error; `{source.token.toText()}` cannot give it up: {faultAction.keyToken.toError()}" + Compiler.guide("fault"));
				invalidated.Add(raised);
			}

			faultAction.freeScopeExits.Clear();
			faultAction.scopeExitFrees = withFieldFrees(frame.collect(invalidated, true, false, faultAction.freeScopeExits), invalidated, faultAction.keyToken);
			return true;
		}

		if (node is BreakAction breakAction)
		{
			if (!frame.inLoop())
			{
				var word = breakAction.isContinue ? "continue" : "break";
				throw new Compiler.Error($"`{word}` is written outside a loop: {breakAction.keyToken.toError()}");
			}
			breakAction.iteratorTarget = frame.breakTarget();
			breakAction.freeScopeExits.Clear();
			breakAction.scopeExitFrees = frame.collect(invalidated, true, true, breakAction.freeScopeExits);

			if (breakAction.isContinue)
			{
				// The next pass starts with what this one has done so far.
				if (activeContinueStates != null)
				{
					var continueState = new OwnershipState(invalidated);
					frame.leaveLoopBindings(continueState);
					activeContinueStates.Add(continueState);
				}
				return true;
			}

			if (loopBreakStates != null)
			{
				var breakState = new OwnershipState(invalidated);
				frame.leaveLoopBindings(breakState);
				loopBreakStates.Add(breakState);
			}

			return true;
		}

		return false;
	}

	private static bool analyzeScopeNodes(CodeScope scope, OwnershipState invalidated, List<OwnershipState>? loopBreakStates, ExitFrame frame)
	{
		scope.scopeExitFrees = null;

		var nodes = scope.nodes;
		var outerStatement = setupStatement;
		try
		{
			if (!analyzeStatements(scope, nodes, invalidated, loopBreakStates, frame)) return false;
		}
		finally { setupStatement = outerStatement; }
		return finishScope(scope, invalidated, frame);
	}

	private static bool analyzeStatements(CodeScope scope, Node[] nodes, OwnershipState invalidated, List<OwnershipState>? loopBreakStates, ExitFrame frame)
	{
		for (int i = 0; i < nodes.Length; ++i)
		{
			var node = nodes[i];
			setupStatement = node;
			if (setupDiscovery == null && scope == analyzedFunction?.definition && setupOwner() is TypeDefine hoistOwner &&
				node is IfAction or MatchAction or ForAction or AllAction or FreeScope)
			{
				hoistSetup(hoistOwner, scope, nodes, i, invalidated, frame);
			}

			if (node is ReturnAction { isYield: true } yieldAction)
			{
				if (yieldAction.result != null) analyzeExpr(yieldAction.result, invalidated);
				yieldAction.freeScopeExits.Clear();
				yieldAction.scopeExitFrees = frame.collect(invalidated, true, false, yieldAction.freeScopeExits);
				continue;
			}

			if (analyzeExit(node, invalidated, loopBreakStates, frame)) return false;

			if (node is FreeScope freeScope)
			{
				if (!analyzeScope(freeScope.definition, invalidated, loopBreakStates, new ExitFrame(frame, false, freeScope))) return false;
				invalidated.valid.Clear();
				continue;
			}

			if (node is IfAction ifAction)
			{
				var condState = new OwnershipState(invalidated);
				if (ifAction.condition != null)
				{
					analyzeExpr(ifAction.condition, condState);
				}

				OwnershipState? mergedFallthrough = null;
				void mergeFallthrough(OwnershipState state)
				{
					if (mergedFallthrough == null) mergedFallthrough = state;
					else mergedFallthrough.merge(state);
				}

				var ifBranchState = new OwnershipState(condState);
				refineNilCondition(ifAction.condition, ifBranchState, true);
				refineNilCondition(ifAction.condition, condState, false);
				if (analyzeScope(ifAction.definition, ifBranchState, loopBreakStates, new ExitFrame(frame, false)))
				{
					mergeFallthrough(ifBranchState);
				}

				var hasUnconditionalElse = false;
				while ((i + 1) < nodes.Length && nodes[i + 1] is ElseAction elseAction)
				{
					++i;
					if (elseAction.condition != null)
					{
						analyzeExpr(elseAction.condition, condState);
					}
					else
					{
						hasUnconditionalElse = true;
					}

					var elseBranchState = new OwnershipState(condState);
					refineNilCondition(elseAction.condition, elseBranchState, true);
					refineNilCondition(elseAction.condition, condState, false);
					if (analyzeScope(elseAction.definition, elseBranchState, loopBreakStates, new ExitFrame(frame, false)))
					{
						mergeFallthrough(elseBranchState);
					}
				}

				if (!hasUnconditionalElse)
				{
					mergeFallthrough(condState);
				}

				if (mergedFallthrough == null)
				{
					return false;
				}

				invalidated.replace(mergedFallthrough);
				continue;
			}

			if (node is MatchAction matchAction)
			{
				analyzeExpr(matchAction.value, invalidated);

				// No case may match, so the entry state reaches the end, unless an `else` takes every other value.
				var entryState = new OwnershipState(invalidated);
				OwnershipState? mergedState = matchAction.elseCase() == null ? new OwnershipState(entryState) : null;
				foreach (var matchCase in matchAction.cases)
				{
					var caseState = new OwnershipState(entryState);
					if (analyzeScope(matchCase.definition, caseState, loopBreakStates, new ExitFrame(frame, false)))
					{
						if (mergedState == null) mergedState = caseState;
						else mergedState.merge(caseState);
					}
				}

				// Every branch left: nothing after the `match` runs.
				if (mergedState == null) return false;
				invalidated.replace(mergedState);
				continue;
			}

			if (node is ForAction forAction)
			{
				if (forAction.iteratorCall != null && forAction.condition != null)
					analyzeExpr(forAction.condition, invalidated);
				
				if (!analyzeLoop(forAction.iteratorCall == null ? forAction.condition : null, forAction.definition, invalidated, frame, forAction.condition != null, forAction.iteratorCall == null ? null : forAction))
				{
					return false;
				}

				continue;
			}

			if (node is AllAction allAction)
			{
				recordAllLoop(allAction, invalidated);
				analyzeLoop(null, allAction.definition, invalidated, frame, true);
				continue;
			}

			if (node is VarDefine varDefine)
			{
				// A `ref` or a pointer to a blank local may fill it.
				if (varDefine.assignment != null && (varDefine.isRef() || varDefine.getTypeName()?.hasPointerMarks() == true) &&
					rootLocal(varDefine.assignment.node) is VarDefine borrowedBlank)
					invalidated.fill(borrowedBlank);
				if (varDefine.assignment != null)
				{
					analyzeOwningValue(varDefine.assignment.node, varDefine.isLocal() ? varDefine : null, invalidated, varDefine.nameToken);
					// A local set from a reference that was just checked is as valid as that reference.
					if (varDefine.isLocal() && validityKey(varDefine.assignment.node) is { } sourceKey && invalidated.valid.Contains(sourceKey))
					{
						invalidated.valid.Add(new ValidityPath(null, varDefine));
					}
					rejectSharedOwner(varDefine.assignment.node, varDefine, varDefine.getTypeName(), varDefine.nameToken);
					rejectOwningUpcast(varDefine.assignment.node, varDefine, varDefine.getTypeName(), varDefine.nameToken);
					BaseFreeAnalysis.recordConversion(analyzedFunction, varDefine.assignment.node, varDefine.getTypeName(), varDefine.nameToken);
				}
				
				invalidated.Remove(varDefine);
				invalidated.declare(varDefine);
				if (varDefine.assignment != null && isNilLiteral(varDefine.assignment.node) && isTakeTrackedBinding(varDefine, out var nilDeclared))
				{
					invalidated.markNil(nilDeclared);
				}
				foreach (var field in tupleOutFields(varDefine))
				{
					invalidated.Remove(((DataDefine)varDefine, field));
				}
				
				if (varDefine.isLocal() && varDefine.meToken == null && varDefine.nameToken.kind != Token.Kind.MeKeyword)
				{
					frame.bindings.Add(varDefine);
				}

				continue;
			}

			if (node is FuncDefine || node is TypeDefine)
			{
				continue;
			}

			analyzeExpr(node, invalidated);
		}
		return true;
	}

	private static bool finishScope(CodeScope scope, OwnershipState invalidated, ExitFrame frame)
	{
		scope.scopeExitFrees = frame.collect(invalidated, false, false);
		if (scope.scopeExitFrees.Length != 0) invalidated.valid.Clear();
		
		foreach (var binding in frame.bindings)
		{
			invalidated.Remove(binding);
			if (binding is VarDefine local) invalidated.leave(local);
			foreach (var field in tupleOutFields(binding)) invalidated.Remove((binding, field));
		}

		return true;
	}

	private static bool isReadOnlyCondition(Node expression)
	{
		switch (unwrapParentheses(expression))
		{
			case Name:
			case Literal:
				return true;
			
			case DotOperator { implicitInitializer: null, nodeB: Name { define: VarDefine } } field:
				return isReadOnlyCondition(field.nodeA);
			
			case UnaryOperator { funcDefine: null, token.kind: Token.Kind.ExclamationMark } negation:
				return isReadOnlyCondition(negation.node);
			
			case BinaryOperator { funcDefine: null } comparison when comparison.token.kind is
				Token.Kind.IsEqualOperator or Token.Kind.NotEqualOperator or Token.Kind.AndKeyword or Token.Kind.OrKeyword:
				return isReadOnlyCondition(comparison.nodeA) && isReadOnlyCondition(comparison.nodeB);
			
			default:
				return false;
		}
	}

	private static void refineCallCondition(Node condition, OwnershipState state, bool outcome)
	{
		if (unwrapParentheses(condition) is Call { funcDefine: FuncDefine callee } &&
			callee.ownDefine is not TypeDefine && !callee.hasAttribute<CAttribute>() &&
			functionFlows.TryGetValue(callee, out var flow))
			state.valid.UnionWith(outcome ? flow.whenTrue : flow.whenFalse);
	}

	private static void refineNilCondition(Node? condition, OwnershipState state, bool conditionIsTrue)
	{
		if (condition == null) return;
		condition = unwrapBooleanCondition(condition, ref conditionIsTrue);
		refineCallCondition(condition, state, conditionIsTrue);
		if (unwrapParentheses(condition) is not BinaryOperator comparison)
		{
			// A bare optional or weak value is the same test as `x != nil`.
			var bare = unwrapParentheses(condition);
			var bareType = bare.getTypeName();
			if (bareType != null && (bareType.hasQuestionMark() || bareType.isWeak())) refineValidity(bare, state, conditionIsTrue);
			return;
		}
		
		var kind = comparison.token.kind;
		if ((kind == Token.Kind.AndKeyword && conditionIsTrue) || (kind == Token.Kind.OrKeyword && !conditionIsTrue))
		{
			// The right operand may have invalidated facts established by the left.
			if (isReadOnlyCondition(comparison.nodeB)) refineNilCondition(comparison.nodeA, state, conditionIsTrue);
			refineNilCondition(comparison.nodeB, state, conditionIsTrue);
			return;
		}
		
		if (kind != Token.Kind.IsEqualOperator && kind != Token.Kind.NotEqualOperator) return;
		
		var left = unwrapParentheses(comparison.nodeA);
		var right = unwrapParentheses(comparison.nodeB);
		if (left is Literal { token.kind: Token.Kind.NoneLiteral }) (left, right) = (right, left);
		if (right is not Literal { token.kind: Token.Kind.NoneLiteral }) return;
		
		refineValidity(left, state, conditionIsTrue == (kind == Token.Kind.NotEqualOperator));
	}

	private static void refineValidity(Node left, OwnershipState state, bool isValid)
	{
		if (validityKey(left) is { } key)
		{
			if (isValid) state.valid.Add(key);
			else state.valid.Remove(key);
		}
		
		if (tryTupleField(left, out var field))
		{
			if (!isValid) state.markNil(field);
			return;
		}

		if (left is not Name name || !isTakeTrackedBinding(name.define, out var binding) || binding.getTypeName()?.hasQuestionMark() != true)
		{
			return;
		}

		if (!isValid)
		{
			state.markNil(binding);
		}
	}

	private sealed record ValidityPath(ValidityPath? parent, DataDefine? binding)
	{
		public bool includes(ValidityPath path) => this == path || parent?.includes(path) == true;
		public bool hasField(DataDefine? field) => (parent != null && binding == field) || parent?.hasField(field) == true;
	}

	private static ValidityPath? validityKey(Node node) => unwrapParentheses(node) switch
	{
		Name { isMe: true } => new(null, null),
		Name { define: DataDefine binding } => new(null, binding),
		DotOperator { nodeB: Name { define: VarDefine global } } when global.isGlobal() => new(null, global),
		DotOperator { nodeB: Name { define: DataDefine field } } dot when validityKey(dot.nodeA) is { } root =>
			new(root, field),
			_ => null
	};

	private static void requireValid(Node node, OwnershipState state, Token token)
	{
		if (token.isGenerated()) return;
		
		for (var path = validityKey(node); path != null; path = path.parent)
			if (path.binding?.hasAttribute<UnsafeAttribute>() == true) return;
		
		var type = node.getTypeName();
		if (type == null || (!type.hasQuestionMark() && !type.isWeak())) return;
		if (validityKey(node) is { } key && (state.valid.Contains(key) || (collectingFlow && isGlobalFact(key)))) return;
		
		throw new Compiler.Error($"Check this `{(type.isWeak() ? "weak" : "optional")}` reference against `nil` before dereferencing it: {token.toError()}" + Compiler.guide(type.isWeak() ? "weak" : "optional"));
	}

	private static bool analyzeLoop(
		Node? condition,
		CodeScope bodyScope,
		OwnershipState invalidated,
		ExitFrame parent,
		bool canSkipBody, ForAction? iterator = null)
	{
		var entryState = new OwnershipState(invalidated);
		var header = new OwnershipState(entryState);
		var breakStates = new List<OwnershipState>();
		var continueStates = new List<OwnershipState>();
		while (true)
		{
			breakStates.Clear();
			continueStates.Clear();
			invalidated.replace(header);
			if (condition != null) analyzeExpr(condition, invalidated);

			var bodyState = new OwnershipState(invalidated);
			refineNilCondition(condition, bodyState, true);
			var outerContinueStates = activeContinueStates;
			activeContinueStates = continueStates;
			bool reachesEnd;
			try { reachesEnd = analyzeScope(bodyScope, bodyState, breakStates, new ExitFrame(parent, true, iterator: iterator)); }
			finally { activeContinueStates = outerContinueStates; }
			if (!reachesEnd && continueStates.Count == 0) break;

			// The next pass starts from the end of the body and from each `continue`.
			var nextHeader = new OwnershipState(entryState);
			if (reachesEnd) nextHeader.merge(bodyState);
			foreach (var continueState in continueStates) nextHeader.merge(continueState);
			if (nextHeader.IsSubsetOf(header)) break;
			header.merge(nextHeader);
		}
		
		refineNilCondition(condition, invalidated, false);

		if (!canSkipBody)
		{
			if (breakStates.Count == 0) return false;
			invalidated.replace(breakStates[0]);
		}

		foreach (var breakState in breakStates)
		{
			invalidated.merge(breakState);
		}
		return true;
	}

	// An owning destination consumes the current value. The same flow checks as
	// explicit take reject subsequent reads until the binding is assigned again.
	// `moveToken`: where the statement is, when a plain name moved by it is an implied `take`.
	private static void analyzeOwningValue(Node value, DataDefine? destination, OwnershipState state, Token? moveToken)
	{
		analyzeExpr(value, state);
		
		if (destination == null || destination.hasAttribute<UnsafeAttribute>()) return;
		
		var type = destination.getTypeName();
		if (type == null || type.isWeak() || type.hasPointerMarks()) return;
		
		var typeDefine = type.getTypeDefine();
		if ((typeDefine?.getTypeDefine() ?? typeDefine)?.isOwningModifierAllowed() != true) return;
		
		var kind = destination.getEffectiveKeyKind();
		if (kind is not (Token.Kind.VarKeyword or Token.Kind.OutKeyword or Token.Kind.InKeyword)) return;
		
		if (unwrapParentheses(value) is not Name source || source is TypeName || !isTakeTrackedBinding(source.define, out var binding)) return;
		
		if (binding == destination) return;
		if (moveToken != null) Strict.checkMove(analyzedFunction?.ownModule, moveToken.Value);

		checkTupleFields(binding, state);
		
		state.Add(binding);
		state.valid.RemoveWhere(path => path.includes(new ValidityPath(null, binding)));
	}

	// A plain name assigned into an owning binding must give up its owner. An `out` local or `in` parameter
	// does so through the implied take; a `var` local or a borrowed parameter cannot, and would leave two owners.
	// `r[]` on a `ref` of an inline type: the storage of the owner that `r` refers to.
	private static bool isRefValue(Node lhs)
	{
		return lhs is Bracket { isValueOf: true } valueOf && valueOf.node.getTypeName()?.pointerTokens == null;
	}

	// An owner always ends in a drop, and a drop through a base type destroys the instance as that base type:
	// the derived `fini` does not run and the derived fields are not dropped. So an owner of a base type
	// cannot be given a derived instance. Borrowing through a base type is unaffected.
	private static void rejectOwningUpcast(Node value, Token.Kind destinationKind, TypeName? type, Token token)
	{
		if (token.isGenerated()) return;
		if (destinationKind is not (Token.Kind.VarKeyword or Token.Kind.OutKeyword or Token.Kind.InKeyword)) return;
		if (type == null || type.isWeak() || type.hasPointerMarks()) return;
		var typeDefine = type.getTypeDefine();
		var target = typeDefine?.getTypeDefine() ?? typeDefine;

		// An owner of a trait owns an `object`. No binding owns an entity.
		if (target != null && target.isTrait() && target.isOwningHeapType())
		{
			var given = unwrapParentheses(value).getTypeName();
			var givenDefine = given?.getTypeDefine();
			givenDefine = givenDefine?.getTypeDefine() ?? givenDefine;
			if (given != null && !given.hasPointerMarks() && givenDefine != null && givenDefine.isEntity())
				throw new Compiler.Error($"`{givenDefine.nameToken.toText()}` is an `entity`, which no binding owns, and this binding of the trait `{target.nameToken.toText()}` is an owner. Declare it with `ref`: {token.toError()}");
			return;
		}

		if (target == null || target is GenericDefine || (!target.isObject() && !target.isError()) || InitDefault.isHeaderType(target)) return;

		var valueType = unwrapParentheses(value).getTypeName();
		if (valueType == null || valueType.hasPointerMarks()) return;
		var valueDefine = valueType.getTypeDefine();
		var source = valueDefine?.getTypeDefine() ?? valueDefine;
		if (source == null || source == target || source is GenericDefine) return;

		var baseType = source.getBaseDefine();
		while (baseType != null && baseType != target) baseType = baseType.getBaseDefine();
		if (baseType == null) return;

		var derived = source.nameToken.toText();
		var name = target.nameToken.toText();
		throw new Compiler.Error($"`{derived}` cannot be given to an owner of its base type `{name}`: the instance would be destroyed as `{name}`, without the `fini` and the fields of `{derived}`. Own it as `{derived}`, and borrow it where `{name}` is expected: {token.toError()}");
	}

	private static void rejectOwningUpcast(Node value, DataDefine? destination, TypeName? type, Token token)
	{
		if (destination == null || destination.hasAttribute<UnsafeAttribute>()) return;
		rejectOwningUpcast(value, destination.getEffectiveKeyKind(), type, token);
	}

	// The arguments of a call that its `in` parameters take over.
	private static void rejectOwningUpcasts(Call call)
	{
		var parameters = call.funcDefine?.parameters;
		if (parameters == null || call.arguments == null) return;
		TypeName? receiverType = null;
		if (call.node is DotOperator dot) receiverType = dot.nodeA.getTypeName();
		else if (call.node is TypeName constructed) receiverType = constructed;
		for (var i = 0; i < parameters.Length && i < call.arguments.Length; ++i)
		{
			var parameter = parameters[i];
			if (!parameter.isIn()) continue;
			var parameterType = parameter.getTypeName();
			// `list.add(item)` on a `List<Base>`: the parameter has the type the receiver binds it to.
			if (parameterType != null && receiverType != null && call.funcDefine!.ownDefine != null)
				parameterType = parameterType.substituteGenerics(call.funcDefine.ownDefine, null, receiverType);
			rejectOwningUpcast(call.arguments[i], Token.Kind.InKeyword, parameterType, call.openToken);
		}
	}

	private static void rejectSharedOwner(Node value, DataDefine? destination, TypeName? type, Token token, bool storesThrough = false)
	{
		if (token.isGenerated() || destination == null || destination.hasAttribute<UnsafeAttribute>()) return;
		if (destination is VarDefine { isCompilerGenerated: true }) return;
		if (type == null || type.isWeak() || type.hasPointerMarks()) return;
		var kind = storesThrough ? Token.Kind.VarKeyword : destination.getEffectiveKeyKind();
		if (kind is not (Token.Kind.VarKeyword or Token.Kind.OutKeyword or Token.Kind.InKeyword)) return;

		var typeDefine = type.getTypeDefine();
		var actualType = typeDefine?.getTypeDefine() ?? typeDefine;
		if (actualType == null || actualType is GenericDefine || !actualType.isOwningModifierAllowed() || actualType.hasAttribute<CAttribute>()) return;

		if (unwrapParentheses(value) is not Name source || source is TypeName || source.isMe) return;
		if (source.define is not DataDefine binding || binding == destination || binding.hasAttribute<UnsafeAttribute>()) return;
		if (source.getTypeName() is not TypeName sourceType || sourceType.isWeak() || sourceType.hasPointerMarks()) return;

		var shares = false;
		if (binding is VarDefine local) shares = local.isLocal() && local.isVar() && !local.isCompilerGenerated && !local.isIteratorBinding && local.meToken == null;
		else if (binding is ParamDefine parameter) shares = !parameter.isIn() && !parameter.isSpecializationParameter;
		if (!shares) return;

		throw new Compiler.Error($"`{source.token.toText()}` does not give up its owner; use `copy`, or make it an `out` local or `in` parameter: {token.toError()}");
	}

	// Assigning to an owning `var` local drops the value it held. The local may be unset on some
	// paths, and the analysis can visit an assignment more than once, so differing answers become a test.
	private static void recordPreviousDrop(BinaryOperator assignment, VarDefine local, OwnershipState state)
	{
		if (!local.isLocal() || !local.isVar() || local.isCompilerGenerated || local.isIteratorBinding) return;
		if (local.hasAttribute<UnsafeAttribute>()) return;
		if (local.meToken != null || local.nameToken.kind == Token.Kind.MeKeyword) return;
		if (local.getTypeName() is not TypeName type || type.isWeak() || type.hasPointerMarks()) return;
		if (type.getTypeDefine() is not TypeDefine typeDef) return;

		var actualType = typeDef.getTypeDefine() ?? typeDef;
		if (actualType is not GenericDefine && (!actualType.isOwningModifierAllowed() || actualType.hasAttribute<CAttribute>())) return;

		PreviousDrop drop;
		if (!state.mayBeUnset(local)) drop = PreviousDrop.Always;
		else if (!state.mayBeAssigned(local)) drop = PreviousDrop.Never;
		else drop = PreviousDrop.IfSet;

		if (assignment.previousDrop != PreviousDrop.None && assignment.previousDrop != drop) drop = PreviousDrop.IfSet;
		assignment.previousDrop = drop;
		if (drop == PreviousDrop.IfSet) local.needsNilInit = true;
		if (drop == PreviousDrop.Never) return;

		if (currentFlow != null &&
			!actualType.isOwningInlineType() && (
				actualType is not GenericDefine parameter ||
				parameter.mayDropSpecializedOwner()
			))
			addDestroyed(currentFlow, type);

		if (actualType.freeFuncDefine is FuncDefine destructor)
		{
			analyzeCallEffect(destructor, state, null, type);
			local.ownModule?.addUsedFuncDefine(destructor);

			if (destructor.ownModule != local.ownModule)
				destructor.isUsedByOtherModules = true;
		}
	}

	// Assigning to an optional owning field or global drops the owner it held. The target is tested at
	// run time, so this only applies where the storage is known to hold nil or an owner.
	private static void recordStoredDrop(BinaryOperator assignment, Node lhs, OwnershipState state)
	{
		if (assignment.token.isGenerated()) return;

		if (isRefValue(lhs))
		{
			// The storage a `ref` refers to always holds a value: the old one is dropped once the new one is complete.
			if (lhs.getTypeName() is not TypeName referred || referred.isWeak()) return;
			var referredDef = referred.getTypeDefine();
			referredDef = referredDef?.getTypeDefine() ?? referredDef;
			if (referredDef == null || referredDef is GenericDefine || !referredDef.isOwningInlineType() || referredDef.hasAttribute<CAttribute>()) return;
			assignment.previousDrop = PreviousDrop.Always;
			if (referredDef.freeFuncDefine is FuncDefine referredDestructor)
			{
				analyzeCallEffect(referredDestructor, state, null, referred);
				var userModule = assignment.nodeA.findTail<Name>()?.define?.ownModule;
				userModule?.addUsedFuncDefine(referredDestructor);
				if (referredDestructor.ownModule != userModule) referredDestructor.isUsedByOtherModules = true;
			}
			return;
		}

		VarDefine? target = null;
		if (lhs is Name { define: VarDefine global } && global.isGlobal()) target = global;
		else if (lhs is DotOperator { nodeB: Name { define: VarDefine member } } && (member.isMember() || member.isGlobal())) target = member;
		if (target == null || !target.isVar() || target.hasAttribute<UnsafeAttribute>()) return;

		if (lhs.getTypeName() is not TypeName type || type.isWeak() || type.hasPointerMarks()) return;
		// A global that is not optional has no `nil` state to test before its first assignment.
		if (!type.hasQuestionMark() && target.isGlobal()) return;
		if (type.getTypeDefine() is not TypeDefine typeDef) return;
		var actualType = typeDef.getTypeDefine() ?? typeDef;
		// A field of a generic type holds an owner in some specializations; the lowering decides for each.
		var genericType = actualType as GenericDefine;
		if (genericType != null && genericType.valueType != null) return;
		if (genericType == null && (!actualType.isOwningModifierAllowed() || actualType.hasAttribute<CAttribute>())) return;

		// `a.b = f(a.b)`: the take left the target nil, so there is nothing to drop.
		if (takesTarget(assignment.nodeB, lhs))
		{
			assignment.previousDrop = PreviousDrop.Never;
			return;
		}

		if (!target.isGlobal() && !holdsInitializedStorage((DotOperator)lhs, target, state)) return;

		assignment.previousDrop = PreviousDrop.Always;
		if (currentFlow != null && !actualType.isOwningInlineType() && (genericType == null || genericType.mayDropSpecializedOwner()))
			addDestroyed(currentFlow, type);

		if (actualType.freeFuncDefine is FuncDefine destructor)
		{
			analyzeCallEffect(destructor, state, null, type);
			target.ownModule?.addUsedFuncDefine(destructor);
			if (destructor.ownModule != target.ownModule) destructor.isUsedByOtherModules = true;
		}
	}

	// False where the field may still be raw storage: inside an `init`, or in an inline local built member by member.
	private static bool holdsInitializedStorage(DotOperator lhs, VarDefine field, OwnershipState state)
	{
		Node node = lhs;
		while (node is DotOperator dot)
		{
			if (dot != lhs && dot.nodeB is Name { define: VarDefine through } && through.isGlobal()) return true;
			node = unwrapParentheses(dot.nodeA);
		}
		if (node is not Name root || root is TypeName) return false;

		if (root.isMe)
		{
			if (analyzedFunction == null || analyzedFunction.keyToken.kind != Token.Kind.InitKeyword) return true;
			// An `init` tracks which of its own fields are built.
			return unwrapParentheses(lhs.nodeA) == root && field.ownDefine == analyzedFunction.ownDefine && state.fieldIsAssigned(field);
		}

		if (root.define is ParamDefine) return true;
		if (root.define is not VarDefine local || local.hasAttribute<UnsafeAttribute>() || local.isCompilerGenerated) return false;
		if (local.isGlobal() || local.isRef() || local.assignment != null) return true;
		return local.isLocal() && tracksAssignment(local);
	}

	private static FuncDefine? analyzedFunction;

	// True when `value` is a plain call that takes the assignment target as a direct argument, and
	// nothing else it is given leads back to the target's root.
	private static bool takesTarget(Node value, Node lhs)
	{
		var node = unwrapParentheses(value);
		while (node is FailHandler || node is FaultHandler)
		{
			if (node is FailHandler failHandler) node = unwrapParentheses(failHandler.node);
			else node = unwrapParentheses(((FaultHandler)node).node);
		}
		if (node is DotOperator dot)
		{
			if (!dot.nodeA.isTypeName()) return false; // A method call: the receiver may reach the target.
			node = dot.nodeB;
		}
		if (node is not Call call || call.arguments == null || call.funcDefine == null) return false;
		if (call.funcDefine.meToken != null) return false;

		var root = pathRoot(lhs);
		if (root == null) return false;

		var found = false;
		foreach (var argument in call.arguments)
		{
			var arg = unwrapParentheses(argument);
			if (arg is TakeAction take)
			{
				arg = unwrapParentheses(take.node);
				if (samePath(arg, lhs))
				{
					if (found) return false;
					found = true;
					continue;
				}
			}
			if (arg is Literal) continue;
			var argRoot = pathRoot(arg);
			if (argRoot == null || sameRoot(argRoot, root)) return false;

			// Another owner cannot alias the target's root; a borrow could.
			if (argument is TakeAction || unwrapParentheses(argument) is TakeAction) continue;
			var argType = arg.getTypeDefine();
			argType = argType?.getTypeDefine() ?? argType;
			if (argType == null || !argType.isNumeric || arg.getTypeName()?.hasPointerMarks() == true) return false;
		}
		return found;
	}

	private static Name? pathRoot(Node node)
	{
		node = unwrapParentheses(node);
		while (node is DotOperator dot) node = unwrapParentheses(dot.nodeA);
		if (node is Name name && name is not TypeName) return name;
		return null;
	}

	private static bool sameRoot(Name a, Name b)
	{
		if (a.isMe || b.isMe) return a.isMe && b.isMe;
		return a.define != null && a.define == b.define;
	}

	private static bool samePath(Node a, Node b)
	{
		a = unwrapParentheses(a);
		b = unwrapParentheses(b);
		if (a is DotOperator dotA && b is DotOperator dotB)
		{
			if (dotA.nodeB is not Name fieldA || dotB.nodeB is not Name fieldB) return false;
			if (fieldA.define == null || fieldA.define != fieldB.define) return false;
			return samePath(dotA.nodeA, dotB.nodeA);
		}
		if (a is Name nameA && a is not TypeName && b is Name nameB && b is not TypeName) return sameRoot(nameA, nameB);
		return false;
	}

	private static bool isNilLiteral(Node node)
	{
		return unwrapParentheses(node) is Literal { token.kind: Token.Kind.NoneLiteral };
	}

	private static int faultCatchAllDepth; // Enclosing `!!` chains that catch every fault.

	// A fault from `call` that no catch-all covers may leave the function: record the cleanup that runs first.
	private static void recordFaultExit(Call call, OwnershipState state)
	{
		call.propagatesFault = false;
		if (faultCatchAllDepth != 0 || activeFrame == null || !EffectAnalysis.mayFault(call.funcDefine)) return;

		call.propagatesFault = true;
		call.faultExits.Clear();
		call.faultFrees = withFieldFrees(activeFrame.collect(new OwnershipState(state), true, false, call.faultExits), state, call.openToken);
	}

	private static void analyzeExpr(Node expr, OwnershipState invalidated)
	{
		switch (expr)
		{
			case TakeAction takeAction:
			{
				if (takeAction.isConsuming)
				{
					// The field is read, then the local is finished: its other members are destroyed here.
					analyzeExpr(takeAction.node, invalidated);
					invalidated.Add(takeAction.consumedLocal!);
					if (currentFlow != null) currentFlow.destroysAny = true;
					break;
				}

				var target = unwrapParentheses(takeAction.node);
				if (target is Name { define: VarDefine local }) invalidated.read(local, takeAction.keyToken);
				if (validityKey(target) is { } taken)
				{
					if (currentFlow != null && isGlobalFact(taken) && taken.binding is VarDefine global) currentFlow.writes.Add(global);
					invalidated.valid.RemoveWhere(key => key.includes(taken));
				}
				if (tryTupleField(target, out var field))
				{
					analyzeExpr(target, invalidated);
					invalidated.Add(field);
					break;
				}
				if (target is Name targetName &&
					targetName is not TypeName &&
					isTakeTrackedBinding(targetName.define, out var trackedDef))
				{
					if (invalidated.Contains(trackedDef))
					{
						throw new Compiler.Error($"Cannot use `{targetName.token.toText()}` after ownership was transferred with `take`: {targetName.token.toError()}");
					}
					checkTupleFields(trackedDef, invalidated);
					invalidated.Add(trackedDef);
				}
				else
				{
					analyzeExpr(takeAction.node, invalidated);
				}
				break;
			}

			case CopyAction copyAction:
				analyzeExpr(copyAction.node, invalidated);
				break;

			case FreeAction freeAction:
			{
				BaseFreeAnalysis.recordFree(analyzedFunction, freeAction);
				var freeEffects = new FunctionFlow();
				addFreed(freeEffects, freeAction.node);
				if (currentFlow != null)
				{
					mergeDestroys(currentFlow, freeEffects, true);
					if (validityKey(freeAction.node) is { } freed && isGlobalFact(freed) && freed.binding is VarDefine global) currentFlow.writes.Add(global);
				}
				forgetDestroyed(invalidated, closeDestroys(freeEffects));
				// A `free` through a trait runs the `free` of whichever type it is: those are in `destroyCalls`.
				var throughTrait = freeAction.call?.funcDefine is FuncDefine freeFunction &&
					!functionFlows.ContainsKey(freeFunction) &&
					freeFunction.ownDefine is TypeDefine freeOwner && freeOwner.isTrait();
				if (throughTrait)
				{
					foreach (var destroyCall in new List<FuncDefine>(freeEffects.destroyCalls)) analyzeCallEffect(destroyCall, invalidated);
				}
				else if (freeAction.call != null) analyzeCallEffect(freeAction.call.funcDefine, invalidated);
				var target = unwrapParentheses(freeAction.node);
				if (target is Name { define: VarDefine local }) invalidated.read(local, freeAction.keyToken);
				if (tryTupleField(target, out var field))
				{
					analyzeExpr(target, invalidated);
					invalidated.Add(field);
					break;
				}
				if (target is Name targetName &&
					targetName is not TypeName &&
					isTakeTrackedBinding(targetName.define, out var trackedDef))
				{
					if (invalidated.Contains(trackedDef))
					{
						throw new Compiler.Error($"Cannot use `{targetName.token.toText()}` after ownership was transferred or freed: {targetName.token.toError()}");
					}
					checkTupleFields(trackedDef, invalidated);
					invalidated.Add(trackedDef);
				}
				else
				{
					analyzeExpr(freeAction.node, invalidated);
				}
				break;
			}

			case FailHandler failHandler:
			{
				// Arguments are consumed whether or not the call fails, so the handler starts from the state after the left side.
				analyzeExpr(failHandler.node, invalidated);
				var failed = new OwnershipState(invalidated);
				clearFailedBase(failHandler.node, failed);
				if (failHandler.block != null)
				{
					if (analyzeScope(failHandler.block, failed, activeBreakStates, new ExitFrame(activeFrame, false))) invalidated.merge(failed);
				}
				else if (!analyzeExit(failHandler.handler!, failed, activeBreakStates, activeFrame!))
				{
					analyzeExpr(failHandler.handler!, failed);
					invalidated.merge(failed);
				}
				break;
			}

			case FaultHandler faultHandler:
			{
				// A chain of `!!` clauses handles one left side.
				var clauses = new List<FaultHandler>();
				Node guarded = faultHandler;
				while (guarded is FaultHandler clause)
				{
					clauses.Insert(0, clause);
					guarded = clause.node;
				}

				var catchesAll = faultHandler.isCatchAll();
				if (catchesAll) ++faultCatchAllDepth;
				try { analyzeExpr(guarded, invalidated); }
				finally { if (catchesAll) --faultCatchAllDepth; }

				var entry = new OwnershipState(invalidated);
				clearFailedBase(guarded, entry);

				// Without a catch-all, an unmatched fault leaves the function from here.
				faultHandler.propagates = false;
				if (!catchesAll && faultCatchAllDepth == 0 && activeFrame != null)
				{
					faultHandler.propagates = true;
					faultHandler.freeScopeExits.Clear();
					faultHandler.scopeExitFrees = withFieldFrees(activeFrame.collect(new OwnershipState(entry), true, false, faultHandler.freeScopeExits), entry, faultHandler.token);
				}

				foreach (var clause in clauses)
				{
					var faulted = new OwnershipState(entry);
					if (clause.block != null)
					{
						if (analyzeScope(clause.block, faulted, activeBreakStates, new ExitFrame(activeFrame, false))) invalidated.merge(faulted);
					}
					else
					{
						analyzeExit(clause.handler!, faulted, activeBreakStates, activeFrame!);
					}
				}
				break;
			}

			case Parentheses paren:
				analyzeExpr(paren.node, invalidated);
				break;

			case UnaryOperator unaryOp:
				analyzeExpr(unaryOp.node, invalidated);
				break;

			case BinaryOperator binOp:
				if (binOp.token.kind == Token.Kind.NilHandlerOperator)
				{
					// The fallback runs on only some paths.
					analyzeExpr(binOp.nodeA, invalidated);
					var fallback = new OwnershipState(invalidated);
					if (FailHandler.isExit(binOp.nodeB) && activeFrame != null)
					{
						analyzeExit(binOp.nodeB, fallback, activeBreakStates, activeFrame);
						break;
					}
					analyzeExpr(binOp.nodeB, fallback);
					invalidated.merge(fallback);
					break;
				}
				if (binOp.token.kind is Token.Kind.AndKeyword or Token.Kind.OrKeyword)
				{
					analyzeExpr(binOp.nodeA, invalidated);
					var rhs = new OwnershipState(invalidated);
					refineNilCondition(binOp.nodeA, rhs, binOp.token.kind == Token.Kind.AndKeyword);
					analyzeExpr(binOp.nodeB, rhs);
					invalidated.merge(rhs);
					break;
				}
				if (binOp.token.kind == Token.Kind.EqualOperator)
				{
					var lhs = unwrapParentheses(binOp.nodeA);
					var destination = (lhs as Name)?.define as VarDefine;
					// A pointer aimed at a blank local may fill it.
					if (lhs.getTypeName()?.hasPointerMarks() == true && rootLocal(binOp.nodeB) is VarDefine aimed) invalidated.fill(aimed);
					analyzeOwningValue(binOp.nodeB, destination?.isLocal() == true ? destination : null, invalidated, binOp.token);
					if (rootLocal(lhs) is VarDefine filled) invalidated.fill(filled);
					if (binOp.funcDefine == null)
						rejectSharedOwner(binOp.nodeB, binOp.nodeA.findTail<Name>()?.define as DataDefine, lhs.getTypeName(), binOp.token, isRefValue(lhs));
					if (binOp.funcDefine == null)
						rejectOwningUpcast(binOp.nodeB, binOp.nodeA.findTail<Name>()?.define as DataDefine, lhs.getTypeName(), binOp.token);
					if (binOp.funcDefine == null)
						BaseFreeAnalysis.recordConversion(analyzedFunction, binOp.nodeB, lhs.getTypeName(), binOp.token);
					var wasAssigned = destination == null || invalidated.mayBeAssigned(destination);
					if (binOp.funcDefine == null && destination != null && lhs is not TypeName)
					{
						recordPreviousDrop(binOp, destination, invalidated);
					}
					if (lhs is Name { define: VarDefine local } && tracksAssignment(local))
					{
						invalidated.write(local);
					}
					if (binOp.funcDefine == null) recordStoredDrop(binOp, lhs, invalidated);
					recordFieldAssignment(lhs, invalidated, binOp.token.isGenerated());
					if (!binOp.token.isGenerated()) recordFieldSetup(lhs, invalidated);
					if (validityKey(lhs) is { } assigned)
					{
						if (currentFlow != null && isGlobalFact(assigned) && assigned.binding is VarDefine global)
							currentFlow.writes.Add(global);
						invalidated.valid.RemoveWhere(key => key.includes(assigned) || (assigned.parent != null && !assigned.includes(key) && key.hasField(assigned.binding)));
					}
					if (tryTupleField(lhs, out var field) && lhs is DotOperator fieldAccess)
					{
						analyzeExpr(fieldAccess.nodeA, invalidated);
						if (!invalidated.isHandled(field))
							throw new Compiler.Error($"Handle `out` field `{field.field.nameToken.toText()}` before replacing it: {binOp.token.toError()}" + Compiler.guide("out"));
						invalidated.Remove(field);
						if (unwrapParentheses(binOp.nodeB) is Literal { token.kind: Token.Kind.NoneLiteral }) invalidated.markNil(field);
					}
					else if (lhs is Name lhsName &&
						lhsName is not TypeName &&
						isTakeTrackedBinding(lhsName.define, out var lhsTrackedDef))
					{
						var lhsType = lhsTrackedDef.getTypeName()?.getTypeDefine();
						lhsType = lhsType?.getTypeDefine() ?? lhsType;
						var isGenerated = lhsTrackedDef is VarDefine { isCompilerGenerated: true };
						if (lhsType?.isOwningModifierAllowed() == true && !isGenerated && wasAssigned && !invalidated.isHandled(lhsTrackedDef))
							throw new Compiler.Error($"Take or free `{lhsName.token.toText()}` before replacing it: {binOp.token.toError()}");
						invalidated.Remove(lhsTrackedDef);
						if (isNilLiteral(binOp.nodeB)) invalidated.markNil(lhsTrackedDef);
						foreach (var member in tupleOutFields(lhsTrackedDef)) invalidated.Remove((lhsTrackedDef, member));
					}
					else
					{
						analyzeExpr(binOp.nodeA, invalidated);
					}
					if (binOp.funcDefine == null && destination != null &&
						lhs.getTypeName() is TypeName targetType && (targetType.isWeak() || targetType.hasQuestionMark()) &&
						unwrapParentheses(binOp.nodeB) is not Literal { token.kind: Token.Kind.NoneLiteral } &&
						binOp.nodeB.getTypeName() is TypeName sourceType && !sourceType.isWeak() &&
						!sourceType.hasQuestionMark() && !sourceType.hasPointerMarks() &&
						validityKey(lhs) is { } initialized)
					{
						invalidated.valid.Add(initialized);
					}
				}
				else
				{
					analyzeExpr(binOp.nodeA, invalidated);
					analyzeExpr(binOp.nodeB, invalidated);
				}
				if (binOp.funcDefine != null) analyzeCallEffect(binOp.funcDefine, invalidated);
				break;

			case DotOperator dotOp:
				if (dotOp.nodeB is Call memberCall) analyzeExpr(memberCall, invalidated);
				if (dotOp.implicitInitializer is Call initializer) analyzeCallEffect(initializer.funcDefine, invalidated, initializer);
				if (tryTupleField(dotOp, out var readField) && invalidated.Contains(readField))
					throw new Compiler.Error($"Cannot use `out` field `{readField.field.nameToken.toText()}` after ownership was transferred or freed: {dotOp.token.toError()}" + Compiler.guide("out"));
				if (!dotOp.nodeA.isTypeName())
				{
					var isFieldAccess = dotOp.nodeB is Name { define: VarDefine };
					if (isFieldAccess) recordFieldRead(dotOp, invalidated);
					var outerReadsField = readsFieldOfMe;
					readsFieldOfMe = isFieldAccess;
					analyzeExpr(dotOp.nodeA, invalidated);
					readsFieldOfMe = outerReadsField;
					if (isFieldAccess) requireValid(dotOp.nodeA, invalidated, dotOp.token);
				}
				break;

			case Call call:
				fillLent(call, invalidated);
				if (call.node is DotOperator { nodeB: Call } qualifiedCall)
					analyzeExpr(qualifiedCall.nodeB, invalidated);
				if (call.node is DotOperator callDot)
				{
					if (!callDot.nodeA.isTypeName())
					{
						analyzeExpr(callDot.nodeA, invalidated);
						if (call.funcDefine?.meToken != null) requireValid(callDot.nodeA, invalidated, callDot.token);
					}
				}
				else if (call.node is not Name)
				{
					analyzeExpr(call.node, invalidated);
				}

				if (call.arguments != null)
				{
					foreach (var arg in call.arguments)
					{
						analyzeExpr(arg, invalidated);
					}
				}
				rejectOwningUpcasts(call);
				BaseFreeAnalysis.recordCall(analyzedFunction, call);
				analyzeCallEffect(call.funcDefine, invalidated, call);
				recordFaultExit(call, invalidated);
				if (call.baseInitOwner != null && fallibleInitMe != null) invalidated.assignField(fallibleInitMe);
				recordInitCall(call, invalidated);
				// The `init` a delegating call runs has set up every field.
				if (call.isDelegatingInit && call.baseInitOwner!.definition is CodeScope { varDefines: not null } delegatedScope)
				{
					foreach (var delegatedField in delegatedScope.varDefines)
						if (isOwningField(delegatedField) || isAspectField(delegatedField)) invalidated.assignField(delegatedField);
				}
				break;

			case Bracket { indexCall: not null } indexed:
				// A setter (`local[i] = value`) may fill a blank local.
				if (indexed.indexCall.funcDefine?.returnDefine?.getTypeName() == null && rootLocal(indexed.node) is VarDefine indexedBlank) invalidated.fill(indexedBlank);
				analyzeExpr(indexed.indexCall, invalidated);
				break;

			case Bracket bracket:
				analyzeExpr(bracket.node, invalidated);
				if (bracket.arguments != null)
				{
					foreach (var arg in bracket.arguments)
					{
						analyzeExpr(arg, invalidated);
					}
				}
				break;

			case Name name:
				if (name.isMe && !readsFieldOfMe && !name.token.isGenerated()) recordWholeUse(name, invalidated);
				if (name.implicitInitializer is Call implicitCall) analyzeCallEffect(implicitCall.funcDefine, invalidated, implicitCall);
				if (name is not TypeName && name.define is VarDefine localRead) invalidated.read(localRead, name.token);
				if (name is not TypeName && name.define is VarDefine { isConsumedByTake: true } consumed && invalidated.Contains(consumed))
				{
					throw new Compiler.Error($"Cannot use `{name.token.toText()}` after a `take` of its field consumed it: {name.token.toError()}");
				}
				if (name is not TypeName &&
					isTakeTrackedBinding(name.define, out var readTrackedDef) &&
					invalidated.Contains(readTrackedDef))
				{
					throw new Compiler.Error($"Cannot use `{name.token.toText()}` after ownership was transferred or freed: {name.token.toError()}");
				}
				if (name is not TypeName && name.define is DataDefine { borrowSources: not null } borrow)
				{
					// The record a `ref` points at has moved or been dropped.
					foreach (var source in borrow.borrowSources)
					{
						if (isTakeTrackedBinding(source, out var movedSource) && invalidated.Contains(movedSource))
							throw new Compiler.Error($"Cannot use `{name.token.toText()}`: it refers to `{source.nameToken.toText()}`, whose value was moved or freed: {name.token.toError()}");
					}
				}
				break;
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
