namespace Ez;

public class Name : Node
{
	internal void resolveGenericValue(Module? module, Scope? scope) => this.resolveDefine(module, scope, null, null);
	public Token token;
	public NamedDefine? define;
	internal bool isPrebound;
	internal Call? implicitInitializer;

	public Name(Token token) : base()
	{
		this.token = token;
		if (NameIndex.uses != null) NameIndex.noteUse(this); // `ez define` finds the name at a position.
	}

	public bool isMe => (this.token.kind == Token.Kind.MeKeyword);

	public bool isMember()
	{
		return (this.token.kind == Token.Kind.MeKeyword) || ((this is not TypeName) && (this.define is NamedDefine namedDefine && namedDefine.isMember()));
	}

	public bool isGlobal()
	{
		return (this.token.kind != Token.Kind.MeKeyword) && ((this is TypeName) || (this.define is NamedDefine namedDefine && namedDefine.isGlobal()));
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{ /* Do Nothing */ }

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		if (!this.isPrebound) this.resolveDefine(ownModule, ownScope, context, caller);
		if (context == null && ownScope != null && this is not TypeName)
			AccessAnalysis.validateRead(this.define, AccessAnalysis.userModule(ownModule, ownScope), this.token);
		this.addToUsedDefines(ownModule);
		ThreadAnalysis.recordName(this, ownScope);
		if (caller == null && this.define is FuncDefine { isInitializerDefine: false } referencedFunction)
		{
			TakeAction.recordFunctionEscape(referencedFunction);
			EffectAnalysis.recordFunctionEscape(referencedFunction);
		}
		if (context == null && caller == null && this.define is FuncDefine { isInitializerDefine: true } function)
		{
			this.implicitInitializer = new Call(this, Token.OpenParameter, Token.CloseParameter)
			{
				funcDefine = function,
				isImplicitInitializer = true
			};
			this.implicitInitializer.resolveStatements(ownModule, ownScope, null, null);
		}
	}

	protected void resolveDefine(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		// A member name has no scope of its own: the `.` that holds it has set where the lookup starts.
		if (ownScope == null)
		{
			this.resolveDefineIn(ownModule, ownScope, context, caller);
			return;
		}

		var saved = ExtensionAccess.enter(ownScope, context);
		try
		{
			this.resolveDefineIn(ownModule, ownScope, context, caller);
		}
		finally
		{
			ExtensionAccess.leave(saved);
		}
	}

	private void resolveDefineIn(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		var searchScope = (context == null) ? ownScope : context.findScope();
		if (searchScope == null) throw new Compiler.Error($"Failed to resolve define: No owning Scope - {this.token.toError()}");

		if (searchScope is EnumScope searchEnumScope)
		{
			if (this.token.kind != Token.Kind.LowerCaseWord)
			{
				throw new Compiler.Error($"Failed to resolve Name: Expected lower-case enum value token - {this.token.toError()}");
			}

			this.define = searchEnumScope.findNameDefine(this.token);
			if (this.define == null) throw new Compiler.Error($"Failed to resolve Name: Can't find enum name token - {this.token.toError()}");
		}
		else if (searchScope is CodeScope searchCodeScope)
		{
			switch (this.token.kind)
			{
				case Token.Kind.MeKeyword:
					this.define = searchCodeScope.findMeDefine();
					if (this.define == null) throw new Compiler.Error($"Failed to resolve Name: Can't find me token - {this.token.toError()}");
					break;

				case Token.Kind.LowerCaseWord:
				case Token.Kind.UpperCaseWord:
					if (context == null)
					{
						this.define = searchCodeScope.findNameDefine(this.token, true, caller);
						if (this.define == null && this.token.kind == Token.Kind.UpperCaseWord)
						{
							this.define = Compiler.findPackageModule(this.token);
						}
					}
					else
					{
						var contextName = context.findTail<Name>();
						// After a type, a name is a function of the type. After a value the type makes (`Vec3(1, 2, 3).length()`), it is a member.
						var isGlobal = (contextName != null) && (contextName is TypeName) && TakeAction.unwrapParentheses(context) is not Call;

						this.define = searchCodeScope.findNameDefine(this.token, isGlobal, caller);
					}

					if (this.define == null && caller != null && caller.temporaryArgumentParameter is ParamDefine borrowed)
						throw new Compiler.Error($"`{this.token.toText()}` borrows its parameter `{borrowed.nameToken.toText()}`, which requires an addressable argument, not a temporary value; assign the value to a local first: {this.token.toError()}");
					if (this.define == null && caller != null && caller.pointerKindError != null)
						throw new Compiler.Error($"{caller.pointerKindError}: {this.token.toError()}");
					if (this.define == null && context != null && TakeAction.unwrapParentheses(context) is Call && context.findTail<Name>() is TypeName)
						throw new Compiler.Error($"A temporary value cannot be used as a receiver; assign it to a local first: {this.token.toError()}");
					if (this.define == null && this.token.isText("as"))
						throw new Compiler.Error($"`as` is not an operator; cast with `Type::value`: {this.token.toError()}");
					if (this.define == null)
					{
						if (this.token.kind == Token.Kind.UpperCaseWord) ModuleLoader.failIfUnloaded(this.token);
						var contextType = context?.getTypeDefine();
						contextType = contextType?.getTypeDefine() ?? contextType;
						var hint = ExtensionAccess.describe(this.token, contextType);
						var near = describeNamesake(this.token, searchCodeScope, context, caller);
						if (near != null) throw new Compiler.Error(near);
						throw new Compiler.Error($"Failed to resolve Name: Can't find name token - {this.token.toError()}{hint}");
					}
					break;

				default:
					throw new Compiler.Error($"Failed to resolve Name: Invalid name token - {this.token.toError()}");
			}
		}

		if (this.define == null)
		{
			throw new Compiler.Error($"Define is null. Token {this.token.toError()}");
		}
	}

	public override TypeName? getTypeName() { return this.getGenericValueType() ?? this.define!.getTypeName(); }
	public override TypeDefine? getTypeDefine() { return this.getGenericValueType()?.getTypeDefine() ?? this.define!.getTypeDefine(); }
	private TypeName? getGenericValueType() => (this.define as GenericDefine)?.valueType;

	public override bool hasMemoryAddress() { return this.define!.hasMemoryAddress(); }
	public override int getPointerDepth(DefineContext context, int depth) { return this.define!.getPointerDepth(context, depth); }

	protected void addToUsedDefines(Module? ownModule)
	{
		// Add to used types.
		if (ownModule == null)
		{
			throw new Compiler.Error("Failed to add Used Define: Owner module is null");
		}

		if (this.define is Module module)
		{
			// Skip.
		}
		else if (this.define is GenericDefine)
		{
			// Skip placeholder generic parameter defines.
		}
		else if (this.define is TypeDefine traitDefine && (traitDefine.getTypeDefine() ?? traitDefine).isTrait())
		{
			// A trait has no storage of its own to declare.
		}
		else if (this.define is TypeDefine typeDefine)
		{
			var actualTypeDef = typeDefine.getTypeDefine() ?? typeDefine;
			var usedTypeDefine = ownModule.addUsedTypeDefine(actualTypeDef);
			if (usedTypeDefine == null) throw new Compiler.Error($"Failed to add Used TypeDefine - {typeDefine.nameToken.toError()}");

			if (this is TypeName syntaxType && syntaxType.getTypeName() is TypeName typeName && typeName.hasConcreteGenericArgs())
			{
				var usedGenerics = actualTypeDef.findOrAddGenerics(typeName);
				if (usedGenerics == null) throw new Compiler.Error($"Failed to find or add Used Generics - {typeName.token}");
				usedTypeDefine.findOrAddGenerics(typeName);
				if (actualTypeDef.ownModule is Module definingModule && definingModule != ownModule)
				{
					foreach (var argument in usedGenerics.arguments)
					{
						if (argument.typeName?.getTypeDefine() is TypeDefine argumentDefine)
							definingModule.addUsedTypeDefine(argumentDefine)?.findOrAddGenerics(argument.typeName!);
					}
					definingModule.addUsedTypeDefine(actualTypeDef)?.findOrAddGenerics(typeName);
				}
			}
		}
		else if (this.define is FuncDefine funcDefine)
		{
			ownModule.addUsedFuncDefine(funcDefine);
		}
		else if (this.define is VarDefine varDefine)
		{
			// NOTE: We only add "global vars" to used var defines since that's what's needed for C extern output rn.
			if (varDefine.isGlobal()) ownModule.addUsedVarDefine(varDefine);
		}
		else if (this.define is EnumValueDefine enumValueDefine)
		{
			var enumTypeDef = enumValueDefine.getTypeDefine();
			if (enumTypeDef != null) ownModule.addUsedTypeDefine(enumTypeDef);
		}
		else if (this.define is ParamDefine parameter)
		{
			// SKIP: We do NOT need to add parameters to used defines.
		}
		else
		{
			var errorMessage = (define == null) ? "" : $"{define.nameToken} - {define.GetType().Name}";
			throw new Compiler.Error($"Failed to add Used Define - {errorMessage}");
		}
	}
	// A name that was not found although something of that name is in view: says what is there, and why it
	// did not fit.
	private static string? describeNamesake(Token token, CodeScope scope, Node? context, Call? caller)
	{
		var found = new System.Collections.Generic.List<NamedDefine>();
		scope.findNamesake(token, found, new System.Collections.Generic.HashSet<CodeScope>(), context == null);
		if (found.Count == 0) return null;
		var name = token.toText();

		// Written without a receiver, and a member of the type around it.
		if (context == null)
		{
			foreach (var define in found)
			{
				var isMember = define is FuncDefine { meToken: not null, keyToken.kind: Token.Kind.FuncKeyword } || define is VarDefine { meToken: not null };
				if (isMember && define.ownDefine is TypeDefine owner)
					return $"`{name}` is a member of `{owner.nameToken.toText()}`, which is reached through a value: write `me.{name}`: {token.toError()}";
			}
		}
		if (caller == null) return null;

		var signatures = "";
		var count = 0;
		foreach (var define in found)
		{
			if (define is not FuncDefine function) continue;
			if (++count > 4) { signatures += ", ..."; break; }
			var text = "";
			if (function.parameters != null)
			{
				foreach (var parameter in function.parameters)
				{
					if (text.Length != 0) text += ", ";
					text += parameter.nameToken.toText();
					var type = parameter.getTypeName();
					if (type != null) text += " " + type.token.toText();
				}
			}
			if (signatures.Length != 0) signatures += ", ";
			signatures += $"`{name}({text})`";
		}
		if (count == 0) return null;
		var given = caller.arguments == null ? 0 : caller.arguments.Length;
		return $"No `{name}` takes the {given} argument{(given == 1 ? "" : "s")} given here. Declared: {signatures}: {token.toError()}";
	}
}
