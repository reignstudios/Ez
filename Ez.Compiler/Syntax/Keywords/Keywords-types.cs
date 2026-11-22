namespace Ez;

public class GenericDefine : TypeDefine
{
	public int index;

	public GenericDefine(
		Module? ownModule,
		TypeDefine ownTypeDefine,
		CodeScope? ownScope,
		TypeName name,
		int index
	) : base(
		ownModule,
		ownTypeDefine,
		ownScope,
		Token.StructKeyword,
		null,
		name,
		null,
		null
	)
	{
		this.index = index;
	}
}

public class TypeDefine : KeyDefine
{
	public TypeName name;
	public GenericDefine[]? genericDefines;
	public UsedGenerics[]? usedGenerics;
	protected Node? baseTypeNode;
	protected TypeName? baseTypeName;
	protected TypeDefine? baseTypeDefine;
	private TypeDefine? aliasTypeDefine;

	public bool isNumeric;

	internal FuncDefine? freeFuncDefine;
	internal FuncDefine? copyFuncDefine;
	internal bool usesMemberTake;
	internal CopyAction[]? genericCopyActions;
	internal TakeAction[]? genericTakeActions;
	private bool isCheckingCopyMembers;
	private bool isCheckingRecursion;
	private bool isVerifiedAcyclic;
	//internal FuncDefine? dropFuncDefine;

	internal static readonly Token _free_NameToken = Token.Name("_free");
	internal static readonly Token _copy_NameToken = Token.Name("_copy");
	internal static readonly Token _clone_NameToken = Token.Name("_clone");
	internal static readonly Token _drop_NameToken = Token.Name("_drop");

	internal static readonly Token entityIndex_NameToken = Token.Name("entityIndex");
	internal static readonly Token entityArray_NameToken = Token.Name("entityArray");
	internal static readonly Token entityCount_NameToken = Token.Name("entityCount");

	public TypeDefine(
		Module? ownModule,
		KeyDefine? ownDefine,
		CodeScope? ownScope,
		Token keyToken,
		Token? meToken,
		TypeName name,
		Node? baseTypeNode,
		Attribute[]? attributes
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		keyToken,
		meToken,
		name.token,
		attributes
	) {
		this.name = name;
		this.name.define = this;
		this.name.typeDefine = this;
		this.baseTypeNode = baseTypeNode;

		// Setup generic parameter defines if declared on type name (e.g. `object Box<T>`).
		if (this is not GenericDefine && name.genericArgs != null && name.genericArgs.Length > 0)
		{
			this.genericDefines = new GenericDefine[name.genericArgs.Length];
			for (int i = 0; i < name.genericArgs.Length; ++i)
			{
				if (name.genericArgs[i].typeNode is not TypeName paramTypeName ||
					paramTypeName.genericArgs != null ||
					paramTypeName.typeMarks != null)
				{
					throw new Compiler.Error($"Invalid generic parameter on type definition: {this.nameToken.toError()}");
				}

				var genericDef = new GenericDefine(ownModule, this, ownScope, paramTypeName, i);
				this.genericDefines[i] = genericDef;
				name.genericArgs[i].typeName = paramTypeName;
			}
		}

		//// Assign base type token.
		//this.baseNode = baseNode;

		// Flag as numeric if marked.
		if (this.hasAttribute<NumericAttribute>())
		{
			this.isNumeric = true;
		}

		// Add `entity` types to global static list for `all` statements.
		if (keyToken.kind == Token.Kind.EntityKeyword)
		{
			Compiler.addEntityDefine(this);
		}
	}

	public override void injectPreResolve(Module? ownModule, CodeScope? ownScope, Node? context)
	{
		if (this.keyToken.kind == Token.Kind.ObjectKeyword || this.keyToken.kind == Token.Kind.EntityKeyword)
		{
			this.injectFreeFuncDefs();
		}

		if (this.keyToken.kind == Token.Kind.EntityKeyword)
		{
			this.injectEntityVars();
		}

		base.injectPreResolve(ownModule, ownScope, context);
	}

	public override void injectPostResolve(Module? ownModule, CodeScope? ownScope, Node? context)
	{
		this.validateBaseHierarchy();
		this.validateTypeRecursion();

		if (this.keyToken.kind == Token.Kind.ObjectKeyword || this.keyToken.kind == Token.Kind.EntityKeyword)
		{
			this.injectFreeFuncCode();
		}

		if (this.needsCopyFunc())
		{
			this.injectCopyFuncDefAndCode();
		}

		if (this.keyToken.kind == Token.Kind.EntityKeyword)
		{
			this.injectEntityAspectVars();
		}

		base.injectPostResolve(ownModule, ownScope, context);
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		if (this.baseTypeNode != null)
		{
			var baseResolveScope = (this.definition is CodeScope selfTypeScope) ? selfTypeScope : ownScope;
			this.baseTypeNode.resolveStructure(ownModule, baseResolveScope, null);
			this.baseTypeName = this.baseTypeNode.getTypeName();
			this.baseTypeDefine = this.baseTypeName!.getTypeDefine();

			var baseActualType = this.baseTypeDefine?.getTypeDefine();
			if (baseActualType != null &&
				(this.keyToken.kind == Token.Kind.AspectKeyword) != (baseActualType.keyToken.kind == Token.Kind.AspectKeyword))
			{
				throw new Compiler.Error($"`aspect` types cannot inherit from or serve as base for non-`aspect` types: {this.nameToken.toError()}");
			}

			this.validateBaseHierarchy();
		}

		this.definition?.resolveStructure(ownModule, ownScope);

		// Handle type aliases.
		if (this.definition is Assignment assignDef)
		{
			var targetTypeDef = assignDef.node.getTypeDefine();
			if (targetTypeDef == null) throw new Compiler.Error($"Failed to resolve type alias: Assignment is not a TypeDefine {this.nameToken.toText()}");
			if (targetTypeDef == this) throw new Compiler.Error($"Cyclic type alias definition detected on `{this.nameToken.toText()}`: {this.nameToken.toError()}");
			this.aliasTypeDefine = targetTypeDef;
		}
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		if (this.baseTypeNode != null)
		{
			var baseResolveScope = (this.definition is CodeScope selfTypeScope) ? selfTypeScope : ownScope;
			this.baseTypeNode.resolveStatements(ownModule, baseResolveScope, null, caller);
		}

		this.definition?.resolveStatements(ownModule, ownScope);
	}

	// ---

	private void injectFreeFuncDefs()
	{
		if (this.ownModule == null) return; // TODO: Throw error?
		if (this.definition is not CodeScope codeDef) return; // TODO: Throw error?

		// Inject `free` and `drop` destructor functions.
		freeFuncDefine = new FuncDefine(
			this.ownModule,
			this,
			codeDef,
			Token.FuncKeyword,
			Token.MeKeyword,
			_free_NameToken,
			null,
			null,
			null
		);

		var _free_CodeScope = new CodeScope();
		freeFuncDefine.setDefinition(_free_CodeScope);

		codeDef.addNode(freeFuncDefine);

		//System.Console.WriteLine($"!!!! --------->>> {this.nameToken.toText()}");
	}

	private void injectFreeFuncCode()
	{
		if (this.ownModule == null) return; // TODO: Throw error?
		if (this.definition is not CodeScope) return; // TODO: Throw error?

		if (this.freeFuncDefine == null) return;
		if (this.freeFuncDefine.definition is not CodeScope funcCodeDef) return;

		// Walk this type and any base types to add destructor calls for each owned heap member.
		TypeDefine? currentType = this;
		while (currentType != null)
		{
			if (currentType.definition is CodeScope currentCodeDef && currentCodeDef.varDefines != null)
			{
				foreach (var varDef in currentCodeDef.varDefines)
				{
					if (!varDef.isMember()) continue; // Skip globals.

					if (varDef.isUnowned())
					{
						continue; // TODO: Deref unowned members.
					}

					if (varDef.isAspect())
					{
						continue; // TODO: Handle Aspect items removal.
					}

					var varTypeName = varDef.getTypeName();
					if (varTypeName != null && varTypeName.hasPointerMarks())
					{
						continue; // Skip raw C pointer buffers (e.g. `Light*`).
					}

					var varTypeDef = varDef.getTypeDefine();
					if (varTypeDef == null) continue;

					if (varTypeDef.isHeapType())
					{
						// Ez: `me.member._free()`
						var memberFreeCall = new Call(
							new DotOperator(
								Token.DotOperator,
								new DotOperator(
									Token.DotOperator,
									new Name(Token.MeKeyword),
									new Name(varDef.nameToken)
								),
								new Name(_free_NameToken)
							),
							Token.OpenParameter,
							Token.CloseParameter
						);

						if (!varDef.isOptional())
						{
							// Ez: `<memberFreeCall>`
							funcCodeDef.addNode(memberFreeCall);
						}
						else
						{
							// Ez: `if me.member != nil { <memberFreeCall> }`
							var memberFreeIfAction = new IfAction(
								this.ownModule,
								this.freeFuncDefine,
								funcCodeDef,
								Token.IfKeyword,
								new BinaryOperator(
									Token.NotEqualOperator,
									new DotOperator(
										Token.DotOperator,
										new Name(Token.MeKeyword),
										new Name(varDef.nameToken)
									),
									new Literal(Token.NoneLiteral)
								),
								new LocalScope() {
									openToken = Token.OpenBrace,
									closeToken = Token.CloseBrace,
									nodes = new Node[] { memberFreeCall }
								}
							);

							funcCodeDef.addNode(memberFreeIfAction);
						}
					}
				}
			}

			currentType = currentType.getBaseDefine();
		}

		// At the end of function call allocator free.
		// Ez: `C.Lib.free(me)`
		funcCodeDef.addNode(
			new Call(
				new DotOperator(
					Token.DotOperator,
					new DotOperator(
						Token.DotOperator,
						new TypeName(Token.C, null, null),
						new TypeName(Token.C_Lib, null, null)
					),
					new Name(Token.C_Lib_free)
				),
				Token.OpenParameter,
				Token.CloseParameter,
				new Node[] { new Name(Token.MeKeyword) }
			)
		);
	}

	public TypeName makeSelfTypeName()
	{
		Generic[]? genericArgs = null;
		if (this.genericDefines != null)
		{
			genericArgs = new Generic[this.genericDefines.Length];
			for (int i = 0; i < this.genericDefines.Length; ++i)
			{
				var genParamName = new TypeName(this.genericDefines[i].nameToken, null, null);
				genericArgs[i] = new Generic(genParamName);
			}
		}

		return new TypeName(this.nameToken, genericArgs, null);
	}

	public bool hasOwnedCopyMembers()
	{
		if (this.isCheckingCopyMembers) return false;
		this.isCheckingCopyMembers = true;

		try
		{
			TypeDefine? currentType = this;
			while (currentType != null)
			{
				if (currentType.definition is CodeScope currentCodeDef && currentCodeDef.varDefines != null)
				{
					foreach (var varDef in currentCodeDef.varDefines)
					{
						if (!varDef.isMember() || !varDef.isVar()) continue;
						if (varDef.isUnowned()) continue;

						var varTypeName = varDef.getTypeName();
						if (varTypeName == null || varTypeName.hasPointerMarks()) continue;

						var varTypeDef = varDef.getTypeDefine();
						if (varTypeDef == null) continue;

						var actualVarTypeDef = varTypeDef.getTypeDefine() ?? varTypeDef;
						if (actualVarTypeDef is GenericDefine) return true;
						if (actualVarTypeDef.keyToken.kind == Token.Kind.ObjectKeyword &&
							actualVarTypeDef.definition is CodeScope &&
							!actualVarTypeDef.hasAttribute<ExternAttribute>())
						{
							return true;
						}
						if (actualVarTypeDef.keyToken.kind == Token.Kind.StructKeyword &&
							actualVarTypeDef != this &&
							actualVarTypeDef.hasOwnedCopyMembers())
						{
							return true;
						}
					}
				}

				currentType = currentType.getBaseDefine();
			}

			return false;
		}
		finally
		{
			this.isCheckingCopyMembers = false;
		}
	}

	public void validateBaseHierarchy()
	{
		var slow = this.getBaseDefine();
		var fast = slow?.getBaseDefine();
		while (slow != null)
		{
			if (slow == this || slow == fast)
			{
				throw new Compiler.Error($"Cyclic base type inheritance detected on `{this.nameToken.toText()}`: {this.nameToken.toError()}");
			}
			slow = slow.getBaseDefine();
			fast = fast?.getBaseDefine()?.getBaseDefine();
		}
	}

	public void validateTypeRecursion(TypeName? instantiatedSelfTypeName = null)
	{
		if (this is GenericDefine || this.isAlias() || this.isEnum() || this.hasAttribute<ExternAttribute>())
		{
			return;
		}

		this.validateTypeRecursionStep(this, instantiatedSelfTypeName, null, 0);
	}

	private void validateTypeRecursionStep(
		TypeDefine currentTypeDef,
		TypeName? currentContextTypeName,
		VarDefine? viaField,
		int depth
	)
	{
		var actualTypeDef = currentTypeDef.getTypeDefine() ?? currentTypeDef;
		if (actualTypeDef is GenericDefine ||
			actualTypeDef.isAlias() ||
			actualTypeDef.isEnum() ||
			actualTypeDef.hasAttribute<ExternAttribute>() ||
			actualTypeDef.definition is not CodeScope)
		{
			return;
		}

		actualTypeDef.validateBaseHierarchy();

		var isConcreteGenericInstance = currentContextTypeName != null &&
			currentContextTypeName.genericArgs != null &&
			currentContextTypeName.genericArgs.Length > 0 &&
			currentContextTypeName.hasConcreteGenericArgs();

		if (actualTypeDef.isCheckingRecursion || depth > 64)
		{
			var fieldInfo = (viaField != null)
				? $" via field `me.{viaField.nameToken.toText()}` ({viaField.nameToken.toError()})"
				: $" ({this.nameToken.toError()})";
			throw new Compiler.Error($"Infinite type recursion detected in `{this.nameToken.toText()}`{fieldInfo}: recursive type cycles must be broken with `?`, `!`, or `*`");
		}

		if (!isConcreteGenericInstance && actualTypeDef.isVerifiedAcyclic)
		{
			return;
		}

		if (!isConcreteGenericInstance)
		{
			actualTypeDef.isCheckingRecursion = true;
		}

		var allFieldsResolved = true;
		try
		{
			var hierarchyType = actualTypeDef;
			var hierarchyContext = currentContextTypeName;
			while (hierarchyType != null)
			{
				if (hierarchyType.definition is CodeScope currentCodeDef && currentCodeDef.varDefines != null)
				{
					foreach (var varDef in currentCodeDef.varDefines)
					{
						if (!varDef.isMember() || varDef.isCompilerGenerated) continue;
						if (varDef.isRef()) continue;

						var fieldTypeName = varDef.getTypeName();
						if (fieldTypeName == null)
						{
							allFieldsResolved = false;
							continue;
						}

						if (hierarchyContext != null &&
							hierarchyContext.genericArgs != null &&
							hierarchyContext.genericArgs.Length > 0)
						{
							fieldTypeName = fieldTypeName.substituteGenerics(hierarchyContext);
						}

						if (fieldTypeName.hasPointerMarks()) continue;

						var fieldTypeDef = fieldTypeName.getTypeDefine();
						if (fieldTypeDef == null)
						{
							allFieldsResolved = false;
							continue;
						}

						var actualFieldTypeDef = fieldTypeDef.getTypeDefine() ?? fieldTypeDef;
						if (actualFieldTypeDef is GenericDefine) continue;

						if (actualFieldTypeDef.isHeapType() &&
							(fieldTypeName.hasQuestionMark() || fieldTypeName.isUnowned()))
						{
							continue;
						}

						switch (actualFieldTypeDef.keyToken.kind)
						{
							case Token.Kind.StructKeyword:
							case Token.Kind.UnionKeyword:
							case Token.Kind.PieceKeyword:
							case Token.Kind.TupleKeyword:
							case Token.Kind.ObjectKeyword:
								this.validateTypeRecursionStep(
									actualFieldTypeDef,
									fieldTypeName,
									varDef,
									depth + 1
								);
								break;
						}
					}
				}

				var baseTypeName = hierarchyType.getBaseTypeName();
				if (baseTypeName != null &&
					hierarchyContext != null &&
					hierarchyContext.genericArgs != null &&
					hierarchyContext.genericArgs.Length > 0)
				{
					hierarchyContext = baseTypeName.substituteGenerics(hierarchyContext);
				}
				else
				{
					hierarchyContext = baseTypeName;
				}

				hierarchyType = hierarchyType.getBaseDefine();
			}

			if (!isConcreteGenericInstance && allFieldsResolved)
			{
				actualTypeDef.isVerifiedAcyclic = true;
			}
		}
		finally
		{
			if (!isConcreteGenericInstance)
			{
				actualTypeDef.isCheckingRecursion = false;
			}
		}
	}

	private bool needsCopyFunc()
	{
		if (this is GenericDefine) return false;
		if (this.hasAttribute<ExternAttribute>()) return false;
		if (this.definition is not CodeScope) return false;

		if (this.keyToken.kind == Token.Kind.ObjectKeyword) return true;
		if (this.keyToken.kind == Token.Kind.StructKeyword) return this.hasOwnedCopyMembers();

		return false;
	}

	private void injectCopyFuncDefAndCode()
	{
		if (this.ownModule == null) return;
		if (this.definition is not CodeScope codeDef) return;

		var isObject = (this.keyToken.kind == Token.Kind.ObjectKeyword);
		Token? returnKeyToken = isObject ? Token.OutKeyword : null;
		var returnDefine = new ReturnDefine(
			this.ownModule,
			this,
			codeDef,
			returnKeyToken,
			_copy_NameToken,
			this.makeSelfTypeName()
		);

		this.copyFuncDefine = new FuncDefine(
			this.ownModule,
			this,
			codeDef,
			Token.FuncKeyword,
			Token.MeKeyword,
			_copy_NameToken,
			null,
			returnDefine,
			null
		);

		var funcCodeDef = new CodeScope();
		this.copyFuncDefine.setDefinition(funcCodeDef);
		codeDef.addNode(this.copyFuncDefine);

		if (isObject)
		{
			// Ez: `if me == nil { return nil }`
			funcCodeDef.addNode(
				new IfAction(
					this.ownModule,
					this.copyFuncDefine,
					funcCodeDef,
					Token.IfKeyword,
					new BinaryOperator(
						Token.IsEqualOperator,
						new Name(Token.MeKeyword),
						new Literal(Token.NoneLiteral)
					),
					new LocalScope()
					{
						openToken = Token.OpenBrace,
						closeToken = Token.CloseBrace,
						nodes = new Node[]
						{
							new ReturnAction(
								this.ownModule,
								this.copyFuncDefine,
								funcCodeDef,
								Token.ReturnKeyword,
								new Literal(Token.NoneLiteral)
							)
						}
					}
				)
			);

			// Ez: `out _clone SelfType = C.Lib.malloc(C.Lib.sizeof(SelfType))`
			var cloneVarDef = new VarDefine(
				this.ownModule,
				this.copyFuncDefine,
				funcCodeDef,
				Token.OutKeyword,
				null,
				_clone_NameToken,
				this.makeSelfTypeName(),
				null,
				new Assignment(
					Token.EqualOperator,
					new Call(
						new DotOperator(
							Token.DotOperator,
							new DotOperator(
								Token.DotOperator,
								new TypeName(Token.C, null, null),
								new TypeName(Token.C_Lib, null, null)
							),
							new Name(Token.C_Lib_malloc)
						),
						Token.OpenParameter,
						Token.CloseParameter,
						new Node[]
						{
							new Call(
								new DotOperator(
									Token.DotOperator,
									new DotOperator(
										Token.DotOperator,
										new TypeName(Token.C, null, null),
										new TypeName(Token.C_Lib, null, null)
									),
									new Name(Token.C_sizeof)
								),
								Token.OpenParameter,
								Token.CloseParameter,
								new Node[] { this.makeSelfTypeName() }
							)
						}
					)
				)
			)
			{
				isCompilerGenerated = true
			};

			funcCodeDef.addNode(cloneVarDef);
		}
		else
		{
			// Ez: `var _clone SelfType`
			var cloneVarDef = new VarDefine(
				this.ownModule,
				this.copyFuncDefine,
				funcCodeDef,
				Token.VarKeyword,
				null,
				_clone_NameToken,
				this.makeSelfTypeName(),
				null,
				null
			)
			{
				isCompilerGenerated = true
			};

			funcCodeDef.addNode(cloneVarDef);
		}

		// Copy members from this type and any base types.
		TypeDefine? currentType = this;
		while (currentType != null)
		{
			if (currentType.definition is CodeScope currentCodeDef && currentCodeDef.varDefines != null)
			{
				foreach (var varDef in currentCodeDef.varDefines)
				{
					if (!varDef.isMember()) continue;

					var varTypeName = varDef.getTypeName();
					if (varTypeName == null) continue;

					Node memberSourceExpr = new DotOperator(
						Token.DotOperator,
						new Name(Token.MeKeyword),
						new Name(varDef.nameToken)
					);

					var shouldDeepCopy = varDef.isVar() &&
						!varDef.isUnowned() &&
						!varTypeName.hasPointerMarks();

					if (shouldDeepCopy)
					{
						memberSourceExpr = new CopyAction(
							this.ownModule,
							this.copyFuncDefine,
							funcCodeDef,
							Token.CopyKeyword,
							memberSourceExpr,
							true
						);
					}

					funcCodeDef.addNode(
						new BinaryOperator(
							Token.EqualOperator,
							new DotOperator(
								Token.DotOperator,
								new Name(_clone_NameToken),
								new Name(varDef.nameToken)
							),
							memberSourceExpr
						)
					);
				}
			}

			currentType = currentType.getBaseDefine();
		}

		// Ez: `return _clone`
		funcCodeDef.addNode(
			new ReturnAction(
				this.ownModule,
				this.copyFuncDefine,
				funcCodeDef,
				Token.ReturnKeyword,
				new Name(_clone_NameToken)
			)
		);

		this.copyFuncDefine.resolveStructure(this.ownModule, codeDef, null);
	}

	// ---

	private void injectEntityVars()
	{
		if (this.ownModule == null) return; // TODO: Throw error?
		if (this.definition is not CodeScope codeDef) return; // TODO: Throw error?

		// TODO: Use `Compiler.literalType_Size` once it's available.
		var sizeTypeNameToken = Compiler.literalType_Int!.nameToken;
		var indexTypeNameToken = Compiler.literalType_Int!.nameToken;

		// Inject `entityIndex` as member variable.
		codeDef.injectVarDefine(entityIndex_NameToken, indexTypeNameToken, null, this.ownModule, this, false);

		// Inject `global` ECS backing arrays (`entityArray` and `entityCount`).
		var ptrMarks = new TypeMarks(null, [new TypeMark(Token.MultiplyOperator, null)]);
		var entityArrayVar = codeDef.injectVarDefine(entityArray_NameToken, this.nameToken, ptrMarks, this.ownModule, this, true);
		entityArrayVar.isCompilerGenerated = true;
		var entityCountVar = codeDef.injectVarDefine(entityCount_NameToken, sizeTypeNameToken, null, this.ownModule, this, true);
		entityCountVar.isCompilerGenerated = true;
	}

	private void injectEntityAspectVars()
	{
		if (this.ownModule == null) return; // TODO: Throw error?
		if (this.definition is not CodeScope codeDef || codeDef.varDefines == null) return; // TODO: Throw error?

		// Inject a "global list" reference for every `aspect` member.
		// This list is where the actual `aspect` instance will be allocated.
		foreach (var varDef in codeDef.varDefines)
		{
			var varTypeDef = varDef.getTypeDefine();
			if (varTypeDef == null) continue;
			if (varTypeDef.keyToken.kind == Token.Kind.AspectKeyword)
			{
				//var ptrToken = new Token(nameToken.source, Token.Kind.MultiplyOperator);
				//var typeMarks = new TypeMark[] { new TypeMark(ptrToken, null) };

				var aspectsVarName = Token.Name(varDef.getAspectsName());
				var aspectsVarDef = codeDef.injectVarDefine(aspectsVarName, varTypeDef.nameToken, null, this.ownModule, this, true);
				aspectsVarDef.isCompilerGenerated = true;
				aspectsVarDef.resolveStructure(this.ownModule, codeDef, null);
			}
		}
	}

	// ---

	public override TypeName? getTypeName() { return (this.aliasTypeDefine != null) ? this.aliasTypeDefine.getTypeName() : this.name; }
	public override TypeDefine? getTypeDefine() { return (this.aliasTypeDefine != null) ? this.aliasTypeDefine.getTypeDefine() : this; }
	public TypeName? getBaseTypeName() { return this.baseTypeName; }
	public TypeDefine? getBaseDefine() { return this.baseTypeDefine?.getTypeDefine(); }

	public int getBaseDepth(TypeDefine? ancestor)
	{
		if (ancestor == null) return -1;

		var target = ancestor.getTypeDefine() ?? ancestor;
		var current = this.getTypeDefine() ?? this;
		var depth = 0;

		while (current != null)
		{
			if (current == target) return depth;
			current = current.getBaseDefine();
			depth++;
		}

		return -1;
	}

	public bool isDerivedFrom(TypeDefine? ancestor) { return this.getBaseDepth(ancestor) > 0; }
	public bool isSameOrDerivedFrom(TypeDefine? ancestor) { return this.getBaseDepth(ancestor) >= 0; }
	
	// ---

	public bool isGeneric() { return (this.genericDefines != null && this.genericDefines.Length > 0); }
	public bool isAlias() { return this.definition is Assignment; }
	public bool isEnum() { return (this.keyToken.kind == Token.Kind.EnumKeyword); }
	public bool isAspect() { return (this.keyToken.kind == Token.Kind.AspectKeyword); }

	public UsedGenerics? findOrAddGenerics(TypeName typeName)
	{
		var usedGen = UsedGenerics.findOrAdd(ref this.usedGenerics, typeName);
		if (usedGen != null && this.definition is CodeScope codeScope)
		{
			this.validateBaseHierarchy();
			this.validateTypeRecursion();

			if (codeScope.varDefines != null)
			{
				foreach (var memberVar in codeScope.varDefines)
				{
					if (!memberVar.isMember()) continue;
					var subTypeName = memberVar.getTypeName()?.substituteGenerics(typeName);
					var subTypeDef = subTypeName?.getTypeDefine();
					if (subTypeName != null && subTypeDef != null)
					{
						subTypeName.validateTypeMarks();
						memberVar.validateResolvedType(subTypeName, subTypeDef);
					}
				}
			}

			this.validateTypeRecursion(typeName);

			if (codeScope.funcDefines != null)
			{
				foreach (var funcDef in codeScope.funcDefines)
				{
					if (funcDef.parameters != null)
					{
						foreach (var param in funcDef.parameters)
						{
							var subParamTypeName = param.getTypeName()?.substituteGenerics(typeName);
							var subParamTypeDef = subParamTypeName?.getTypeDefine();
							if (subParamTypeName != null && subParamTypeDef != null)
							{
								subParamTypeName.validateTypeMarks();
								param.validateResolvedType(subParamTypeName, subParamTypeDef);
							}
						}
					}

					if (funcDef.returnDefine != null)
					{
						var subRetTypeName = funcDef.returnDefine.getTypeName()?.substituteGenerics(typeName);
						var subRetTypeDef = subRetTypeName?.getTypeDefine();
						if (subRetTypeName != null && subRetTypeDef != null)
						{
							subRetTypeName.validateTypeMarks();
							funcDef.returnDefine.validateResolvedType(subRetTypeName, subRetTypeDef);
						}
					}
				}
			}

			if (this.genericCopyActions != null)
			{
				foreach (var copyAction in this.genericCopyActions)
				{
					this.validateGenericCopyAction(copyAction, typeName);
				}
			}

			if (this.genericTakeActions != null)
			{
				foreach (var takeAction in this.genericTakeActions)
				{
					this.validateGenericTakeAction(takeAction, typeName);
				}
			}
		}
		return usedGen;
	}

	internal void registerGenericCopyAction(CopyAction copyAction)
	{
		this.genericCopyActions = (this.genericCopyActions == null)
			? [copyAction]
			: this.genericCopyActions.Add(copyAction);

		if (this.usedGenerics != null)
		{
			foreach (var usedGen in this.usedGenerics)
			{
				var contextTypeName = this.makeInstantiatedTypeName(usedGen);
				this.validateGenericCopyAction(copyAction, contextTypeName);
			}
		}
	}

	internal void registerGenericTakeAction(TakeAction takeAction)
	{
		this.genericTakeActions = (this.genericTakeActions == null)
			? [takeAction]
			: this.genericTakeActions.Add(takeAction);

		if (this.usedGenerics != null)
		{
			foreach (var usedGen in this.usedGenerics)
			{
				var contextTypeName = this.makeInstantiatedTypeName(usedGen);
				this.validateGenericTakeAction(takeAction, contextTypeName);
			}
		}
	}

	private TypeName makeInstantiatedTypeName(UsedGenerics usedGen)
	{
		var args = new Generic[usedGen.typeNames.Length];
		for (int i = 0; i < usedGen.typeNames.Length; ++i)
		{
			args[i] = new Generic(usedGen.typeNames[i]) { typeName = usedGen.typeNames[i] };
		}

		return new TypeName(this.nameToken, args, null)
		{
			define = this,
			typeDefine = this,
			usedGenerics = usedGen
		};
	}

	private void validateGenericCopyAction(CopyAction copyAction, TypeName contextTypeName)
	{
		var subTypeName = copyAction.node.getTypeName()?.substituteGenerics(contextTypeName);
		var subTypeDef = subTypeName?.getTypeDefine();
		if (subTypeName != null && subTypeDef != null)
		{
			subTypeName.validateTypeMarks();
			CopyAction.validateTargetType(subTypeName, subTypeDef, copyAction.isMemberCopy, copyAction.keyToken);

			var actualSubTypeDef = subTypeDef.getTypeDefine() ?? subTypeDef;
			if (!subTypeName.isUnowned() &&
				!subTypeName.hasPointerMarks() &&
				actualSubTypeDef.copyFuncDefine != null)
			{
				this.ownModule?.addUsedFuncDefine(actualSubTypeDef.copyFuncDefine);
				if (actualSubTypeDef.copyFuncDefine.ownModule != this.ownModule)
				{
					actualSubTypeDef.copyFuncDefine.isUsedByOtherModules = true;
				}
			}
		}
	}

	private void validateGenericTakeAction(TakeAction takeAction, TypeName contextTypeName)
	{
		var subTypeName = takeAction.node.getTypeName()?.substituteGenerics(contextTypeName);
		var subTypeDef = subTypeName?.getTypeDefine();
		if (subTypeName != null && subTypeDef != null)
		{
			subTypeName.validateTypeMarks();
			TakeAction.validateFieldType(subTypeName, subTypeDef, takeAction.keyToken);

			var actualSubTypeDef = subTypeDef.getTypeDefine() ?? subTypeDef;
			if (actualSubTypeDef is not GenericDefine)
			{
				actualSubTypeDef.usesMemberTake = true;
				this.ownModule?.addUsedTypeDefine(actualSubTypeDef);
			}
		}
	}

	public bool isHeapType()
	{
		switch (this.keyToken.kind)
		{
			case Token.Kind.ObjectKeyword:
			case Token.Kind.EntityKeyword:
				return true;
		}

		return false;
	}

	// ---

	public override int getPointerDepth(DefineContext context, int depth)
	{
		return this.isPointer(context) ? depth + 1 : depth;
	}

	public bool isPointer(DefineContext context)
	{
		switch (context)
		{
			case DefineContext.Member:
				return this.isPointerWhenMember();

			case DefineContext.Function:
			case DefineContext.Parameter:
				return this.isPointerWhenPassed();
		}

		return false;
	}

	public bool isPointerWhenMember()
	{
		switch (this.keyToken.kind)
		{
			case Token.Kind.AspectKeyword:
			case Token.Kind.ObjectKeyword:
			case Token.Kind.EntityKeyword: return true;
		}

		return false;
	}

	public bool isPointerWhenPassed()
	{
		switch (this.keyToken.kind)
		{
			case Token.Kind.AspectKeyword:
			case Token.Kind.ObjectKeyword:
			case Token.Kind.EntityKeyword: return true;
		}

		return false;
	}
}