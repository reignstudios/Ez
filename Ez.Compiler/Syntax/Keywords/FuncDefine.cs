namespace Ez;

public class FuncDefine : KeyDefine
{
	public ParamDefine[]? parameters;
	public ReturnDefine? returnDefine;

	internal bool isUsedByOtherModules;
	internal Node[] constructorSetup = [];
	// For the `init` of a `piece` with aspects: the code that gives the instance its row. It runs once,
	// so an `init` that calls another one with `me(...)` leaves it to that one.
	internal Node[] hostRegistration = [];
	internal bool delegates;
	internal ReturnAction? constructorReturn;
	internal bool isAlias => this.aliasExpression != null;
	internal bool isInitializerDefine;
	internal Parser? defaultBody; // For a function of a trait that has a body: where it is written.
	internal bool isTraitDefault; // A copy of such a function, in a type that implements the trait.
	internal bool isDeclaration; // Written without a body: a C function, or a function of a `trait`.
	internal FlagsOp flagsOp; // Set for a function of a `@flags` enum, which the lowering writes as integer operations.
	internal Node? aliasExpression;
	internal bool isInjectedInit; // The `init()` of a type that declares no `init`.
	internal bool isInjectedInitUsed;
	internal System.Collections.Generic.List<VarDefine>? genericDefaults; // Fields of a generic parameter's type this `init` leaves to their default.
	internal System.Collections.Generic.List<FuncDefine>? defaultInits; // The `init()`s this `init` runs to give fields, or the base part, their default.
	internal Compiler.Error? injectedInitError; // Why the compiler cannot write it; reported when it is used.
	// Full setup of `me` (see `TakeAction`): the defaults written before a statement that uses `me` as a whole.
	internal System.Collections.Generic.Dictionary<Node, InitSetup>? initSetupBefore;
	internal bool isInitSetupAnalyzed;

	public FuncDefine(
		Module? ownModule,
		KeyDefine? ownDefine,
		CodeScope? ownScope,
		Token keyToken,
		Token? meToken,
		Token nameToken,
		ParamDefine[]? parameters,
		ReturnDefine? returnDefine,
		Attribute[]? attributes
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		keyToken,
		meToken,
		nameToken,
		attributes
	)
	{
		this.parameters = parameters;
		if (parameters != null)
		{
			int index = 0;
			foreach (var parameter in parameters)
			{
				if (!parameter.isSpecializationParameter) continue;
				if (parameter.isTypeParameter)
				{
					parameter.typeParameter = new GenericDefine(ownModule, this, ownScope as CodeScope, new TypeName(parameter.nameToken, null, null), index);
					parameter.typeParameter.constraintNode = parameter.constraintNode;
				}
				++index;
			}
		}
		this.returnDefine = returnDefine;
		if (this.returnDefine != null)
		{
			this.returnDefine.ownDefine = this;
		}
	}

	public override TypeName? getTypeName() { return this.returnDefine?.getTypeName(); }
	public override TypeDefine? getTypeDefine() { return this.returnDefine?.getTypeDefine(); }

	public override bool hasMemoryAddress()
	{
		return this.returnDefine?.hasMemoryAddress() ?? false;
	}

	public override int getPointerDepth(DefineContext context, int depth)
	{
		return this.returnDefine?.getPointerDepth(context, depth) ?? depth;
	}

	// `func me [](index Count) T`: called as `value[index]`.
	internal bool isIndexOperator()
	{
		return this.nameToken.kind == Token.Kind.ArrayPtr;
	}

	// `func me []=(index Count, in item T)`: called as `value[index] = item`.
	internal bool isIndexSetter()
	{
		return this.nameToken.kind == Token.Kind.ArraySet;
	}

	internal bool hasVarArgs()
	{
		return this.parameters != null && this.parameters.Length != 0 && this.parameters[this.parameters.Length - 1] is VarArgsParamDefine;
	}

	// The number of declared parameters, excluding a trailing `...`.
	internal int getFixedParameterCount()
	{
		if (this.parameters == null) return 0;
		if (this.hasVarArgs()) return this.parameters.Length - 1;
		return this.parameters.Length;
	}

	public bool hasParameter(ParamDefine parameter)
	{
		if (this.parameters == null) return false;

		foreach (var param in this.parameters)
		{
			if (param == parameter) return true;
		}

		return false;
	}

	private bool hasAliasParameter(Token name)
	{
		if (this.parameters == null) return false;

		foreach (var parameter in this.parameters)
		{
			if (parameter.nameToken.isText(name))
			{
				return true;
			}
		}

		return false;
	}

	internal Definition? lowerAlias(Definition? definition)
	{
		if (definition is not Assignment assignment) return definition;

		var expression = TakeAction.unwrapParentheses(assignment.node);

		var call = expression is DotOperator dot ? dot.nodeB as Call : expression as Call;
		if (call == null) throw new Compiler.Error($"An alias requires a call: {assignment.equalToken.toError()}");

		if (call.arguments != null)
		{
			foreach (var argument in call.arguments)
			{
				var value = TakeAction.unwrapParentheses(argument);
				if (value.isCompileTimeValue()) continue;
				if (value is Name name && name is not TypeName && this.hasAliasParameter(name.token)) continue;
				throw new Compiler.Error($"Alias arguments must be compile-time values or alias parameters: {assignment.equalToken.toError()}");
			}
		}

		this.aliasExpression = expression;

		var body = new CodeScope();
		if (this.returnDefine != null)
		{
			this.constructorReturn = new ReturnAction(this.ownModule, this, body, assignment.equalToken, expression);
			body.addNode(this.constructorReturn);
		}
		else
		{
			body.addNode(expression);
		}
		return body;
	}

	public override void injectPostResolve(Module? ownModule, CodeScope? ownScope, Node? context)
	{
		if (this.parameters != null)
		{
			foreach (var parameter in this.parameters)
			{
				if ((!parameter.isIn() && !parameter.isOut()) || parameter.getTypeName()?.hasPointerMarks() == true) continue;
				var pinned = parameter.getTypeDefine();
				pinned = pinned?.getTypeDefine() ?? pinned;
				if (pinned != null && pinned is not GenericDefine && pinned.isPiece() && pinned.isPinnedPiece())
					throw new Compiler.Error($"{pinned.describePinned()} stays where it is, so a function can borrow it (`{parameter.nameToken.toText()} {pinned.nameToken.toText()}`) and cannot take or give it: {parameter.nameToken.toError()}");
			}
		}

		if (this.keyToken.kind == Token.Kind.InitKeyword && !this.isAlias && this.ownDefine is not Module)
		{
			if (this.ownDefine == null) throw new Compiler.Error("Failed to inject init setup code: OwnDefine is null");
			if (this.definition is not CodeScope codeDef) throw new Compiler.Error("Failed to inject init setup code: Definition is not a CodeScope");

			switch (this.ownDefine.keyToken.kind)
			{
				case Token.Kind.StructKeyword:
					//this.injectUnsetMemberDefaults(codeDef);
					this.injectMeStackVariable(codeDef);
					this.injectMeReturn(codeDef);
					break;

				case Token.Kind.ObjectKeyword:
				case Token.Kind.ErrorKeyword:
				case Token.Kind.MemoryKeyword:
					//this.injectUnsetMemberDefaults(codeDef);
					this.injectMeHeapVariable(codeDef);
					this.injectMeReturn(codeDef);
					break;

				case Token.Kind.EntityKeyword:
					this.injectMeHeapVariable(codeDef);
					//this.injectUnsetMemberDefaults(codeDef);
					this.injectMeReturn(codeDef);
					break;

				case Token.Kind.PieceKeyword:
				case Token.Kind.TupleKeyword:
				case Token.Kind.AspectKeyword:
					//this.injectUnsetMemberDefaults(codeDef);
					this.injectMeStackVariable(codeDef);
					this.injectMeReturn(codeDef);
					break;

				default:
					throw new Compiler.Error("Failed to inject init setup code: Invalid type kind.");
			}
		}

		base.injectPostResolve(ownModule, ownScope, context);
	}

	private void injectMeStackVariable(CodeScope codeDef)
	{
		var tyepName = this.getTypeName();
		if (tyepName == null) throw new Compiler.Error("Failed to inject init setup code: Type node is null.");

		if (this.ownDefine is TypeDefine { } pieceHost && pieceHost.isPiece() && pieceHost.isAspectHost())
		{
			this.hostRegistration = pieceHost.buildEntityRegistrationNodes(Token.MeKeyword, this, codeDef);
			codeDef.insertNodes(this.hostRegistration);
		}

		// Ez: `var me Type`
		var meVarDef = new VarDefine(
			this.ownModule,
			this,
			codeDef,
			Token.VarKeyword,
			null,
			Token.MeKeyword,
			tyepName,
			null, null
		) {
			isCompilerGenerated = true
		};

		codeDef.insertNode(meVarDef);
		this.constructorSetup = [meVarDef];
		meVarDef.resolveStructure(this.ownModule, codeDef, null);
		foreach (var node in this.hostRegistration) node.resolveStructure(this.ownModule, codeDef, null);
	}

	private void injectMeHeapVariable(CodeScope codeDef)
	{
		//var meTypeName = this.ownDefine.getTypeName();
		var meTypeName = this.getTypeName(); // NOTE: We depend on `init` overload to get TypeName here?
		if (meTypeName == null) throw new Compiler.Error("Failed to inject init setup code: Type node is null.");

		var owner = (TypeDefine)this.ownDefine!;
		Node? tailSize = null;
		if (owner == Compiler.ezType_Memory)
		{
			var size = this.parameters![0];
			tailSize = new Name(size.nameToken) { define = size };
		}
		else if (owner.isMemory())
		{
			this.injectMeStackVariable(codeDef);
			return;
		}
		var nodes = owner.buildHeapAllocation(this, codeDef, Token.MeKeyword, meTypeName, tailSize);
		codeDef.insertNodes(nodes);
		this.constructorSetup = nodes;
		foreach (var node in nodes) node.resolveStructure(this.ownModule, codeDef, null);
	}

	//private void injectUnsetMemberDefaults(CodeScope codeDef)
	//{
	//	var typeScope = this.ownDefine!.definition as CodeScope;
	//	if (typeScope == null) throw new Compiler.Error($"Failed to inject unset member defaults for {this.ownDefine!.nameToken.toText()}: Invalid definition scope.");
	//	if (typeScope.varDefines.IsNullOrEmpty()) return;

	//	// Go through all the variables of the type.
	//	var missingAssignmentNodes = new Node[] { };
	//	foreach (var varDef in typeScope.varDefines!)
	//	{
	//		if (!varDef.isMember()) continue;
	//		if (varDef.hasAttribute<UnsetAttribute>()) continue; // Explicitly skip `@unset` definitions.

	//		var varTypeName = varDef.getTypeName()!;
	//		var varTypeDef = varDef.getTypeDefine();
	//		if (varTypeName == null) throw new Compiler.Error($"Failed to get varDef's TypeName: {varDef.nameToken.toText()}");
	//		if (varTypeDef == null) throw new Compiler.Error($"Failed to get varDef's TypeDefine: {varDef.nameToken.toText()}");

	//		// See if the init function has explictly assigned them or not.
	//		var hasAssignedVarDef = false;
	//		foreach (var node in codeDef.nodes)
	//		{
	//			if (node is BinaryOperator eqEper && eqEper.token.kind == Token.Kind.EqualOperator)
	//			{
	//				if (eqEper.nodeA is not DotOperator dotOper) continue;
	//				if (dotOper.nodeA is not Name meName || meName.token.kind != Token.Kind.MeKeyword) continue;
	//				//if (dotOper.nodeB is not Name memberNode || memberNode.token.kind != Token.Kind.LowerCaseWord) continue;
	//				if (dotOper.nodeB is not Name memberName) continue;

	//				//var memberTypeDef = memberName.getTypeDefine();
	//				//if (memberTypeDef == null) throw new Compiler.Error($"Failed to get varDef's TypeDefine: {varDef.nameToken.toText()}");

	//				if (varDef.nameToken.isText(memberName.token))
	//				{
	//					hasAssignedVarDef = true;
	//					//break; // HACK: For now just assume a simple flat assignment with no branches or loops.
	//				}
	//			}
	//		}

	//		if (!hasAssignedVarDef)
	//		{
	//			var assignToken = varTypeDef.isPointerWhenMember() ? Token.NoneLiteral : Token.ZeroLiteral;
	//			var assignNode = new BinaryOperator(
	//				Token.EqualOperator,
	//				new DotOperator(
	//					Token.DotOperator,
	//					new Name(Token.MeKeyword),
	//					new Name(varDef.nameToken)
	//				),
	//				Literal.create(assignToken)
	//			);

	//			// Ez: `me.member = <default>`
	//			missingAssignmentNodes = missingAssignmentNodes.Add(assignNode);
	//			//codeDef.insertNode(assignNode);
	//		}
	//	}

	//	if (missingAssignmentNodes.Length > 0)
	//	{
	//		codeDef.insertNodes(missingAssignmentNodes);
	//	}
	//}

	private void injectMeReturn(CodeScope codeDef)
	{
		var returnToken = Token.ReturnKeyword;

		// Ez: `return me`
		this.constructorReturn = new ReturnAction(
				this.ownModule,
				this,
				codeDef,
				returnToken,
				new Name(Token.MeKeyword)
			);
		codeDef.addNode(this.constructorReturn);
	}

	internal sealed record ValueSpecialization(UsedGenerics? owner, Generic[] values)
	{
		internal readonly UsedGenerics bindings = new(values);
	}

	internal void prepareSpecialization(ValueSpecialization specialization, UsedGenerics? enclosing)
	{
		var body = new SpecializationBody(this, specialization.bindings, enclosing);
		if (this.parameters != null)
			foreach (var parameter in this.parameters) body.bindNode(parameter);
		body.bindNode(this.returnDefine);
		body.bind(this.definition);
		foreach (var node in this.constructorSetup) body.bindNode(node);
	}
	internal readonly System.Collections.Generic.List<ValueSpecialization> valueSpecializations = new();
	private Scope? signatureScope(Scope? enclosing)
	{
		if (this.extensionScope != null) return new CodeScope { owner = this };
		if (this.parameters != null)
			foreach (var parameter in this.parameters)
				if (parameter.isTypeParameter) return new CodeScope { owner = this };
		return enclosing;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		if (this.meToken != null && this.nameToken.isText(Lexer.baseName))
			throw new Compiler.Error($"A member cannot be named `base`: `me.base` is the base part of a type: {this.nameToken.toError()}" + Compiler.guide("construction"));
		InlineAttribute.validate(this);
		if (this.parameters != null)
		{
			foreach (var parameter in this.parameters)
			{
				if (parameter.isSpecializationParameter && (
						parameter.assignment != null ||
						this.hasAttribute<CAttribute>() ||
						this.keyToken.kind == Token.Kind.IterKeyword
					))
					throw new Compiler.Error($"Invalid generic `def` parameter: {parameter.nameToken.toError()}" + Compiler.guide("def"));

				if (parameter is VarArgsParamDefine && (this.keyToken.kind != Token.Kind.FuncKeyword || !this.hasAttribute<CAttribute>()))
					throw new Compiler.Error($"`...` is only allowed in an `@C` function: {parameter.nameToken.toError()}" + Compiler.guide("variadic"));
			}
		}
		
		if (this.parameters != null)
		{
			foreach (var param in this.parameters)
			{
				param.resolveStructure(ownModule, this.signatureScope(ownScope), null);
			}
		}

		this.returnDefine?.resolveStructure(ownModule, this.signatureScope(ownScope), null);

		if (this.isIndexOperator() || this.isIndexSetter())
		{
			var indexDefine = this.parameters![0].getTypeDefine();
			var countDefine = Compiler.ezType_Count;
			if (indexDefine != countDefine && (indexDefine?.getTypeDefine() ?? indexDefine) != (countDefine?.getTypeDefine() ?? countDefine))
				throw new Compiler.Error($"The index of an index operator is a `Count` parameter: {this.nameToken.toError()}");
		}

		base.resolveStructure(ownModule, ownScope, null);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		if (this.isTraitDefault && Compiler.errorContext == null)
		{
			// An error in a default body is an error of the type that took it.
			var taker = this.ownDefine as TypeDefine;
			var takerName = taker?.nodeHost != null ? $"the node `{taker.nodeField}` of `{taker.nodeHost.nameToken.toText()}`" : $"`{taker?.nameToken.toText()}`";
			Compiler.errorContext = $"This is the default body of `{this.nameToken.toText()}` from a trait, as taken by {takerName}: it can only use what that type has.";
			try { this.resolveStatements(ownModule, ownScope, context, caller); }
			finally { Compiler.errorContext = null; }
			return;
		}
		if (this.requirements == null)
		{
			this.resolveOwnStatements(ownModule, ownScope, context, caller);
			return;
		}

		// The body sees the type parameters with what the `impl` requires of them.
		var previous = new TypeDefine?[this.requirements.Length];
		for (int i = 0; i < this.requirements.Length; ++i)
		{
			previous[i] = this.requirements[i].parameter.scopedConstraint;
			this.requirements[i].parameter.scopedConstraint = this.requirements[i].trait;
		}
		try
		{
			this.resolveOwnStatements(ownModule, ownScope, context, caller);
		}
		finally
		{
			for (int i = 0; i < this.requirements.Length; ++i) this.requirements[i].parameter.scopedConstraint = previous[i];
		}
	}

	private void resolveOwnStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		AutoInit.validate(this);
		if (this.parameters != null)
		{
			foreach (var param in this.parameters)
			{
				param.resolveStatements(ownModule, this.signatureScope(ownScope), null, caller);
			}
		}

		this.returnDefine?.resolveStatements(ownModule, this.signatureScope(ownScope), null, caller);

		// The `me` receiver is written as a parameter of the owner's type, so the owner must be declared even when the body never reads `me`.
		if (this.meToken != null && ownModule != null && this.ownDefine is TypeDefine receiverTypeDef)
		{
			ownModule.addUsedTypeDefine(receiverTypeDef);
		}

		base.resolveStatements(ownModule, ownScope, null, caller);
		if (this.keyToken.kind == Token.Kind.FuncKeyword && this.returnDefine != null && !this.hasAttribute<CAttribute>() && !this.isDeclaration &&
			this.definition is CodeScope body && (ReturnFlow.analyze(body) & ReturnFlow.Exit.Next) != 0)
			throw new Compiler.Error($"Function can reach its end without returning a value: {this.nameToken.toError()}");
		if (this.isAlias && this.keyToken.kind == Token.Kind.InitKeyword &&
			this.constructorReturn?.result is Node result &&
			result.getTypeDefine()?.getTypeDefine() != this.getTypeDefine()?.getTypeDefine())
			throw new Compiler.Error($"An initializer alias must produce its enclosing type: {this.nameToken.toError()}");

		// A function of a `trait` is a declaration: there is no body to analyze.
		if (this.isDeclaration && this.ownDefine is TypeDefine { keyToken.kind: Token.Kind.TraitKeyword }) return;

		TakeAction.registerFunction(this);
		MutationAnalysis.registerFunction(this);
		ElementBorrowAnalysis.registerFunction(this);
		EffectAnalysis.registerFunction(this);
	}

	// ---

	public bool hasMatchingMeParameter(TypeDefine typeDef)
	{
		if (this.meToken == null) return false;
		if (this.ownDefine == null) return false;
		if (this.ownDefine is not TypeDefine ownTypeDef) return false;

		if (ownTypeDef.isNumeric && typeDef.isNumeric && BoolRules.sameKind(ownTypeDef, typeDef)) return true; // NOTE: Special exception - We ALWAYS match Numeric types (regardless of Int or Num).
		if (!typeDef.isSameOrDerivedFrom(ownTypeDef)) return false;

		return true; // Match!
	}

	public bool hasMatchingParameter(int index, TypeDefine typeDef, TypeName? receiverType)
	{
		if (this.parameters == null) return false;
		if (this.parameters.Length != 1) return false;

		var param = this.parameters[index];
		var paramTypeDef = param.getTypeName()?.substituteGenerics(receiverType)?.getTypeDefine();
		if (paramTypeDef == null) throw new Compiler.Error($"Parameter TypeDefine is null: {param.nameToken.toText()}");

		if (paramTypeDef.isNumeric && typeDef.isNumeric && BoolRules.sameKind(paramTypeDef, typeDef)) return true; // NOTE: Special exception - We ALWAYS match Numeric types (regardless of Int or Num).
		if ((paramTypeDef.isNumeric && typeDef is GenericDefine { valueType: null }) ||
			(typeDef.isNumeric && paramTypeDef is GenericDefine { valueType: null })) return true;
		
		if (!typeDef.isSameOrDerivedFrom(paramTypeDef)) return false;

		return true; // Match!
	}

	public bool hasMatchingMeParameters(TypeDefine typeDefA, TypeDefine typeDefB, TypeName? receiverType)
	{
		var typeADefine = typeDefA.getTypeDefine();
		var typeBDefine = typeDefB.getTypeDefine();

		if (typeADefine == null) throw new Compiler.Error($"A TypeDefine is null: {typeDefA.nameToken.toText()}");
		if (typeBDefine == null) throw new Compiler.Error($"B TypeDefine is null: {typeDefB.nameToken.toText()}");

		if (!this.hasMatchingMeParameter(typeADefine)) return false;
		if (!this.hasMatchingParameter(0, typeBDefine, receiverType)) return false;

		return true; // Match!
	}

	// What `impl List<Item Equal> { }` requires of a type parameter of the type for the functions written in it.
	// Such a function exists only for the specializations whose type arguments fit.
	internal sealed class Requirement(GenericDefine parameter, TypeDefine trait)
	{
		internal readonly GenericDefine parameter = parameter;
		internal readonly TypeDefine trait = trait;
	}
	internal Requirement[]? requirements;
	internal static readonly System.Collections.Generic.List<FuncDefine> withRequirements = new();

	internal bool fitsSpecialization(UsedGenerics? specialization)
	{
		if (this.requirements == null || specialization == null) return true;
		foreach (var requirement in this.requirements)
		{
			if (requirement.parameter.index >= specialization.arguments.Length) continue;
			if (!GenericDefine.fitsTrait(specialization.arguments[requirement.parameter.index], requirement.trait)) return false;
		}
		return true;
	}

	// A call of a function with requirements: the type arguments of the receiver must fit.
	internal void validateRequirements(TypeName? receiverType, Token token)
	{
		if (this.requirements == null) return;
		var arguments = receiverType?.usedGenerics?.arguments ?? receiverType?.genericArgs;
		foreach (var requirement in this.requirements)
		{
			var parameter = requirement.parameter;
			var traitName = requirement.trait.nameToken.toText();
			if (arguments == null || parameter.index >= arguments.Length)
			{
				// Called on the type itself, from one of its own functions.
				if (parameter.getConstraint() == requirement.trait) continue;
				throw new Compiler.Error($"`{this.nameToken.toText()}` requires `{parameter.nameToken.toText()}` to be `{traitName}`. Call it from a function written in an `impl` with that requirement: {token.toError()}");
			}
			var previous = parameter.scopedConstraint;
			parameter.scopedConstraint = requirement.trait;
			try
			{
				parameter.validateArgument(arguments[parameter.index], this, token);
			}
			finally
			{
				parameter.scopedConstraint = previous;
			}
		}
	}

	internal bool hasInferredParameters()
	{
		if (this.parameters == null) return false;
		foreach (var parameter in this.parameters)
		{
			if (parameter.isInferred) return true;
		}
		return false;
	}

	// The arguments of a call with the type arguments it leaves out: the type of the argument after each one,
	// without its marks. Null when the count does not fit.
	internal Node[]? expandArguments(Node[]? arguments)
	{
		if (this.parameters == null) return null;
		var inferredCount = 0;
		foreach (var parameter in this.parameters)
		{
			if (parameter.isInferred) ++inferredCount;
		}
		var given = arguments == null ? 0 : arguments.Length;
		var fixedCount = this.getFixedParameterCount();
		if (this.hasVarArgs() ? given < fixedCount - inferredCount : given != fixedCount - inferredCount) return null;

		var expanded = new Node[given + inferredCount];
		var next = 0;
		for (int i = 0; i < expanded.Length; ++i)
		{
			if (i < fixedCount && this.parameters[i].isInferred)
			{
				var type = arguments![next].getTypeName();
				if (type == null || arguments[next].isTypeName()) return null;
				expanded[i] = new TypeName(type.token, type.genericArgs, null, null, null)
				{
					define = type.define,
					typeDefine = type.typeDefine,
					usedGenerics = type.usedGenerics
				};
				continue;
			}
			expanded[i] = arguments![next];
			++next;
		}
		return expanded;
	}

	public bool hasMatchingParameters(Call call)
	{
		if (!this.hasInferredParameters()) return this.hasMatchingGivenParameters(call);
		if (call.hasExpandedArguments) return call.funcDefine == this && this.hasMatchingGivenParameters(call);

		var given = call.arguments;
		var expanded = this.expandArguments(given);
		if (expanded == null)
		{
			// The type written where the function takes it from the argument.
			if (given != null && given.Length == this.getFixedParameterCount())
			{
				for (int i = 0; i < given.Length; ++i)
				{
					if (!this.parameters![i].isInferred || !given[i].isTypeName()) continue;
					call.pointerKindError = $"`{this.nameToken.toText()}` takes `{this.parameters[i].nameToken.toText()}` from its argument `{this.parameters[i + 1].nameToken.toText()}`, so the type is not written at the call";
					break;
				}
			}
			return false;
		}
		call.arguments = expanded;
		var isMatch = this.hasMatchingGivenParameters(call);
		call.arguments = given;
		return isMatch;
	}

	private bool hasMatchingGivenParameters(Call call)
	{
		//Console.WriteLine($"> MATCHING: {call.openToken.toError()}");

		if (this.parameters == null && call.arguments != null) return false;
		if (this.parameters != null && call.arguments == null) return false;

		if (this.parameters == null && call.arguments == null) return true; // Match!

		if (this.parameters != null && call.arguments != null)
		{
			var fixedCount = this.getFixedParameterCount();
			if (this.hasVarArgs())
			{
				if (call.arguments.Length < fixedCount) return false;

				// Variadic arguments are untyped; they only need to be values.
				for (int i = fixedCount; i < call.arguments.Length; ++i)
				{
					if (call.arguments[i].isTypeName() || call.arguments[i].getTypeDefine() == null) return false;
				}
			}
			else if (fixedCount != call.arguments.Length) return false;

			var genericContextTypeName = call.getGenericContextTypeName();
			var slots = new System.Collections.Generic.List<Generic>();
			
			for (int i = 0; i < fixedCount; ++i)
			{
				var parameter = this.parameters[i];
				if (!parameter.isSpecializationParameter) continue;
				
				var argument = call.arguments[i];
				if (parameter.isTypeParameter && !argument.isTypeName()) return false;
				
				slots.Add(new Generic(argument) { typeName = parameter.isTypeParameter ? argument.getTypeName() : null });
			}
			
			var functionBindings = slots.Count == 0 ? null : new UsedGenerics(slots.ToArray());

			for (int i = 0; i < fixedCount; ++i)
			{
				var param = this.parameters[i];
				if (param.isTypeParameter) continue;
				
				var paramTypeName = param.getTypeName()?.substituteGenerics(genericContextTypeName)?.substituteGenerics(this, functionBindings);
				var paramTypeDef = paramTypeName?.getTypeDefine()?.getTypeDefine(); // HACK TODO: Make `getActualTypeDefine()` to find aliased type.
				if (paramTypeDef == null) throw new Compiler.Error("Parameter TypeDefine is null.");

				// NOTE: Special Exception - We ALWAYS match Void parameters to ANY argument.
				if (paramTypeDef == Compiler.cType_Void) continue;

				var arg = call.arguments[i];

				// A `Bool` and a number do not match one another.
				var boolError = BoolRules.findConversionError(paramTypeName, arg);
				if (boolError != null)
				{
					call.pointerKindError = boolError;
					return false;
				}

				if (DecimalLiteral.overflowsNum(arg, paramTypeName) || IntegerLiteral.overflowsInteger(arg, paramTypeName)) return false;
				if (DecimalLiteral.losesDecimalPrecision(arg, paramTypeName)) return false;
				
				var argTypeDef = arg.getTypeDefine()!.getTypeDefine(); // HACK TODO: Make `getActualTypeDefine()` to find aliased type.
				if (argTypeDef == null) throw new Compiler.Error("Argument TypeDefine is null.");

				var isNilArg = arg is Literal argLit && argLit.token.kind == Token.Kind.NoneLiteral;
				// A fresh text may be lent: a temporary owns it until the call returns.
				var isLentText = BinaryOperator.isPlainText(paramTypeName) &&
					(BinaryOperator.isFreshText(arg) || (!this.hasAttribute<AutoInitAttribute>() && AutoInit.exists(paramTypeName, arg)));
				if (param.isIndirectRef(paramTypeName) && !(isNilArg && paramTypeName != null && paramTypeName.hasQuestionMark()) && !arg.hasMemoryAddress() && !isLentText)
				{
					if (argTypeDef.isSameOrDerivedFrom(paramTypeDef)) call.temporaryArgumentParameter = param;
					return false;
				}

				// The argument converts when a conversion to the parameter's type is in view.
				if (!this.hasAttribute<AutoInitAttribute>() && AutoInit.exists(paramTypeName, arg)) continue;

				var kindError = TypeName.findPointerKindError(paramTypeName, arg);
				if (kindError != null)
				{
					call.pointerKindError = kindError;
					return false;
				}

				// Special exception: numeric types can match one another.
				if (paramTypeDef.isNumeric && argTypeDef.isNumeric)
				{
					var argumentType = arg.getTypeName();
					if (argumentType != null && paramTypeName != null &&
						(param.isIndirectRef(paramTypeName) || argumentType.hasPointerMarks() || paramTypeName.hasPointerMarks()))
					{
						if (paramTypeDef != argTypeDef) return false;
						
						var argumentDepth = argumentType.getPointerDepth(DefineContext.Member, 0);
						var parameterDepth = paramTypeName.getPointerDepth(DefineContext.Member, 0);
						if (argumentDepth != parameterDepth &&
							!(paramTypeName.hasPointerMarks() &&
								!param.isIndirectRef(paramTypeName) &&
								parameterDepth == argumentDepth + 1 &&
								arg.hasMemoryAddress()))
							return false;
					}
					if (!argTypeDef.hasAttribute<AutoCastAttribute>()) continue;
				}
				
				if ((paramTypeDef is GenericDefine && argTypeDef.isNumeric) ||
					(argTypeDef is GenericDefine && paramTypeDef.isNumeric)) continue;

				var argTypeName = argTypeDef.getTypeName();

				// A `Text` is passed to a C string parameter as its characters. Nothing converts to a `Text` implicitly.
				if (argTypeDef == Compiler.ezType_Text?.getTypeDefine() && arg.getTypeName()?.hasPointerMarks() != true &&
					paramTypeDef == Compiler.cType_Char && paramTypeName!.pointerTokens is { Length: 1 }) continue;

				// Special Exception: We allow `nil` to be passed to any nilable parameter.
				if (paramTypeName!.isNilable() && argTypeName!.isNilable()) continue;

				// Otherwise.. check if types match (including base-type inheritance)!
				if (!param.isIndirectRef(paramTypeName) && AutoCastAttribute.allows(arg.getTypeName(), paramTypeName)) continue;
				if (!argTypeDef.isSameOrDerivedFrom(paramTypeDef)) return false;
			}
		}

		return true; // Match!
	}

	// How closely the numeric arguments of `call` fit: 2 when each has exactly its parameter's type, 1 when each
	// has a type of the same layout, 0 otherwise. Constructors with numeric overloads are told apart by it.
	internal int numericFit(Call call)
	{
		var fit = 2;
		if (this.parameters == null || call.arguments == null) return fit;
		if (this.hasInferredParameters() && !call.hasExpandedArguments) return fit;
		for (int i = 0; i < this.parameters.Length && i < call.arguments.Length; ++i)
		{
			var parameter = this.parameters[i];
			if (parameter.isTypeParameter || parameter.isSpecializationParameter) continue;
			var parameterAlias = parameter.getTypeName()?.getTypeDefine();
			var argumentAlias = call.arguments[i].getTypeDefine();
			var parameterDefine = parameterAlias?.getTypeDefine() ?? parameterAlias;
			var argumentDefine = argumentAlias?.getTypeDefine() ?? argumentAlias;
			if (parameterDefine == null || argumentDefine == null || !parameterDefine.isNumeric || !argumentDefine.isNumeric) continue;
			// A value given where a pointer is expected is the loosest fit.
			var parameterIsPointer = parameter.getTypeName()!.hasPointerMarks();
			var argumentIsPointer = call.arguments[i].getTypeName()?.hasPointerMarks() == true;
			if (parameterIsPointer != argumentIsPointer) return 0;
			if (parameterAlias == argumentAlias) continue;
			if (parameterDefine == argumentDefine)
			{
				if (fit > 1) fit = 1;
				continue;
			}
			return 0;
		}
		return fit;
	}
}
