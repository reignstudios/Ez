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
	private TypeDefine? aliasTypeDefine;

	public bool isNumeric;

	internal FuncDefine? freeFuncDefine;
	//internal FuncDefine? dropFuncDefine;

	internal static readonly Token _free_NameToken = Token.Name("_free");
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
		Node? typeNode,
		Attribute[]? attributes
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		keyToken,
		meToken,
		name.token,
		typeNode,
		attributes
	) {
		//// Create a new TypeName associated with TypeDefine.
		//this.name = new TypeName(nameToken, null, null); // TODO: How to handle generics?
		this.name = name;
		this.name.define = this;
		this.name.typeDefine = this;
		//this.typeDefine = this;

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
		if (this.keyToken.kind == Token.Kind.ObjectKeyword || this.keyToken.kind == Token.Kind.EntityKeyword)
		{
			this.injectFreeFuncCode();
		}

		if (this.keyToken.kind == Token.Kind.EntityKeyword)
		{
			this.injectEntityAspectVars();
		}

		base.injectPostResolve(ownModule, ownScope, context);
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		if (this.typeNode != null)
		{
			var baseResolveScope = (this.definition is CodeScope selfTypeScope) ? selfTypeScope : ownScope;
			this.typeNode.resolveStructure(ownModule, baseResolveScope, null);
			this.typeName = this.typeNode.getTypeName();
			this.typeDefine = this.typeName!.getTypeDefine();

			var baseActualType = this.typeDefine?.getTypeDefine();
			if (baseActualType != null &&
				(this.keyToken.kind == Token.Kind.AspectKeyword) != (baseActualType.keyToken.kind == Token.Kind.AspectKeyword))
			{
				throw new Compiler.Error($"`aspect` types cannot inherit from or serve as base for non-`aspect` types: {this.nameToken.toError()}");
			}
		}

		this.definition?.resolveStructure(ownModule, ownScope);

		// Handle type aliases.
		if (this.definition is Assignment assignDef)
		{
			this.aliasTypeDefine = assignDef.node.getTypeDefine();
			if (this.aliasTypeDefine == null) throw new Compiler.Error($"Failed to resolve type alias: Assignment is not a TypeDefine {this.nameToken.toText()}");

			//throw new Compiler.Error($"----> {this.assignTypeDefine.nameToken.toText()}");
		}
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		if (this.typeNode != null)
		{
			var baseResolveScope = (this.definition is CodeScope selfTypeScope) ? selfTypeScope : ownScope;
			this.typeNode.resolveStatements(ownModule, baseResolveScope, null, caller);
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
			null, null, null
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

	//public override TypeName? getTypeName() { return this.name; }
	//public override TypeDefine? getTypeDefine() { return this; } // Override NamedDefine's function to get this Type directly!
	public override TypeName? getTypeName() { return (this.aliasTypeDefine != null) ? this.aliasTypeDefine.getTypeName() : this.name; }
	public override TypeDefine? getTypeDefine() { return (this.aliasTypeDefine != null) ? this.aliasTypeDefine.getTypeDefine() : this; }
	public TypeName? getBaseTypeName() { return this.typeName; }
	public TypeDefine? getBaseDefine() { return this.typeDefine?.getTypeDefine(); }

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
						VarDefine.validateBindingType(memberVar, subTypeName, subTypeDef);
					}
				}
			}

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
								Parameter.validateParameterType(param, subParamTypeName, subParamTypeDef);
							}
						}
					}

					var subRetTypeName = funcDef.getTypeName()?.substituteGenerics(typeName);
					var subRetTypeDef = subRetTypeName?.getTypeDefine();
					if (subRetTypeName != null && subRetTypeDef != null)
					{
						subRetTypeName.validateTypeMarks();
						FuncDefine.validateReturnType(funcDef, subRetTypeName, subRetTypeDef);
					}
				}
			}
		}
		return usedGen;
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