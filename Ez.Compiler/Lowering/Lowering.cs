namespace Ez;

using System.Collections.Generic;

// Symbol spelling is shared with the old writer while both paths exist.
internal interface IrNames
{
	string functionSymbol(FuncDefine function); // The function being written, under the active specialization.
	string calleeSymbol(FuncDefine function, TypeName? context, Generic[]? values);
	IrContext typeContext(TypeDefine type, TypeName? name); // The specialization a type is written under.
	string pathSymbol(NamedDefine define);
	string pathSymbolIn(NamedDefine define, TypeName context);
	string typeSymbol(TypeName type);
	string storageSymbol(TypeName type); // The C type of a field holding the type.
	string structSymbol(TypeName type);
	TypeName bindType(TypeName type);
	TypeName calleeType(TypeName type, FuncDefine callee, TypeName? context, Generic[]? values);
	Node? specializationNode(NamedDefine define); // The argument a specialization parameter stands for.
	bool isActiveOwner(TypeDefine type);
	UsedGenerics? activeBindings();
	IrContext context();
	void setContext(IrContext context);
	IrContext iteratorContext(FuncDefine function, TypeName? receiverType); // The context an iterator's body is written under.
}

// The generic type whose members are being written, and its bindings.
internal sealed class IrContext
{
	internal TypeDefine? type;
	internal UsedGenerics? generics;

	internal IrContext(TypeDefine? type, UsedGenerics? generics)
	{
		this.type = type;
		this.generics = generics;
	}
}

// How a function that may `fail` reports it. See `PLAN_FINAL_2_CALLING.md`, section 4.
internal enum FailureForm
{
	None, // The function is total.
	Direct, // No result: returns the status.
	Result, // Returns `{ item, status }` in a register.
	OutParam, // Returns the status; the result goes through the hidden destination.
	Sentinel // Returns a pointer; a failure value stands for `fail`.
}

internal enum LoweringMode
{
	Body, // An ordinary function.
	Initializer, // The `__init` function of a type's `init`: runs the body on existing storage.
	Constructor // The public function of a type's `init`: provides storage, then calls `__init`.
}

// Raised when a function uses something the lowering pass does not cover. Reported as a compiler error.
internal sealed class IrUnsupported(string reason) : System.Exception(reason) { }

// Turns one resolved function into IR. It never modifies the AST.
//
// Every Ez expression lowers to an IrValue of its "member" type: the type it has as a field.
// A borrow (`ref`, or a `piece`/`tuple` parameter) is held as a pointer and read through `target`,
// so `coerce` is the only place that adds or removes an address.
internal sealed class Lowering
{
	private const string baseField = "base";

	private readonly IrNames names;
	private readonly Dictionary<TypeDefine, IrType> namedTypes = new();
	private readonly Dictionary<string, TypeDefine> namedDefines = new();
	private readonly Dictionary<string, IrType> specializedTypes = new();
	private readonly Dictionary<string, TypeName> specializedNames = new();

	private IrFunction function = null!;
	private List<IrStatement> statements = null!;
	private Dictionary<NamedDefine, IrLocal> locals = new();
	private readonly HashSet<string> usedNames = new();
	private readonly HashSet<string> addressed = new(); // Locals whose address escapes; a call may change them.
	private readonly List<int> loops = new();
	private readonly List<AllAdvance?> loopAdvances = new(); // What ends a pass of each loop, for an `all` loop.
	private IrLocal? meLocal;
	private TypeDefine? meOwner;
	private IrLocal? meVariable; // The instance under construction in an `init`.
	private bool meIsBorrow;
	private LoweringMode mode;
	private IrLocal? destination; // The hidden parameter the function writes its result through, if it has one.
	internal const string initSuffix = "__init";
	internal const string destinationName = "ez_result";
	internal const string resultPrefix = "EzResult_";
	private const string resultItem = "item";
	private const string resultStatus = "status";
	private const string failedSymbol = "Ez__failed";
	private static readonly IrType statusType = IrType.primitive("EzStatus", IrNumeric.Unsigned, 1);

	private FailureForm form; // How the function being lowered reports a `fail`.
	private IrType valueType = IrType.voidType; // The result's type when it is returned, apart from any failure form.
	private TypeName? resultTypeName;
	private int failLabel = -1; // The block a failing call leaves, inside the left side of a `!?`.

	private const string faultedSymbol = "Ez__faulted";
	private const string kindSuffix = "__kind";
	private static readonly IrType voidPointerType = IrType.pointer(IrType.voidType);
	private static readonly IrType errorKindType = IrType.named(IrTypeKind.Struct, "EzErrorKind");
	private int faultLabel = -1; // The block a faulting call leaves, inside the left side of a `!!`.
	private IrPlace? replacedFault; // The caught error a `!! fault ...` replaces.
	private FuncDefine? currentFunction;

	// The receiver and mode a body is lowered under. An iterator's body and its caller's loop body alternate.
	private sealed class Frame
	{
		internal IrLocal? meLocal;
		internal TypeDefine? meOwner;
		internal IrLocal? meVariable;
		internal bool meIsBorrow;
		internal LoweringMode mode;
	}

	// An iterator being written in place of the `for` loop that calls it.
	private sealed class IteratorExpansion
	{
		internal FuncDefine function = null!;
		internal ForAction loop = null!;
		internal IteratorExpansion? caller;
		internal IrContext callerContext = null!;
		internal Frame callerFrame = null!;
		internal int endLabel;
	}

	// A `yield` whose loop body is being written. Leaving that body early must clean up the iterator.
	private sealed class ActiveYield
	{
		internal IteratorExpansion expansion = null!;
		internal ReturnAction action = null!;
		internal IrContext context = null!;
		internal Dictionary<NamedDefine, IrLocal> locals = null!;
		internal ActiveYield? parent;
		internal int continueLabel; // The end of the loop body written at this `yield`.
	}

	private IteratorExpansion? expansion;
	private ActiveYield? activeYield;

	internal Lowering(IrNames names)
	{
		this.names = names;
	}

	// The distinct text literals of the C file being written, in order of first use. Each becomes one static record.
	internal readonly List<string> textLiterals = new List<string>();
	private readonly Dictionary<string, int> textLiteralIndex = new Dictionary<string, int>();
	private static readonly IrType charType = IrType.primitive("char", IrNumeric.Signed, 1);
	private static readonly IrType cStringType = IrType.pointer(constChar());

	private static IrType constChar()
	{
		var type = IrType.primitive("char", IrNumeric.Signed, 1);
		type.isConst = true;
		return type;
	}

	internal void resetTextLiterals()
	{
		this.textLiterals.Clear();
		this.textLiteralIndex.Clear();
	}

	internal static string textLiteralSymbol(int index) { return "ez_text_" + index; }

	internal IrType textType()
	{
		var define = Compiler.ezType_Text?.getTypeDefine();
		if (define == null) throw unsupported("no `Text` type");
		return this.lowerType(define.getTypeName());
	}

	private bool isTextType(IrType type)
	{
		if (type.kind != IrTypeKind.Struct || type.name == null) return false;
		var define = Compiler.ezType_Text?.getTypeDefine();
		return define != null && this.namedDefines.TryGetValue(type.name, out var named) && named == define;
	}

	private static bool isCharPointer(IrType type)
	{
		return type.kind == IrTypeKind.Pointer && type.target!.kind == IrTypeKind.Primitive && type.target.name == "char";
	}

	// The static record of a text literal. The spelling rides along so a C string target can take the bare literal.
	private IrValue lowerTextLiteral(string spelling)
	{
		if (!this.textLiteralIndex.TryGetValue(spelling, out var index))
		{
			index = this.textLiterals.Count;
			this.textLiterals.Add(spelling);
			this.textLiteralIndex[spelling] = index;
		}
		var value = IrValue.read(IrPlace.ofGlobal(textLiteralSymbol(index), this.textType()));
		value.text = spelling;
		return value;
	}

	// The characters of a `Text` value, as a C string.
	private IrValue textCharacters(IrValue value)
	{
		if (value.kind == IrValueKind.Read && value.text != null) return IrValue.ofText(value.text, cStringType);
		IrPlace record = value.type.kind == IrTypeKind.Pointer ? IrPlace.ofTarget(value) : this.placeOf(value);
		return IrValue.read(IrPlace.ofField(record, "_string", cStringType));
	}

	private IrValue textCount(IrValue value)
	{
		IrPlace record = value.type.kind == IrTypeKind.Pointer ? IrPlace.ofTarget(value) : this.placeOf(value);
		return IrValue.read(IrPlace.ofField(record, "_count", IrType.primitive("size_t", IrNumeric.Unsigned, 8)));
	}

	// The member a type passes in a C variadic position (`@toParam`), or null.
	private static VarDefine? findToParam(TypeName? typeName)
	{
		if (typeName == null || typeName.hasPointerMarks() || typeName.isWeak()) return null;
		var define = typeName.getTypeDefine();
		define = define?.getTypeDefine() ?? define;
		if (define == null || define is GenericDefine || define.definition is not CodeScope scope || scope.varDefines == null) return null;
		foreach (var field in scope.varDefines)
		{
			if (field.isMember() && field.hasAttribute<ToParamAttribute>()) return field;
		}
		return null;
	}

	internal IrFunction lower(FuncDefine funcDef, LoweringMode mode)
	{
		var context = this.names.context();
		try
		{
			this.addressed.Clear();
			this.currentStatement = null;
			var lowered = this.lowerFunction(funcDef, mode);
			// Which locals have their address taken is only known afterwards, and it decides which reads need a temporary.
			if (this.addressed.Count != 0) lowered = this.lowerFunction(funcDef, mode);
			return lowered;
		}
		catch (IrUnsupported unsupported)
		{
			var where = "";
			if (this.currentStatement != null)
			{
				var token = this.currentStatement.findSourceToken();
				if (token != null) where = $" at {token.Value.toError()} [{this.currentStatement.GetType().Name}]";
				else where = $" in a compiler-generated {this.currentStatement.GetType().Name}";
			}
			throw new Compiler.Error($"Cannot lower function ({unsupported.Message}){where}; in function {funcDef.nameToken.toError()}");
		}
		finally
		{
			this.names.setContext(context); // An iterator expansion may have been abandoned part-way.
		}
	}

	// A global's initializer must be a constant expression: it may not need statements or temporaries.
	internal IrValue lowerGlobalInitializer(NamedDefine define, Node node)
	{
		var context = this.names.context();
		try
		{
			this.addressed.Clear();
			this.function = new IrFunction("", IrType.voidType);
			this.statements = this.function.body;
			this.locals.Clear();
			this.usedNames.Clear();
			this.loops.Clear();
			this.loopAdvances.Clear();
			this.meLocal = null;
			this.meOwner = null;
			this.meVariable = null;
			this.meIsBorrow = false;
			this.mode = LoweringMode.Body;
			this.destination = null;
			this.expansion = null;
			this.activeYield = null;
			this.form = FailureForm.None;
			this.valueType = IrType.voidType;
			this.resultTypeName = null;
			this.failLabel = -1;
			this.faultLabel = -1;
			this.replacedFault = null;
			this.currentFunction = null;

			var typeName = this.bound(define.getTypeName());
			var value = this.lowerCoerced(node, typeName, this.lowerType(typeName));
			if (this.statements.Count != 0 || this.function.locals.Count != 0) throw unsupported("initializer is not constant");
			return value;
		}
		catch (IrUnsupported unsupported)
		{
			throw new Compiler.Error($"Cannot lower global initializer ({unsupported.Message}): {define.nameToken.toError()}");
		}
		finally
		{
			this.names.setContext(context);
		}
	}

	// The definition behind a named IR type, or null. For a backend that treats some library types as its own.
	internal TypeDefine? defineOf(IrType type)
	{
		if (type.name == null || !this.namedDefines.TryGetValue(type.name, out var define)) return null;
		return define;
	}

	// The fields of a struct type in order, named and typed as the IR reads them; null for a type the pass has not named.
	// For a backend that writes its own type definitions.
	internal List<IrLocal>? structFields(IrType type)
	{
		if (type.kind != IrTypeKind.Struct || type.name == null) return null;
		if (!this.namedDefines.TryGetValue(type.name, out var define)) return null;
		if (define.definition is not CodeScope scope) return null;
		this.specializedNames.TryGetValue(type.name, out var typeName);

		var outer = this.names.context();
		this.names.setContext(this.names.typeContext(define, typeName));
		try
		{
			var fields = new List<IrLocal>();
			var baseDefine = define.getBaseDefine();
			if (baseDefine != null)
			{
				var baseTypeName = this.bound(define.getBaseTypeName());
				fields.Add(new IrLocal(baseField, this.namedType(baseDefine, baseTypeName)));
			}
			if (scope.varDefines != null)
			{
				foreach (var field in scope.varDefines)
				{
					if (field.meToken == null || field.isDef()) continue;
					var fieldTypeName = this.bound(field.getTypeName());
					var fieldType = this.lowerType(fieldTypeName);
					// A `ref` to what a type parameter stands for: a heap type is a reference already.
					if (field.isIndirectRef(fieldTypeName)) fieldType = IrType.pointer(fieldType);
					fields.Add(new IrLocal("_" + field.nameToken.toText(), fieldType));
				}
			}
			return fields;
		}
		catch (IrUnsupported)
		{
			return null;
		}
		finally
		{
			this.names.setContext(outer);
		}
	}

	// The innermost statement being lowered; it locates an `IrUnsupported` failure in the source.
	private Node? currentStatement;

	private static IrUnsupported unsupported(string reason)
	{
		return new IrUnsupported(reason);
	}

	// ---

	private IrFunction lowerFunction(FuncDefine funcDef, LoweringMode mode)
	{
		var owner = funcDef.ownDefine as TypeDefine;
		var isInit = funcDef.keyToken.kind == Token.Kind.InitKeyword;
		// A type's `init` is split into `__init` (the body) and a constructor that provides the storage.
		// `memory` types allocate through their base call instead, so their `init` is one ordinary function.
		var hasInitializer = isInit && !funcDef.isAlias && owner != null && !(owner.isMemory() && owner != Compiler.ezType_Memory);
		if (hasInitializer != (mode != LoweringMode.Body)) throw unsupported("function kind");
		var isFini = funcDef.keyToken.kind == Token.Kind.FiniKeyword;
		if (!isInit && !isFini && funcDef.keyToken.kind != Token.Kind.FuncKeyword) throw unsupported("function kind");
		if (funcDef.hasAttribute<CAttribute>()) throw unsupported("extern");
		if (funcDef.definition is not CodeScope body) throw unsupported("no body");

		var symbol = this.names.functionSymbol(funcDef);
		var isInitializer = mode == LoweringMode.Initializer;
		var resultTypeName = this.bound(funcDef.getTypeName());
		this.form = mode == LoweringMode.Body ? failureForm(funcDef, resultTypeName) : FailureForm.None;
		if (isInitializer && initReports(funcDef)) this.form = FailureForm.Direct;
		this.resultTypeName = resultTypeName;
		this.failLabel = -1;
		this.faultLabel = -1;
		this.replacedFault = null;
		this.currentFunction = funcDef;
		var viaDestination = mode == LoweringMode.Body && resultTypeName != null && (returnsThroughDestination(funcDef, resultTypeName) || this.form == FailureForm.OutParam);
		this.valueType = IrType.voidType;
		if (!isInitializer && !viaDestination) this.valueType = this.returnType(funcDef);
		var functionType = this.valueType;
		switch (this.form)
		{
			case FailureForm.Direct:
			case FailureForm.OutParam:
				functionType = statusType;
				break;
			case FailureForm.Result:
				functionType = this.resultStructType(resultTypeName!);
				break;
		}
		this.function = new IrFunction(isInitializer ? symbol + initSuffix : symbol, functionType);
		this.destination = null;
		this.function.isLocal = !funcDef.isUsedByOtherModules;
		this.function.token = funcDef.nameToken;
		this.statements = this.function.body;
		this.locals.Clear();
		this.usedNames.Clear();
		this.loops.Clear();
		this.loopAdvances.Clear();
		this.meLocal = null;
		this.meOwner = null;
		this.meVariable = null;
		this.meIsBorrow = false;
		this.mode = mode;
		this.expansion = null;
		this.activeYield = null;

		var setup = funcDef.constructorSetup;
		if (mode != LoweringMode.Body && (setup.Length == 0 || setup[0] is not VarDefine)) throw unsupported("constructor setup");
		if (isInitializer)
		{
			this.usedNames.Add("me");
			this.meVariable = this.function.addParameter("me", IrType.pointer(this.namedType(owner!, null)));
			this.locals[(VarDefine)setup[0]] = this.meVariable;
			this.meIsBorrow = !owner!.isHeapType();
		}

		if (funcDef.meToken != null)
		{
			if (funcDef.ownDefine is not TypeDefine receiver) throw unsupported("receiver owner");
			this.meOwner = receiver;
			this.usedNames.Add("me");
			this.meLocal = this.function.addParameter("me", this.receiverType(receiver, null));
		}

		if (funcDef.parameters != null)
		{
			foreach (var parameter in funcDef.parameters)
			{
				if (parameter.isSpecializationParameter) continue; // Substituted where it is used.
				var name = "_" + parameter.nameToken.toText();
				this.usedNames.Add(name);
				this.locals[parameter] = this.function.addParameter(name, this.parameterType(parameter));
			}
		}

		if (viaDestination)
		{
			this.usedNames.Add(destinationName);
			this.destination = this.function.addParameter(destinationName, IrType.pointer(this.lowerType(resultTypeName)));
		}

		switch (mode)
		{
			case LoweringMode.Body:
				if (owner != null && owner.isTrait() && funcDef.isDeclaration)
				{
					this.lowerDispatch(funcDef, owner);
					break;
				}
				if (owner != null && funcDef == owner.freeFuncDefine && owner.killFuncDefine != null && owner.lostRoot != null)
					this.lowerFreeDeferral(owner);
				this.lowerScope(body);
				if (this.form == FailureForm.Direct) this.statements.Add(IrStatement.ret(IrValue.ofInteger(0, statusType)));
				break;

			case LoweringMode.Initializer:
				if (funcDef.hostRegistration.Length != 0 && initReports(funcDef))
					throw new Compiler.Error($"The `init` of `{owner!.nameToken.toText()}` can fail, and a `piece` that holds aspects cannot take back its row yet. Handle the failure inside the `init`: {funcDef.keyToken.toError()}" + Compiler.guide("init"));
				var skipped = setup;
				if (funcDef.delegates && funcDef.hostRegistration.Length != 0)
				{
					var both = new List<Node>(setup);
					both.AddRange(funcDef.hostRegistration);
					skipped = both.ToArray();
				}
				this.lowerNodes(body.nodes, skipped);
				this.lowerCleanup(body.scopeExitFrees, null);
				if (this.form == FailureForm.Direct) this.statements.Add(IrStatement.ret(IrValue.ofInteger(0, statusType)));
				break;

			case LoweringMode.Constructor:
				this.lowerNodes(setup, null);
				if (this.meVariable == null) throw unsupported("constructor storage");
				var me = IrPlace.ofLocal(this.meVariable);
				if (owner!.isError())
				{
					var kindSymbol = this.names.pathSymbol(owner) + kindSuffix;
					this.function.addExtern(kindSymbol, errorKindType);
					var header = IrValue.cast(IrValue.read(me), IrType.pointer(this.namedType(Compiler.ezType_Error!, null)));
					var kind = IrValue.cast(IrValue.addressOf(IrPlace.ofGlobal(kindSymbol, errorKindType)), voidPointerType);
					this.statements.Add(IrStatement.assign(IrPlace.ofField(IrPlace.ofTarget(header), "_kind", voidPointerType), kind));
				}
				var arguments = new List<IrValue>();
				arguments.Add(owner!.isHeapType() ? IrValue.read(me) : this.addressOf(me));
				if (funcDef.parameters != null)
				{
					foreach (var parameter in funcDef.parameters)
					{
						if (!parameter.isSpecializationParameter) arguments.Add(IrValue.read(IrPlace.ofLocal(this.locals[parameter])));
					}
				}
				if (initReports(funcDef))
				{
					if (!owner.isHeapType())
					{
						this.statements.Add(IrStatement.call(symbol + initSuffix, arguments.ToArray(), null));
					}
					else
					{
						if (owner.deadRoot == null || resultTypeName == null) throw unsupported("fallible constructor");
						var status = IrPlace.ofLocal(this.function.addTemporary(statusType));
						this.statements.Add(IrStatement.call(symbol + initSuffix, arguments.ToArray(), status));

						// The storage goes back to the dead list; `fini` does not run.
						var failed = new List<IrStatement>();
						var heapHeader = IrPlace.ofTarget(IrValue.cast(IrValue.read(me), IrType.pointer(this.namedType(owner.getHeapHeaderDefine()!, null))));
						if (owner.isStorageHost())
						{
							// The reserved slot is removed with the usual swap-remove.
							if (owner.abortFuncDefine == null) throw unsupported("fallible entity constructor");
							failed.Add(IrStatement.call(this.names.calleeSymbol(owner.abortFuncDefine, resultTypeName, null), new[] { IrValue.read(me) }, null));
						}
						else if (!owner.isError())
						{
							var genType = IrType.primitive("uintptr_t", IrNumeric.Unsigned, 8);
							var generation = IrPlace.ofField(heapHeader, "_genID", genType);
							failed.Add(IrStatement.assign(generation, IrValue.binary(IrBinaryOp.Add, IrValue.read(generation), IrValue.ofInteger(1, genType), genType)));
						}
						if (!owner.isEntity())
						{
							var deadSymbol = this.names.pathSymbolIn(owner.deadRoot, resultTypeName);
							this.function.addExtern(deadSymbol, voidPointerType, true);
							var dead = IrPlace.ofGlobal(deadSymbol, voidPointerType);
							failed.Add(IrStatement.assign(IrPlace.ofField(heapHeader, "_next", voidPointerType), IrValue.read(dead)));
							failed.Add(IrStatement.assign(dead, IrValue.cast(IrValue.read(me), voidPointerType)));
						}
						if (EffectAnalysis.mayFail(funcDef) && EffectAnalysis.mayFault(funcDef))
						{
							var isFault = IrValue.binary(IrBinaryOp.Equal, IrValue.read(status), IrValue.ofInteger(2, statusType), this.boolType());
							failed.Add(IrStatement.branch(isFault, new List<IrStatement> { IrStatement.ret(this.faultValue(funcDef, resultTypeName, this.valueType)) }, null));
							failed.Add(IrStatement.ret(this.failureValue(funcDef, resultTypeName, this.valueType)));
						}
						else if (EffectAnalysis.mayFault(funcDef)) failed.Add(IrStatement.ret(this.faultValue(funcDef, resultTypeName, this.valueType)));
						else failed.Add(IrStatement.ret(this.failureValue(funcDef, resultTypeName, this.valueType)));

						var isFailed = IrValue.binary(IrBinaryOp.NotEqual, IrValue.read(status), IrValue.ofInteger(0, statusType), this.boolType());
						this.statements.Add(IrStatement.branch(isFailed, failed, null));
					}
				}
				else
				{
					this.statements.Add(IrStatement.call(symbol + initSuffix, arguments.ToArray(), null));
				}
				this.statements.Add(IrStatement.ret(IrValue.read(me)));
				break;
		}
		return this.function;
	}

	// --- Types

	// The type under the specialization being written.
	private TypeName? bound(TypeName? typeName)
	{
		if (typeName == null) return null;
		return this.names.bindType(typeName);
	}

	private TypeName? typeOf(Node node)
	{
		return this.bound(node.getTypeName());
	}

	// True when the function writes its result through a hidden trailing destination instead of returning it:
	// a `piece`, a `tuple`, or a weak reference or `struct`/`union` the target does not return in a register.
	// `typeName` is the result type under the specialization in use.
	internal static bool returnsThroughDestination(FuncDefine funcDef, TypeName typeName)
	{
		if (funcDef.keyToken.kind != Token.Kind.FuncKeyword) return false;
		if (funcDef.hasAttribute<CAttribute>()) return false; // Keeps its C calling convention.
		if (funcDef.returnDefine == null || funcDef.returnDefine.isIndirectRef(typeName)) return false;
		typeName = typeName.getTypeName() ?? typeName;
		if (typeName.pointerTokens != null) return false;
		// A weak reference is two or three words, which some targets return by value.
		if (typeName.isWeak()) return !Target.returnsByValue(MemoryLayout.resolve(typeName).size);

		var typeDefine = typeName.getTypeDefine()?.getTypeDefine();
		if (typeDefine == null || typeDefine is GenericDefine) return false;
		if (typeDefine.isPointerWhenMember() || typeDefine.hasAttribute<CAttribute>()) return false;
		if (typeDefine.isTuple() || typeDefine.keyToken.kind == Token.Kind.PieceKeyword) return true;
		if (!typeDefine.isStruct() && !typeDefine.isUnion()) return false;

		// Which sizes are returned by value is the choice of the target profile.
		return !Target.returnsByValue(MemoryLayout.resolve(typeName).size);
	}

	// How `funcDef` reports a `fail`. `typeName` is its result type under the specialization in use, or null.
	internal static FailureForm failureForm(FuncDefine funcDef, TypeName? typeName)
	{
		if (!EffectAnalysis.mayFail(funcDef) && !EffectAnalysis.mayFault(funcDef)) return FailureForm.None;
		// A type's `init` reports through the status of its `__init`.
		// The constructor of a heap type turns that status into a sentinel.
		if (funcDef.keyToken.kind == Token.Kind.InitKeyword && funcDef.ownDefine is TypeDefine initOwner)
			return initOwner.isHeapType() ? FailureForm.Sentinel : FailureForm.None;
		if (typeName == null || funcDef.returnDefine == null) return FailureForm.Direct;
		if (funcDef.returnDefine.isIndirectRef(typeName)) return FailureForm.Sentinel;
		if (returnsThroughDestination(funcDef, typeName)) return FailureForm.OutParam;

		var actual = typeName.getTypeName() ?? typeName;
		if (actual.pointerTokens != null) return FailureForm.Sentinel;
		// With a status a weak reference is more than two words, which no target returns by value.
		if (actual.isWeak()) return FailureForm.OutParam;
		var typeDefine = actual.getTypeDefine()?.getTypeDefine();
		if (typeDefine != null && typeDefine.isPointerWhenMember()) return FailureForm.Sentinel;

		// Whether the `{ item, status }` pair is returned by value is the choice of the target profile.
		var layout = MemoryLayout.resolve(actual);
		if (Target.resultByValue(layout.size, layout.alignment)) return FailureForm.Result;
		return FailureForm.OutParam;
	}

	// True when the `__init` of a type returns a status.
	internal static bool initReports(FuncDefine? funcDef)
	{
		if (funcDef == null || funcDef.keyToken.kind != Token.Kind.InitKeyword || funcDef.ownDefine is not TypeDefine) return false;
		return EffectAnalysis.mayFail(funcDef) || EffectAnalysis.mayFault(funcDef);
	}

	// True when a `[Sentinel]` result can never be `nil`, so `nil` itself reports the failure.
	private static bool failsAsNil(FuncDefine funcDef, TypeName typeName)
	{
		if (funcDef.returnDefine != null && funcDef.returnDefine.isIndirectRef(typeName)) return !typeName.isOptional();
		return !(typeName.getTypeName() ?? typeName).isNilable();
	}

	private IrType resultStructType(TypeName typeName)
	{
		return IrType.named(IrTypeKind.Struct, resultPrefix + this.names.structSymbol(typeName));
	}

	private IrValue failureValue(FuncDefine funcDef, TypeName typeName, IrType type)
	{
		if (failsAsNil(funcDef, typeName) && !EffectAnalysis.mayFault(funcDef)) return IrValue.ofNil(type);
		var failed = IrPlace.ofGlobal(failedSymbol, IrType.primitive("char", IrNumeric.Signed, 1));
		return IrValue.cast(IrValue.addressOf(failed), type);
	}

	private IrValue faultValue(FuncDefine funcDef, TypeName typeName, IrType type)
	{
		if (failsAsNil(funcDef, typeName) && !EffectAnalysis.mayFail(funcDef)) return IrValue.ofNil(type);
		var faulted = IrPlace.ofGlobal(faultedSymbol, IrType.primitive("char", IrNumeric.Signed, 1));
		return IrValue.cast(IrValue.addressOf(faulted), type);
	}

	// Returns this function's fault value. The error is on the pending list and cleanup has already run.
	private void lowerFaultReturn()
	{
		switch (this.form)
		{
			case FailureForm.Direct:
			case FailureForm.OutParam:
				this.statements.Add(IrStatement.ret(IrValue.ofInteger(2, statusType)));
				break;

			case FailureForm.Result:
				var pair = IrPlace.ofLocal(this.function.addTemporary(this.function.returnType));
				this.statements.Add(IrStatement.assign(pair, IrValue.ofNil(pair.type)));
				this.statements.Add(IrStatement.assign(IrPlace.ofField(pair, resultStatus, statusType), IrValue.ofInteger(2, statusType)));
				this.statements.Add(IrStatement.ret(IrValue.read(pair)));
				break;

			case FailureForm.Sentinel:
				this.statements.Add(IrStatement.ret(this.faultValue(this.currentFunction!, this.resultTypeName!, this.valueType)));
				break;

			default:
				throw unsupported("fault in a total function");
		}
	}

	private void lowerYieldCleanups()
	{
		for (var current = this.activeYield; current != null; current = current.parent)
		{
			this.lowerYieldCleanup(current);
		}
	}

	// `fault value`: the pending list takes the error, then the scope is cleaned up.
	private void lowerFault(FaultAction faultAction)
	{
		var error = this.spill(IrValue.cast(this.lowerValue(faultAction.value), voidPointerType));
		if (this.replacedFault != null)
		{
			this.statements.Add(IrStatement.call("Ez__fault_free", new[] { IrValue.read(this.replacedFault) }, null));
			this.replacedFault = null;
		}
		this.statements.Add(IrStatement.call("Ez__fault_raise", new[] { error }, null));
		this.lowerYieldCleanups();
		this.lowerCleanup(faultAction.scopeExitFrees, faultAction.freeScopeExits);
		this.lowerFaultReturn();
	}

	// Leaves for the `!!` handlers when `faulted` holds; without one the fault passes to the caller.
	private void lowerFaultCheck(IrValue faulted, Call? site)
	{
		var outer = this.statements;
		var body = new List<IrStatement>();
		this.statements = body;
		// A handler in the same statement only ends what was made inside the part it guards.
		this.lowerPendingTextDrops(this.faultLabel >= 0 ? this.faultPendingMark : 0);
		if (this.faultLabel >= 0)
		{
			body.Add(IrStatement.leave(this.faultLabel));
		}
		else
		{
			if (site != null && site.propagatesFault)
			{
				this.lowerYieldCleanups();
				this.lowerCleanup(site.faultFrees, site.faultExits);
			}
			else if (this.currentFunction == null || !this.currentFunction.isAlias)
			{
				throw unsupported("unhandled faulting call");
			}
			this.lowerFaultReturn();
		}
		this.statements = outer;
		this.statements.Add(IrStatement.branch(faulted, body, null));
	}

	// Tests the status of a call for the effects its callee has.
	private void lowerStatusCheck(IrValue status, FuncDefine callee, Call? site)
	{
		var mayFail = EffectAnalysis.mayFail(callee);
		var mayFault = EffectAnalysis.mayFault(callee);
		var isSet = IrValue.binary(IrBinaryOp.NotEqual, status, IrValue.ofInteger(0, statusType), this.boolType());
		if (mayFail)
		{
			var failed = isSet;
			if (mayFault) failed = IrValue.binary(IrBinaryOp.Equal, status, IrValue.ofInteger(1, statusType), this.boolType());
			this.lowerFailCheck(failed, callee);
		}
		if (mayFault)
		{
			var faulted = isSet;
			if (mayFail) faulted = IrValue.binary(IrBinaryOp.Equal, status, IrValue.ofInteger(2, statusType), this.boolType());
			this.lowerFaultCheck(faulted, site);
		}
	}

	// `node !! e Type { ... } !! ...`: the left side leaves its block at the first call that faults.
	// The clauses then test the pending error in source order.
	private IrValue? lowerFaultHandler(FaultHandler last, bool needValue)
	{
		var clauses = new List<FaultHandler>();
		Node guardedNode = last;
		while (guardedNode is FaultHandler clause)
		{
			clauses.Insert(0, clause);
			guardedNode = clause.node;
		}

		var faultedLabel = this.function.addLabel();
		var doneLabel = this.function.addLabel();
		var typeName = needValue ? this.typeOf(guardedNode) : null;
		IrPlace? slot = null;
		if (needValue) slot = IrPlace.ofLocal(this.function.addTemporary(this.lowerType(typeName)));

		var outer = this.statements;
		var guarded = new List<IrStatement>();
		this.statements = guarded;
		var previous = this.faultLabel;
		this.faultLabel = faultedLabel;
		var previousFaultMark = this.faultPendingMark;
		this.faultPendingMark = this.pendingTexts.Count;
		if (slot != null) this.lowerStore(slot, guardedNode, typeName, true);
		else this.lowerStatement(guardedNode);
		this.faultLabel = previous;
		this.faultPendingMark = previousFaultMark;
		guarded.Add(IrStatement.leave(doneLabel));

		var whole = new List<IrStatement>();
		whole.Add(IrStatement.block(faultedLabel, guarded));
		this.statements = whole;

		var caughtAll = false;
		foreach (var clause in clauses)
		{
			if (clause.binding != null)
			{
				var bindingType = this.bound(clause.binding.getTypeName());
				var bindingDefine = bindingType?.getTypeDefine();
				bindingDefine = bindingDefine?.getTypeDefine() ?? bindingDefine;
				if (bindingDefine == null || bindingDefine.isGeneric()) throw unsupported("fault clause type");

				var kindSymbol = this.names.pathSymbol(bindingDefine) + kindSuffix;
				this.function.addExtern(kindSymbol, errorKindType);
				var matches = IrPlace.ofLocal(this.function.addTemporary(this.boolType()));
				whole.Add(IrStatement.call("Ez__fault_is", new[] { IrValue.addressOf(IrPlace.ofGlobal(kindSymbol, errorKindType)) }, matches));

				var body = new List<IrStatement>();
				this.statements = body;
				var taken = IrPlace.ofLocal(this.function.addTemporary(voidPointerType));
				body.Add(IrStatement.call("Ez__fault_take", new IrValue[0], taken));
				this.lowerLocal(clause.binding);
				var bound = IrPlace.ofLocal(this.locals[clause.binding]);
				body.Add(IrStatement.assign(bound, IrValue.cast(IrValue.read(taken), bound.type)));
				this.lowerNodes(clause.block!.nodes, new Node[] { clause.binding });
				this.lowerCleanup(clause.block.scopeExitFrees, null);
				body.Add(IrStatement.leave(doneLabel));
				this.statements = whole;
				whole.Add(IrStatement.branch(IrValue.read(matches), body, null));
				continue;
			}

			caughtAll = true;
			if (clause.handler is FaultAction)
			{
				var old = IrPlace.ofLocal(this.function.addTemporary(voidPointerType));
				whole.Add(IrStatement.call("Ez__fault_take", new IrValue[0], old));
				this.replacedFault = old;
				this.lowerStatement(clause.handler);
				this.replacedFault = null;
			}
			else
			{
				whole.Add(IrStatement.call("Ez__fault_discard", new IrValue[0], null));
				if (clause.block != null) this.lowerScope(clause.block);
				else this.lowerStatement(clause.handler!);
			}
		}

		if (!caughtAll)
		{
			// No clause matched: the error stays pending.
			if (this.faultLabel >= 0)
			{
				whole.Add(IrStatement.leave(this.faultLabel));
			}
			else
			{
				if (!last.propagates) throw unsupported("unmatched fault");
				this.lowerYieldCleanups();
				this.lowerCleanup(last.scopeExitFrees, last.freeScopeExits);
				this.lowerFaultReturn();
			}
		}

		this.statements = outer;
		this.statements.Add(IrStatement.block(doneLabel, whole));

		if (slot == null) return null;
		return IrValue.read(slot);
	}

	// Returns this function's failure value. Cleanup has already run.
	private void lowerFailReturn(FuncDefine funcDef)
	{
		switch (this.form)
		{
			case FailureForm.Direct:
			case FailureForm.OutParam:
				this.statements.Add(IrStatement.ret(IrValue.ofInteger(1, statusType)));
				break;

			case FailureForm.Result:
				var pair = IrPlace.ofLocal(this.function.addTemporary(this.function.returnType));
				this.statements.Add(IrStatement.assign(pair, IrValue.ofNil(pair.type)));
				this.statements.Add(IrStatement.assign(IrPlace.ofField(pair, resultStatus, statusType), IrValue.ofInteger(1, statusType)));
				this.statements.Add(IrStatement.ret(IrValue.read(pair)));
				break;

			case FailureForm.Sentinel:
				this.statements.Add(IrStatement.ret(this.failureValue(funcDef, this.resultTypeName!, this.valueType)));
				break;

			default:
				throw unsupported("fail in a total function");
		}
	}

	private void lowerFail(FailAction failAction)
	{
		if (failAction.ownDefine is not FuncDefine funcDef) throw unsupported("fail outside function");
		for (var current = this.activeYield; current != null; current = current.parent)
		{
			this.lowerYieldCleanup(current);
		}
		this.lowerCleanup(failAction.scopeExitFrees, failAction.freeScopeExits);
		this.lowerFailReturn(funcDef);
	}

	// Leaves for the `!?` handler when `failed` holds; an alias without one passes the failure on.
	private void lowerFailCheck(IrValue failed, FuncDefine callee)
	{
		var outer = this.statements;
		var body = new List<IrStatement>();
		this.statements = body;
		this.lowerPendingTextDrops(this.failLabel >= 0 ? this.failPendingMark : 0);
		if (this.failLabel >= 0)
		{
			body.Add(IrStatement.leave(this.failLabel));
		}
		else
		{
			if (this.form == FailureForm.None) throw unsupported("unhandled failing call");
			this.lowerFailReturn(callee);
		}
		this.statements = outer;
		this.statements.Add(IrStatement.branch(failed, body, null));
	}

	// `node !? handler`: the left side leaves its block at the first call that fails, and the handler follows it.
	private IrValue? lowerFailHandler(FailHandler failHandler, bool needValue)
	{
		var failedLabel = this.function.addLabel();
		var doneLabel = this.function.addLabel();
		var typeName = needValue ? this.typeOf(failHandler.node) : null;
		IrPlace? slot = null;
		if (needValue) slot = IrPlace.ofLocal(this.function.addTemporary(this.lowerType(typeName)));

		var outer = this.statements;
		var guarded = new List<IrStatement>();
		this.statements = guarded;
		var previous = this.failLabel;
		this.failLabel = failedLabel;
		var previousFailMark = this.failPendingMark;
		this.failPendingMark = this.pendingTexts.Count;
		if (slot != null) this.lowerStore(slot, failHandler.node, typeName, true);
		else this.lowerStatement(failHandler.node);
		this.failLabel = previous;
		this.failPendingMark = previousFailMark;
		guarded.Add(IrStatement.leave(doneLabel));

		var whole = new List<IrStatement>();
		whole.Add(IrStatement.block(failedLabel, guarded));
		this.statements = whole;
		if (failHandler.block != null)
		{
			this.lowerScope(failHandler.block);
		}
		else if (failHandler.handler != null)
		{
			if (FailHandler.isExit(failHandler.handler)) this.lowerStatement(failHandler.handler);
			else if (slot != null) this.lowerStore(slot, failHandler.handler, typeName, true);
			else if (findCall(failHandler.handler) != null) this.lowerStatement(failHandler.handler);
		}
		this.statements = outer;
		this.statements.Add(IrStatement.block(doneLabel, whole));

		if (slot == null) return null;
		return IrValue.read(slot);
	}

	private IrType returnType(FuncDefine funcDef)
	{
		var typeName = this.bound(funcDef.getTypeName());
		if (typeName == null || funcDef.returnDefine == null) return IrType.voidType;
		var type = this.lowerType(typeName);
		return funcDef.returnDefine.isIndirectRef(typeName) ? borrowType(type, typeName) : type;
	}

	private IrType parameterType(ParamDefine parameter)
	{
		if (parameter.isSpecializationParameter) throw unsupported("specialization parameter");
		var typeName = this.bound(parameter.getTypeName());
		var type = this.lowerType(typeName);
		return parameter.isIndirectRef(typeName) ? borrowType(type, typeName) : type;
	}

	// A borrow of an inline value: a pointer to it, which keeps the `const` of the borrowed type.
	private static IrType borrowType(IrType type, TypeName? typeName)
	{
		if (typeName != null && typeName.isConst() && !type.isConst && type.kind != IrTypeKind.Pointer)
			type = new IrType { kind = type.kind, name = type.name, numeric = type.numeric, size = type.size, isConst = true };
		return IrType.pointer(type);
	}

	// `context` is the receiver's concrete type when the owner is generic, or null inside the owner itself.
	private IrType receiverType(TypeDefine owner, TypeName? context)
	{
		var type = this.namedType(owner, context);
		if (type.kind == IrTypeKind.Trait) return type; // The reference itself: an instance and its table.
		return owner.isReceiverByReference() ? IrType.pointer(type) : type;
	}

	private IrType boolType()
	{
		return this.lowerType(Compiler.ezType_Bool?.getTypeName());
	}

	// The type a value of `typeName` has when stored in a field.
	private IrType lowerType(TypeName? typeName)
	{
		if (typeName == null) throw unsupported("untyped");
		typeName = typeName.getTypeName() ?? typeName;

		var typeDefine = typeName.getTypeDefine()?.getTypeDefine();
		if (typeDefine == null || typeDefine is GenericDefine) throw unsupported("unresolved type");

		var type = this.namedType(typeDefine, typeName);
		var pointerCount = typeName.pointerTokens == null ? 0 : typeName.pointerTokens.Length;

		if (typeName.isWeak())
		{
			type = IrType.weak(type);
		}
		else
		{
			if (typeDefine.isPointerWhenMember() && !typeName.isAspectArray() && type.kind != IrTypeKind.Trait) ++pointerCount;
			// `const` is enforced by the front end. C only needs it on what a pointer refers to.
			if (typeName.isConst() && pointerCount != 0)
			{
				type = new IrType { kind = type.kind, name = type.name, numeric = type.numeric, size = type.size, isConst = true };
			}
		}

		for (int i = 0; i < pointerCount; ++i) type = IrType.pointer(type);
		return type;
	}

	// One IR type per specialization of a generic type, named by its C symbol.
	private IrType specializedType(TypeDefine typeDefine, TypeName? typeName)
	{
		if (typeDefine.hasAttribute<CAttribute>()) throw unsupported("generic extern type");

		string symbol;
		if (typeName != null && typeName.genericArgs != null)
		{
			if (!typeName.hasConcreteGenericArgs()) throw unsupported("unresolved type");
			symbol = this.names.structSymbol(typeName);
			this.specializedNames[symbol] = typeName;
		}
		else
		{
			// The generic type's own name, inside one of its specializations.
			if (!this.names.isActiveOwner(typeDefine)) throw unsupported("generic type");
			symbol = this.names.pathSymbol(typeDefine);
		}

		if (this.specializedTypes.TryGetValue(symbol, out var known)) return known;

		var kind = IrTypeKind.Struct;
		if (typeDefine.isEnum()) kind = IrTypeKind.Enum;
		else if (typeDefine.isUnion()) kind = IrTypeKind.Union;
		var type = IrType.named(kind, symbol);
		this.specializedTypes[symbol] = type;
		this.namedDefines[symbol] = typeDefine;
		return type;
	}

	private IrType namedType(TypeDefine typeDefine, TypeName? typeName)
	{
		typeDefine = typeDefine.getTypeDefine() ?? typeDefine;
		if (typeDefine is GenericDefine) throw unsupported("generic type");
		if (typeDefine.isGeneric()) return this.specializedType(typeDefine, typeName);
		if (this.namedTypes.TryGetValue(typeDefine, out var known)) return known;
		if (typeDefine == Compiler.cType_Void) return IrType.voidType;

		IrType type;
		if (typeDefine.isTrait())
		{
			type = IrType.trait(this.names.pathSymbol(typeDefine));
			this.namedDefines[type.name!] = typeDefine;
			this.namedTypes[typeDefine] = type;
			return type;
		}

		if (typeDefine.isFlags())
		{
			// A set of flags is an unsigned integer under the name of its type.
			type = IrType.primitive(this.names.pathSymbol(typeDefine), IrNumeric.Unsigned, Flags.sizeOf(typeDefine));
			this.namedTypes[typeDefine] = type;
			return type;
		}

		var externAttr = typeDefine.getAttribute<CAttribute>();
		if (externAttr != null)
		{
			var numeric = IrNumeric.None;
			var size = 0;
			if (typeDefine.isNumeric)
			{
				var integer = typeDefine.getAttribute<IntegerAttribute>();
				numeric = IrNumeric.Decimal;
				if (integer != null) numeric = integer.signed ? IrNumeric.Signed : IrNumeric.Unsigned;
				size = MemoryLayout.resolve(typeDefine.name).size;
			}
			type = IrType.primitive(externName(externAttr), numeric, size);
		}
		else
		{
			var kind = IrTypeKind.Struct;
			if (typeDefine.isEnum()) kind = IrTypeKind.Enum;
			else if (typeDefine.isUnion()) kind = IrTypeKind.Union;
			type = IrType.named(kind, this.names.pathSymbol(typeDefine));
			this.namedDefines[type.name!] = typeDefine;
		}

		this.namedTypes[typeDefine] = type;
		return type;
	}

	private static string externName(CAttribute externAttr)
	{
		return externAttr.nameLiteral.token.toText().Trim('"');
	}

	// Number of `base` steps from a struct type to one of its ancestors, or -1.
	private int baseDepth(IrType from, IrType to)
	{
		if (from.kind != IrTypeKind.Struct || to.kind != IrTypeKind.Struct) return -1;
		if (!this.namedDefines.TryGetValue(from.name!, out var fromDefine)) return -1;
		if (!this.namedDefines.TryGetValue(to.name!, out var toDefine)) return -1;
		return fromDefine.getBaseDepth(toDefine);
	}

	private IrPlace basePlace(IrPlace place, int depth)
	{
		var define = this.namedDefines[place.type.name!];
		this.specializedNames.TryGetValue(place.type.name!, out var typeName);
		for (int i = 0; i < depth; ++i)
		{
			var baseDefine = define.getBaseDefine()!;
			TypeName? baseTypeName = null;
			if (baseDefine.isGeneric())
			{
				baseTypeName = define.getBaseTypeName();
				if (baseTypeName == null) throw unsupported("generic base");
				if (typeName != null) baseTypeName = baseTypeName.substituteGenerics(typeName);
				else baseTypeName = this.bound(baseTypeName);
			}
			define = baseDefine;
			typeName = baseTypeName;
			place = IrPlace.ofField(place, baseField, this.namedType(define, typeName));
		}
		return place;
	}

	// --- Statements

	// Runtime state of `free` scopes (`Ez.h`): the number of active scopes, and the chain of types registered with them.
	private const string freeDepthSymbol = "Ez__free_depth";
	private const string lostChainSymbol = "Ez__lost_chain";
	private static readonly IrType lostEntryType = IrType.pointer(IrType.named(IrTypeKind.Struct, "EzLostEntry"));
	private static readonly IrType killPointerType = IrType.primitive("void (*)(void*)", IrNumeric.Unsigned, 8);

	private IrType sizeType()
	{
		return this.lowerType(Compiler.cType_Size!.selfTypeName);
	}

	// The registration chain's head when each free scope being lowered was entered.
	private readonly Dictionary<FreeScope, IrLocal> freeScopeMarks = new();

	// Entering a free scope only remembers the chain head; types register themselves when first dropped.
	private static readonly IrType lockType = IrType.named(IrTypeKind.Struct, "EzLock");

	// The lock the compiler keeps beside a `@shared` variable.
	private IrValue lockOf(VarDefine variable)
	{
		var symbol = this.names.pathSymbol(variable) + "__lock";
		this.function.addExtern(symbol, lockType);
		return IrValue.ofSymbol("&" + symbol, IrType.pointer(lockType));
	}

	// The locks of one statement are always taken in the same order, whatever order they are written in.
	private List<VarDefine> orderedLocks(FreeScope scope)
	{
		var ordered = new List<VarDefine>(scope.locks);
		ordered.Sort((a, b) => string.CompareOrdinal(this.names.pathSymbol(a), this.names.pathSymbol(b)));
		return ordered;
	}

	private void lowerFreeEnter(FreeScope scope)
	{
		if (scope.isLock())
		{
			foreach (var variable in this.orderedLocks(scope))
				this.statements.Add(IrStatement.call("Ez_lock", new[] { this.lockOf(variable) }, null));
		}

		var mark = this.function.addTemporary(lostEntryType);
		this.freeScopeMarks[scope] = mark;
		this.statements.Add(IrStatement.assign(IrPlace.ofLocal(mark), IrValue.read(IrPlace.ofGlobal(lostChainSymbol, lostEntryType))));

		var depth = IrPlace.ofGlobal(freeDepthSymbol, this.sizeType());
		var deeper = IrValue.binary(IrBinaryOp.Add, IrValue.read(depth), IrValue.ofInteger(1, depth.type), depth.type);
		this.statements.Add(IrStatement.assign(depth, deeper));
	}

	// Destroys everything lost since the scope was entered and leaves the scope.
	private void lowerFreeExit(FreeScope scope)
	{
		if (!this.freeScopeMarks.TryGetValue(scope, out var mark)) throw unsupported("free scope exit");
		// What was freed under a lock is destroyed after it is released, so a destructor never runs under it.
		if (scope.isLock())
		{
			var ordered = this.orderedLocks(scope);
			for (var i = ordered.Count - 1; i >= 0; --i)
				this.statements.Add(IrStatement.call("Ez_unlock", new[] { this.lockOf(ordered[i]) }, null));
		}
		this.statements.Add(IrStatement.call("Ez__lost_drain", new[] { IrValue.read(IrPlace.ofLocal(mark)) }, null));
	}

	// The start of a heap type's `_free`: inside a free scope the instance goes on its type's lost list,
	// after the type has registered with the innermost scope so that scope's exit drains it.
	private void lowerFreeDeferral(TypeDefine owner)
	{
		if (this.meLocal == null || owner.lostDepth == null) throw unsupported("free deferral");
		var size = this.sizeType();
		var depth = IrPlace.ofGlobal(freeDepthSymbol, size);
		var lost = IrPlace.ofGlobal(this.names.pathSymbol(owner.lostRoot!), voidPointerType);
		var lostDepth = IrPlace.ofGlobal(this.names.pathSymbol(owner.lostDepth), size);

		var me = IrValue.read(IrPlace.ofLocal(this.meLocal));
		var headerType = this.namedType(owner.getHeapHeaderDefine()!, null);
		var next = IrPlace.ofField(IrPlace.ofTarget(IrValue.cast(me, IrType.pointer(headerType))), "_next", voidPointerType);

		var kill = IrValue.cast(IrValue.ofSymbol(this.names.functionSymbol(owner.killFuncDefine!), killPointerType), killPointerType);
		var link = IrValue.ofSymbol($"offsetof(struct {headerType.name}, _next)", size);
		var register = IrStatement.call("Ez__lost_register", new[] { IrValue.addressOf(lost), IrValue.addressOf(lostDepth), kill, link }, null);

		var isUnregistered = IrValue.binary(IrBinaryOp.NotEqual, IrValue.read(lostDepth), IrValue.read(depth), this.boolType());
		var defer = new List<IrStatement>
		{
			IrStatement.branch(isUnregistered, new List<IrStatement> { register }, null),
			IrStatement.assign(next, IrValue.read(lost)),
			IrStatement.assign(lost, IrValue.cast(me, voidPointerType)),
			IrStatement.ret(null)
		};

		var isDeferring = IrValue.binary(IrBinaryOp.NotEqual, IrValue.read(depth), IrValue.ofInteger(0, size), this.boolType());
		this.statements.Add(IrStatement.branch(isDeferring, defer, null));
	}

	// Drops the owners a scope or exit is responsible for. `exits` are free scopes left on the way, by position.
	private void lowerCleanup(VarDefine[]? frees, List<(int, FreeScope)>? exits)
	{
		var exitIndex = 0;
		var count = frees == null ? 0 : frees.Length;
		for (int i = 0; i <= count; ++i)
		{
			while (exits != null && exitIndex < exits.Count && exits[exitIndex].Item1 == i)
			{
				this.lowerFreeExit(exits[exitIndex].Item2);
				++exitIndex;
			}
			if (i == count) break;

			var local = frees![i];
			if (this.meVariable != null && this.locals.TryGetValue(local, out var meMarker) && meMarker == this.meVariable)
			{
				if (this.mode == LoweringMode.Initializer)
				{
					this.lowerBaseDestroy();
					continue;
				}
				if (this.mode == LoweringMode.Body && this.currentFunction != null && initReports(this.currentFunction) &&
					this.currentFunction.ownDefine is TypeDefine memoryOwner && memoryOwner.isMemory())
				{
					// A failing `memory` `init` releases the allocation its base call made.
					var allocation = IrValue.cast(IrValue.read(IrPlace.ofLocal(this.meVariable)), voidPointerType);
					this.statements.Add(IrStatement.call("Ez_flex_free", new[] { allocation }, null));
					continue;
				}
			}
			var typeName = this.bound(local.getTypeName());
			var typeDefine = typeName?.getTypeDefine();
			var actual = typeDefine?.getTypeDefine() ?? typeDefine;
			if (typeName == null || actual == null) throw unsupported("untyped cleanup");
			var isAspectField = local.isMember() && actual.isAspect();
			if ((!actual.isOwningModifierAllowed() && !isAspectField) || actual.hasAttribute<CAttribute>() || actual.freeFuncDefine == null) continue;
			if (local.isMember())
			{
				this.lowerFieldDrop(local, typeName, actual);
				continue;
			}
			if (!this.locals.TryGetValue(local, out var known)) throw unsupported("unknown cleanup local");

			this.lowerDrop(IrPlace.ofLocal(known), typeName, actual, typeName.isOptional() || local.isConsumedByTake);
		}
	}

	// A failing `init` whose base call succeeded destroys the base part: its `fini`, then its owning fields.
	private void lowerBaseDestroy()
	{
		if (this.currentFunction == null || this.currentFunction.ownDefine is not TypeDefine owner) throw unsupported("base cleanup");
		var me = IrValue.read(IrPlace.ofLocal(this.meVariable!));

		// Each base with the concrete type it is used as; null for a base that is not generic.
		var bases = new List<TypeDefine>();
		var baseNames = new List<TypeName?>();
		var define = owner;
		TypeName? defineName = null;
		for (var type = owner.getBaseDefine(); type != null; type = type.getBaseDefine())
		{
			TypeName? baseName = null;
			if (type.isGeneric())
			{
				baseName = define.getBaseTypeName();
				if (baseName == null) throw unsupported("generic base cleanup");
				if (defineName != null) baseName = baseName.substituteGenerics(defineName);
				else baseName = this.bound(baseName);
			}
			bases.Add(type);
			baseNames.Add(baseName);
			define = type;
			defineName = baseName;
		}

		for (int i = 0; i < bases.Count; ++i)
		{
			var type = bases[i];
			if (type.finalizer == null) continue;
			var symbol = this.names.calleeSymbol(type.finalizer, baseNames[i] ?? type.selfTypeName, null);
			var receiver = IrValue.cast(me, this.receiverType(type, baseNames[i]));
			this.statements.Add(IrStatement.call(symbol, new[] { receiver }, null));
		}

		for (int i = 0; i < bases.Count; ++i)
		{
			var type = bases[i];
			if (type.definition is not CodeScope scope || scope.varDefines == null) continue;
			foreach (var field in scope.varDefines)
			{
				if (!field.isMember() || field.isRef() || field.isOut()) continue;
				var fieldName = field.getTypeName();
				if (fieldName != null && baseNames[i] != null) fieldName = fieldName.substituteGenerics(baseNames[i]);
				var typeName = this.bound(fieldName);
				if (typeName == null || typeName.isWeak() || typeName.hasPointerMarks()) continue;
				var typeDefine = typeName.getTypeDefine();
				var actual = typeDefine?.getTypeDefine() ?? typeDefine;
				if (actual == null || !actual.isOwningModifierAllowed() || actual.hasAttribute<CAttribute>() || actual.freeFuncDefine == null) continue;
				this.lowerFieldDrop(field, typeName, actual);
			}
		}
	}

	// `take local.field` on a non-optional field: moves the field out, destroys the other owning fields, returns the
	// storage to the type's pool right away (also inside a `free` scope) and leaves the local nil.
	private IrValue lowerConsumingTake(TakeAction take)
	{
		var dot = TakeAction.unwrapParentheses(take.node) as DotOperator;
		if (dot == null || take.consumedField == null) throw unsupported("consuming take");

		var holderName = this.typeOf(dot.nodeA);
		var holderDefine = holderName?.getTypeDefine();
		var owner = holderDefine?.getTypeDefine() ?? holderDefine;
		if (holderName == null || owner == null || owner.deadRoot == null || owner.isEntity() || owner.isError()) throw unsupported("consuming take owner");

		var taken = this.spill(this.lowerValue(take.node));
		var holder = this.lowerValue(dot.nodeA);
		if (holder.kind != IrValueKind.Read || holder.type.kind != IrTypeKind.Pointer) throw unsupported("consuming take owner");
		var instance = IrPlace.ofTarget(holder);

		TypeDefine? type = owner;
		TypeName? typeName = owner.isGeneric() ? holderName : null;
		while (type != null)
		{
			if (type.definition is CodeScope scope && scope.varDefines != null)
			{
				foreach (var field in scope.varDefines)
				{
					if (field == take.consumedField) continue;
					if (!field.isMember() || field.isRef() || field.isOut() || field.hasAttribute<UnsafeAttribute>()) continue;
					var fieldName = field.getTypeName();
					if (fieldName != null && typeName != null) fieldName = fieldName.substituteGenerics(typeName);
					var fieldTypeName = this.bound(fieldName);
					if (fieldTypeName == null || fieldTypeName.isWeak() || fieldTypeName.hasPointerMarks()) continue;
					var fieldDefine = fieldTypeName.getTypeDefine();
					var actual = fieldDefine?.getTypeDefine() ?? fieldDefine;
					if (actual == null || !actual.isOwningModifierAllowed() || actual.hasAttribute<CAttribute>() || actual.freeFuncDefine == null) continue;

					var place = instance;
					var depth = owner.getBaseDepth(type);
					if (depth < 0) throw unsupported("consuming take field");
					if (depth > 0) place = this.basePlace(instance, depth);
					var externAttr = field.getAttribute<CAttribute>();
					var symbol = externAttr != null ? externName(externAttr) : "_" + field.nameToken.toText();
					this.lowerDrop(IrPlace.ofField(place, symbol, this.lowerType(fieldTypeName)), fieldTypeName, actual, fieldTypeName.isOptional());
				}
			}

			var baseDefine = type.getBaseDefine();
			TypeName? baseName = null;
			if (baseDefine != null && baseDefine.isGeneric())
			{
				baseName = type.getBaseTypeName();
				if (baseName == null) throw unsupported("consuming take base");
				if (typeName != null) baseName = baseName.substituteGenerics(typeName);
			}
			type = baseDefine;
			typeName = baseName;
		}

		// The storage goes back to the dead list, as it does when the instance is destroyed.
		var heapHeader = IrPlace.ofTarget(IrValue.cast(holder, IrType.pointer(this.namedType(owner.getHeapHeaderDefine()!, null))));
		var genType = IrType.primitive("uintptr_t", IrNumeric.Unsigned, 8);
		var generation = IrPlace.ofField(heapHeader, "_genID", genType);
		this.statements.Add(IrStatement.assign(generation, IrValue.binary(IrBinaryOp.Add, IrValue.read(generation), IrValue.ofInteger(1, genType), genType)));
		var deadSymbol = this.names.pathSymbolIn(owner.deadRoot, holderName);
		this.function.addExtern(deadSymbol, voidPointerType, true);
		var dead = IrPlace.ofGlobal(deadSymbol, voidPointerType);
		this.statements.Add(IrStatement.assign(IrPlace.ofField(heapHeader, "_next", voidPointerType), IrValue.read(dead)));
		this.statements.Add(IrStatement.assign(dead, IrValue.cast(holder, voidPointerType)));
		this.statements.Add(IrStatement.assign(holder.place!, IrValue.ofNil(holder.type)));
		return taken;
	}

	// Writes the defaults of the fields, and builds the base part, that an `init` left to the compiler at this point.
	private void lowerInitSetup(InitSetup setup)
	{
		if (setup.fields.Count == 0 && !setup.basePart) return;
		// An `init()` the compiler could not write is never called; its body stays empty.
		if (this.currentFunction != null && this.currentFunction.isInjectedInit && this.currentFunction.injectedInitError != null) return;
		if (this.mode == LoweringMode.Constructor || this.meVariable == null) throw unsupported("init defaults");
		if (this.currentFunction?.ownDefine is not TypeDefine owner) throw unsupported("init defaults owner");
		var me = IrPlace.ofTarget(IrValue.read(IrPlace.ofLocal(this.meVariable)));
		if (me.type.kind != IrTypeKind.Struct) throw unsupported("init defaults owner");

		if (setup.basePart)
		{
			var baseDefine = owner.getBaseDefine();
			var baseInit = baseDefine == null ? null : InitDefault.findInit(baseDefine);
			if (baseDefine == null || baseInit == null) throw unsupported("base default");
			var context = this.bound(owner.getBaseTypeName());
			var basePart = IrPlace.ofField(me, baseField, this.namedType(baseDefine, context));
			this.lowerInvokeIn(baseInit, null, null, null, false, this.addressOf(basePart), context, null);
		}

		foreach (var field in setup.fields)
		{
			var typeName = this.bound(field.getTypeName());
			var kind = InitDefault.of(field, typeName, out var init);
			if (kind == InitDefaultKind.None || kind == InitDefaultKind.Unknown || typeName == null)
			{
				// Only a field of a generic parameter's type gets here: the analysis has rejected every other one.
				var reason = InitDefault.describeMissing(field, typeName);
				throw new Compiler.Error($"`{field.nameToken.toText()}` of `{owner.nameToken.toText()}` is left to its default, and here {reason}; assign it in the `init`: {field.nameToken.toError()}" + Compiler.guide("init"));
			}

			var fieldType = this.lowerType(typeName);
			if (field.isIndirectRef(typeName)) fieldType = IrType.pointer(fieldType);
			var externAttr = field.getAttribute<CAttribute>();
			var symbol = externAttr != null ? externName(externAttr) : "_" + field.nameToken.toText();
			var place = IrPlace.ofField(me, symbol, fieldType);

			switch (kind)
			{
				case InitDefaultKind.Nil:
					this.statements.Add(IrStatement.assign(place, IrValue.ofNil(fieldType)));
					break;

				case InitDefaultKind.Zero:
					if (fieldType.kind == IrTypeKind.Primitive && fieldType.numeric == IrNumeric.Decimal)
						this.statements.Add(IrStatement.assign(place, IrValue.ofDecimal("0.0", fieldType)));
					else if (IrType.same(fieldType, this.boolType()))
						this.statements.Add(IrStatement.assign(place, IrValue.ofBool(false, fieldType)));
					else
						this.statements.Add(IrStatement.assign(place, IrValue.ofInteger(0, fieldType)));
					break;

				case InitDefaultKind.Init:
					// Reached through a generic parameter, the analysis could not report this where the type is used.
					if (init!.injectedInitError != null) throw init.injectedInitError;
					var define = typeName.getTypeDefine();
					var actual = define?.getTypeDefine() ?? define;
					if (actual != null && actual.isAspect() && fieldType.kind == IrTypeKind.Pointer)
					{
						// The field is bound to the aspect's slot; the default is built there.
						this.lowerInvokeIn(init!, null, null, null, false, IrValue.read(place), typeName, null);
					}
					else if (isInlineInit(init!) && (fieldType.kind == IrTypeKind.Struct || fieldType.kind == IrTypeKind.Union))
					{
						this.lowerInvokeIn(init!, null, null, null, false, this.addressOf(place), typeName, null);
					}
					else
					{
						this.lowerInvokeIn(init!, null, null, place, true, null, typeName, null, false, true);
					}
					break;
			}
		}
	}

	// Drops a field of `me` that a failing `init` had already assigned.
	private void lowerFieldDrop(VarDefine field, TypeName typeName, TypeDefine actual)
	{
		if (this.mode == LoweringMode.Constructor || this.meVariable == null) throw unsupported("field cleanup");
		if (field.ownDefine is not TypeDefine fieldOwner) throw unsupported("field cleanup owner");

		var place = IrPlace.ofTarget(IrValue.read(IrPlace.ofLocal(this.meVariable)));
		if (place.type.kind == IrTypeKind.Struct)
		{
			if (!this.namedDefines.TryGetValue(place.type.name!, out var placeDefine)) throw unsupported("field cleanup owner");
			var depth = placeDefine.getBaseDepth(fieldOwner);
			if (depth < 0) throw unsupported("field cleanup owner");
			place = this.basePlace(place, depth);
		}

		var externAttr = field.getAttribute<CAttribute>();
		var symbol = externAttr != null ? externName(externAttr) : "_" + field.nameToken.toText();
		var fieldPlace = IrPlace.ofField(place, symbol, this.lowerType(typeName));
		this.lowerDrop(fieldPlace, typeName, actual, typeName.isOptional());
	}

	// Drops the owner held in `place`. `mayBeNil` tests a heap owner first.
	private void lowerDrop(IrPlace place, TypeName typeName, TypeDefine actual, bool mayBeNil, bool kill = false)
	{
		var destructor = actual.freeFuncDefine!;
		if (kill && actual.killFuncDefine != null) destructor = actual.killFuncDefine;
		var symbol = this.names.calleeSymbol(destructor, typeName, null);
		if (actual.isOwningInlineType())
		{
			this.statements.Add(IrStatement.drop(symbol, this.addressOf(place)));
		}
		else if (mayBeNil)
		{
			var isSet = this.isSetTest(IrValue.read(place));
			this.statements.Add(IrStatement.branch(isSet, new List<IrStatement> { IrStatement.drop(symbol, IrValue.read(place)) }, null));
		}
		else
		{
			this.statements.Add(IrStatement.drop(symbol, IrValue.read(place)));
		}
	}

	// `local = value` on an owning local: the new value is complete before the old one is dropped, so the
	// value may still read the old owner and a failing value leaves it in place.
	private bool tryLowerReplace(BinaryOperator oper, IrPlace target, TypeName? typeName)
	{
		if (oper.previousDrop != PreviousDrop.Always && oper.previousDrop != PreviousDrop.IfSet) return false;
		if (typeName == null) return false;
		var typeDefine = typeName.getTypeDefine();
		var actual = typeDefine?.getTypeDefine() ?? typeDefine;
		if (actual == null || !actual.isOwningModifierAllowed() || actual.hasAttribute<CAttribute>() || actual.freeFuncDefine == null) return false;
		if (typeName.isWeak() || typeName.hasPointerMarks()) return false;

		var incoming = IrPlace.ofLocal(this.function.addTemporary(target.type));
		this.lowerStore(incoming, oper.nodeB, typeName, true);
		this.lowerDrop(target, typeName, actual, typeName.isOptional() || oper.previousDrop == PreviousDrop.IfSet);
		this.statements.Add(IrStatement.assign(target, IrValue.read(incoming)));
		return true;
	}

	private void lowerFreeScope(FreeScope scope)
	{
		this.lowerFreeEnter(scope);
		var body = this.lowerBlock(scope.definition);

		var outer = this.statements;
		var exit = new List<IrStatement>();
		this.statements = exit;
		this.lowerFreeExit(scope);
		this.statements = outer;

		this.statements.Add(IrStatement.freeScope(body, exit));
	}

	// `free` of a value whose type is a generic parameter: the specialization decides whether there is an owner to drop.
	private void lowerSpecializedFree(FreeAction freeAction)
	{
		var typeName = TakeAction.unwrapParentheses(freeAction.node) is DotOperator member ? this.memberTypeOf(member) : this.typeOf(freeAction.node);
		if (typeName == null) throw unsupported("untyped free");
		if (typeName.isWeak() || typeName.hasPointerMarks()) return;

		var typeDefine = typeName.getTypeDefine();
		var actual = typeDefine?.getTypeDefine() ?? typeDefine;
		if (actual == null || !actual.isOwningModifierAllowed() || actual.hasAttribute<CAttribute>() || actual.freeFuncDefine == null) return;

		// The operand is read for the test and the call, so it must not need statements.
		if (containsCall(freeAction.node)) throw unsupported("free operand");
		var value = this.lowerValue(freeAction.node);
		if (value.kind != IrValueKind.Read) throw unsupported("free operand");
		// A raw array slot may still be zeroed storage, so a heap owner in one is tested first.
		var testsNil = typeName.isOptional();
		if (TakeAction.unwrapParentheses(freeAction.node) is Bracket && actual.isOwningHeapType()) testsNil = true;
		this.lowerDrop(value.place!, typeName, actual, testsNil, freeAction.usesKill);
	}

	// `send x`: the `_send` of the type of `x` as this specialization has it, when there is something in it to send.
	private void lowerSend(SendAction sendAction)
	{
		var typeName = TakeAction.unwrapParentheses(sendAction.node) is DotOperator member ? this.memberTypeOf(member) : this.typeOf(sendAction.node);
		if (typeName == null) throw unsupported("untyped send");
		if (typeName.isWeak() || typeName.hasPointerMarks()) return;

		var typeDefine = typeName.getTypeDefine();
		var actual = typeDefine?.getTypeDefine() ?? typeDefine;
		if (actual == null || actual.sendFuncDefine == null || !TypeDefine.needsSend(typeName)) return;

		// The operand is read for the test and the call, so it must not need statements.
		if (containsCall(sendAction.node)) throw unsupported("send operand");
		var value = this.lowerValue(sendAction.node);
		if (value.kind != IrValueKind.Read) throw unsupported("send operand");
		var place = value.place!;
		var symbol = this.names.calleeSymbol(actual.sendFuncDefine, typeName, null);
		if (actual.isOwningInlineType())
		{
			this.statements.Add(IrStatement.drop(symbol, this.addressOf(place)));
		}
		else if (typeName.isOptional() || TakeAction.unwrapParentheses(sendAction.node) is Bracket)
		{
			var isSet = this.isSetTest(IrValue.read(place));
			this.statements.Add(IrStatement.branch(isSet, new List<IrStatement> { IrStatement.drop(symbol, IrValue.read(place)) }, null));
		}
		else
		{
			this.statements.Add(IrStatement.drop(symbol, IrValue.read(place)));
		}
	}

	private void lowerFree(FreeAction freeAction)
	{
		if (freeAction.isSpecialized)
		{
			this.lowerSpecializedFree(freeAction);
			return;
		}
		if (freeAction.call == null) throw unsupported("unresolved free");
		var typeName = this.typeOf(freeAction.node);
		if (typeName == null) throw unsupported("untyped free");

		if (!typeName.isOptional())
		{
			this.lowerCall(freeAction.call, null, false);
			return;
		}

		// The operand is read for the test, the call and the clear, so it must not need statements.
		if (containsCall(freeAction.node)) throw unsupported("free operand");
		var binding = borrowOf(this.lowerValue(freeAction.node));
		if (binding.type.kind != IrTypeKind.Pointer) throw unsupported("free operand type");

		var outer = this.statements;
		var body = new List<IrStatement>();
		this.statements = body;
		this.lowerCall(freeAction.call, null, false);
		if (freeAction.clearsBinding)
		{
			if (binding.kind != IrValueKind.Read) throw unsupported("free binding");
			body.Add(IrStatement.assign(binding.place!, IrValue.ofNil(binding.type)));
		}
		this.statements = outer;

		var isSet = this.isSetTest(binding);
		this.statements.Add(IrStatement.branch(isSet, body, null));
	}

	private void lowerScope(CodeScope scope)
	{
		this.lowerNodes(scope.nodes, null);
		this.lowerCleanup(scope.scopeExitFrees, null);
	}

	private void lowerNodes(Node[] all, Node[]? skip)
	{
		var nodes = new List<Node>();
		foreach (var candidate in all)
		{
			if (skip == null || System.Array.IndexOf(skip, candidate) < 0) nodes.Add(candidate);
		}

		for (int i = 0; i < nodes.Count; ++i)
		{
			var node = nodes[i];
			var outerStatement = this.currentStatement;
			this.currentStatement = node; // Left in place when lowering throws.
			var target = this.statements;
			var first = target.Count;
			if (this.expansion == null && this.currentFunction?.initSetupBefore != null &&
				this.currentFunction.initSetupBefore.TryGetValue(node, out var setupBefore))
			{
				this.lowerInitSetup(setupBefore);
			}
			if (node is IfAction ifAction)
			{
				// Gather the `else` nodes that follow this `if`.
				var chain = new List<BranchAction> { ifAction };
				while (i + 1 < nodes.Count && nodes[i + 1] is ElseAction elseAction)
				{
					chain.Add(elseAction);
					++i;
				}
				this.lowerBranchChain(chain, 0);
			}
			else
			{
				this.lowerStatement(node);
			}
			this.currentStatement = outerStatement;

			// What a statement lowers to carries where it was written, for a backend that refuses some of it.
			var written = node.findSourceToken();
			if (written != null && target == this.statements) markSource(target, first, written.Value);
		}
	}

	private static void markSource(List<IrStatement>? statements, int first, Token token)
	{
		if (statements == null) return;
		for (int i = first; i < statements.Count; ++i)
		{
			var statement = statements[i];
			if (statement.token == null) statement.token = token;
			markSource(statement.body, 0, token);
			markSource(statement.elseBody, 0, token);
			if (statement.cases != null)
			{
				foreach (var switchCase in statement.cases) markSource(switchCase.body, 0, token);
			}
		}
	}

	private List<IrStatement> lowerBlock(CodeScope scope)
	{
		var outer = this.statements;
		var block = new List<IrStatement>();
		this.statements = block;
		this.lowerScope(scope);
		this.statements = outer;
		return block;
	}

	private void lowerBranchChain(List<BranchAction> chain, int index)
	{
		var branch = chain[index];
		if (branch.condition == null) throw unsupported("branch without condition");

		var condition = this.lowerTruth(branch.condition);
		var body = this.lowerBlock(branch.definition);

		List<IrStatement>? elseBody = null;
		if (index + 1 < chain.Count)
		{
			var next = chain[index + 1];
			if (next.condition == null)
			{
				elseBody = this.lowerBlock(next.definition);
			}
			else
			{
				// `else if`: its condition may need statements, so it nests inside the `else` body.
				var outer = this.statements;
				elseBody = new List<IrStatement>();
				this.statements = elseBody;
				this.lowerBranchChain(chain, index + 1);
				this.statements = outer;
			}
		}

		this.statements.Add(IrStatement.branch(condition, body, elseBody));
	}

	private void lowerMatch(MatchAction match)
	{
		var kind = MatchAction.kindOf(this.typeOf(match.value));
		if (kind == MatchKind.None) throw unsupported("match operand");

		var value = this.lowerValue(match.value);
		if (kind == MatchKind.Text)
		{
			if (match.cases.Length == 0) return;
			if (!this.isStable(value)) value = this.spill(value);
			var order = IrPlace.ofLocal(this.function.addTemporary(IrType.primitive("int", IrNumeric.Signed, 4)));
			this.lowerTextCases(match, 0, value, order);
			return;
		}

		// The front end has checked the operand. An extern `enum` is spelled as a primitive, so its IR type says nothing more.
		if (value.type.kind != IrTypeKind.Enum && value.type.kind != IrTypeKind.Primitive) throw unsupported("match operand type");

		var cases = new List<IrSwitchCase>();
		List<IrStatement>? otherwise = null;
		foreach (var matchCase in match.cases)
		{
			if (matchCase.isElse)
			{
				otherwise = this.lowerBlock(matchCase.definition);
				continue;
			}
			var values = new IrValue[matchCase.values.Length];
			for (int i = 0; i < values.Length; ++i)
			{
				values[i] = this.coerce(this.lowerValue(matchCase.values[i]), value.type);
			}
			cases.Add(new IrSwitchCase(values, this.lowerBlock(matchCase.definition)));
		}
		var switchStatement = IrStatement.switchOn(value, cases);
		switchStatement.elseBody = otherwise;
		this.statements.Add(switchStatement);
	}

	// Fresh texts that the statement being lowered still has to drop, in the order they were made.
	private readonly List<IrPlace> pendingTexts = new List<IrPlace>();
	private int failPendingMark; // How many were pending when the innermost `!?` began.
	private int faultPendingMark; // The same for `!!`.

	private TypeDefine textDefine()
	{
		return Compiler.ezType_Text!.getTypeDefine()!;
	}

	// Builds a fresh text in a temporary that stays pending until its user drops it.
	private IrPlace lowerPendingText(Node source)
	{
		var temporary = IrPlace.ofLocal(this.function.addTemporary(this.textType()));
		this.lowerStore(temporary, source, this.textDefine().getTypeName(), true);
		this.pendingTexts.Add(temporary);
		return temporary;
	}

	// Drops the pending texts from `first` on, newest first. They stay listed: a failure exit and the normal
	// path each drop them once.
	private void lowerPendingTextDrops(int first)
	{
		var define = this.textDefine();
		for (int i = this.pendingTexts.Count - 1; i >= first; --i)
		{
			this.lowerDrop(this.pendingTexts[i], define.getTypeName()!, define, false);
		}
	}

	private void releasePendingTexts(int mark)
	{
		this.lowerPendingTextDrops(mark);
		this.pendingTexts.RemoveRange(mark, this.pendingTexts.Count - mark);
	}

	// The record of each operand of a chain. A fresh operand is built into a pending temporary.
	private List<IrPlace> lowerTextOperands(Node[] operands)
	{
		var places = new List<IrPlace>();
		foreach (var operand in operands)
		{
			if (BinaryOperator.isFreshText(operand))
			{
				places.Add(this.lowerPendingText(operand));
				continue;
			}
			var value = this.lowerValue(operand);
			if (value.type.kind == IrTypeKind.Pointer) places.Add(IrPlace.ofTarget(value));
			else places.Add(this.placeOf(value));
		}
		return places;
	}

	private string textFunctionSymbol(string name)
	{
		var define = this.textDefine();
		foreach (var function in ((CodeScope)define.definition!).funcDefines!)
		{
			if (function.keyToken.kind == Token.Kind.FuncKeyword && function.nameToken.isText(name))
				return this.names.calleeSymbol(function, define.getTypeName(), null);
		}
		throw unsupported("text function");
	}

	// `a + b + c`: one buffer for the whole chain, then each operand is appended in place.
	private IrValue? lowerTextConcat(Call call, IrPlace? result, bool needValue, bool fresh)
	{
		var mark = this.pendingTexts.Count;
		var operands = this.lowerTextOperands(call.concatOperands!);
		var countType = IrType.primitive("size_t", IrNumeric.Unsigned, 8);
		IrValue total = IrValue.read(IrPlace.ofField(operands[0], "_count", countType));
		for (int i = 1; i < operands.Count; ++i)
		{
			total = IrValue.binary(IrBinaryOp.Add, total, IrValue.read(IrPlace.ofField(operands[i], "_count", countType)), countType);
		}

		// The operands may read the destination (`s = s + x`), so it is only written once they are copied.
		var type = this.textType();
		var destination = result;
		if (destination == null || !fresh || !IrType.same(destination.type, type))
			destination = IrPlace.ofLocal(this.function.addTemporary(type));

		this.lowerInvokeCore(call.funcDefine!, null, null, null, false, IrValue.addressOf(destination), null, null, false, false, call);
		this.statements.Add(IrStatement.call(this.textFunctionSymbol("reserve"), new[] { this.addressOf(destination), total }, null));
		var append = this.textFunctionSymbol("append");
		foreach (var operand in operands)
		{
			this.statements.Add(IrStatement.call(append, new[] { this.addressOf(destination), this.addressOf(operand) }, null));
		}
		this.releasePendingTexts(mark);

		if (result != null && destination != result) this.statements.Add(IrStatement.assign(result, IrValue.read(destination)));
		if (!needValue) return null;
		return IrValue.read(result ?? destination);
	}

	// `target += a + b`: each operand is appended to the target, which grows in place when it holds its buffer alone.
	private void lowerTextAppend(BinaryOperator oper)
	{
		var mark = this.pendingTexts.Count;
		var target = this.lowerPlace(oper.nodeA);
		var operands = this.lowerTextOperands(oper.appendOperands!);
		var append = this.textFunctionSymbol("append");
		foreach (var operand in operands)
		{
			this.statements.Add(IrStatement.call(append, new[] { this.addressOf(target), this.addressOf(operand) }, null));
		}
		this.releasePendingTexts(mark);
	}

	// Leaves 0 in `order` when two texts are equal: the counts are compared first, then the characters.
	private void lowerTextCompare(IrValue a, IrValue b, IrPlace order)
	{
		var zero = IrValue.ofInteger(0, order.type);
		var one = IrValue.ofInteger(1, order.type);
		var sameCount = IrValue.binary(IrBinaryOp.Equal, this.textCount(a), this.textCount(b), this.boolType());
		var compare = IrStatement.call("memcmp", new[] { this.textCharacters(a), this.textCharacters(b), this.textCount(a) }, order);
		this.statements.Add(IrStatement.branch(sameCount, new List<IrStatement> { compare }, new List<IrStatement> { IrStatement.assign(order, one) }));
	}

	private bool isTextOperand(Node node)
	{
		var typeName = this.typeOf(node);
		if (typeName == null || typeName.hasPointerMarks() || typeName.isWeak()) return false;
		var define = typeName.getTypeDefine();
		define = define?.getTypeDefine() ?? define;
		return define != null && define == Compiler.ezType_Text?.getTypeDefine();
	}

	// `a == b` and `a != b` on two texts.
	private IrValue lowerTextEquality(BinaryOperator oper)
	{
		var mark = this.pendingTexts.Count;
		var operands = this.lowerTextOperands(new[] { oper.nodeA, oper.nodeB });
		var order = IrPlace.ofLocal(this.function.addTemporary(IrType.primitive("int", IrNumeric.Signed, 4)));
		this.lowerTextCompare(IrValue.read(operands[0]), IrValue.read(operands[1]), order);
		this.releasePendingTexts(mark);
		var op = oper.token.kind == Token.Kind.IsEqualOperator ? IrBinaryOp.Equal : IrBinaryOp.NotEqual;
		return IrValue.binary(op, IrValue.read(order), IrValue.ofInteger(0, order.type), this.boolType());
	}

	// Text has no `switch`: each case is a string comparison, and the next case is only tried when it differs.
	private void lowerTextCases(MatchAction match, int index, IrValue value, IrPlace order)
	{
		var matchCase = match.cases[index];
		var zero = IrValue.ofInteger(0, order.type);
		if (matchCase.isElse)
		{
			// Reached when every comparison before it differed.
			this.statements.AddRange(this.lowerBlock(matchCase.definition));
			return;
		}

		for (int i = 0; i < matchCase.values.Length; ++i)
		{
			if (i == 0)
			{
				this.lowerTextCompare(value, this.lowerValue(matchCase.values[i]), order);
			}
			else
			{
				var outerStatements = this.statements;
				var compare = new List<IrStatement>();
				this.statements = compare;
				this.lowerTextCompare(value, this.lowerValue(matchCase.values[i]), order);
				this.statements = outerStatements;
				var differs = IrValue.binary(IrBinaryOp.NotEqual, IrValue.read(order), zero, this.boolType());
				this.statements.Add(IrStatement.branch(differs, compare, null));
			}
		}

		var body = this.lowerBlock(matchCase.definition);

		List<IrStatement>? elseBody = null;
		if (index + 1 < match.cases.Length)
		{
			var outer = this.statements;
			elseBody = new List<IrStatement>();
			this.statements = elseBody;
			this.lowerTextCases(match, index + 1, value, order);
			this.statements = outer;
		}

		var isEqual = IrValue.binary(IrBinaryOp.Equal, IrValue.read(order), zero, this.boolType());
		this.statements.Add(IrStatement.branch(isEqual, body, elseBody));
	}

	private void lowerStatement(Node node)
	{
		if (node is VarDefine varDef) this.lowerLocal(varDef);
		else if (node is MatchAction matchAction) this.lowerMatch(matchAction);
		else if (node is ForAction forAction) this.lowerLoop(forAction);
		else if (node is AllAction { isBy: true } byLoop) this.lowerByLoop(byLoop);
		else if (node is AllAction allAction) this.lowerScope(allAction.definition); // Already rewritten into plain loops.
		else if (node is BreakAction breakAction) this.lowerBreak(breakAction);
		else if (node is ReturnAction returnAction) this.lowerReturn(returnAction);
		else if (node is FatalAction fatalAction) this.statements.Add(IrStatement.abort(fatalAction.message.toText()));
		else if (node is FailAction failAction) this.lowerFail(failAction);
		else if (node is FailHandler failHandler) this.lowerFailHandler(failHandler, false);
		else if (node is FaultAction faultAction) this.lowerFault(faultAction);
		else if (node is FaultHandler faultHandler) this.lowerFaultHandler(faultHandler, false);
		else if (node is BinaryOperator { token.kind: Token.Kind.NilHandlerOperator } nilHandler) this.lowerNilHandler(nilHandler);
		else if (node is BinaryOperator binary) this.lowerAssignment(binary);
		else if (node is FreeScope freeScope) this.lowerFreeScope(freeScope);
		else if (node is FreeAction freeAction) this.lowerFree(freeAction);
		else if (node is SendAction sendAction) this.lowerSend(sendAction);
		else if (node is AllOwnerSetup ownerSetup) this.lowerAllOwnerSetup(ownerSetup);
		else if (node is AllAdvance advance) this.lowerAllAdvance(advance);
		else if (node is ModeRuntime modeRuntime) this.lowerModeRuntime(modeRuntime);
		else if (findCall(node) is Call call) this.lowerCall(call, null, false);
		else throw unsupported("statement " + node.GetType().Name);
	}

	// The call an expression consists of, when it is nothing but a call.
	private static Call? findCall(Node node)
	{
		node = TakeAction.unwrapParentheses(node);
		if (node is Call call) return call;
		if (node is BinaryOperator { concatCall: not null } concat) return concat.concatCall;
		if (node is Name { implicitInitializer: not null } name) return name.implicitInitializer;
		if (node is DotOperator dot)
		{
			if (dot.implicitInitializer != null) return dot.implicitInitializer;
			if (dot.nodeA.isTypeName() && dot.memoryLayoutType == null) return findCall(dot.nodeB);
		}
		return null;
	}

	private void lowerLocal(VarDefine varDef)
	{
		if (varDef.isDef()) return; // Constants are substituted where they are used.
		if (varDef.isIteratorBinding) return; // Bound at each `yield`.
		if (varDef.meToken != null || varDef.flexibleArrayToken != null) throw unsupported("local binding");

		var typeName = this.bound(varDef.getTypeName());
		var type = this.lowerType(typeName);
		var isBorrow = varDef.isIndirectRef(typeName);
		if (isBorrow) type = borrowType(type, typeName);

		var isMe = varDef.nameToken.kind == Token.Kind.MeKeyword;
		var name = isMe ? "me" : "_" + varDef.nameToken.toText();
		var local = this.addUniqueLocal(name, type);
		if (isMe) this.meVariable = local;
		if (varDef.assignment == null && varDef.needsNilInit && type.kind == IrTypeKind.Pointer)
		{
			this.statements.Add(IrStatement.assign(IrPlace.ofLocal(local), IrValue.ofNil(type)));
		}

		// The initializer is lowered before the name is visible, so it can still read a shadowed outer binding.
		// A borrow is bound here: the store goes to the pointer itself.
		if (varDef.assignment != null) this.lowerStore(IrPlace.ofLocal(local), varDef.assignment.node, isBorrow ? null : typeName, !isBorrow);
		this.locals[varDef] = local;
	}

	// `fresh` storage holds nothing yet and nothing else can reach it, so a constructor may build directly in it.
	private void lowerStore(IrPlace place, Node source, TypeName? targetTypeName, bool fresh = false)
	{
		var call = findCall(source);
		if (call != null && !AutoCastAttribute.allows(this.typeOf(source), targetTypeName))
		{
			this.lowerCall(call, place, true, fresh);
			return;
		}
		this.statements.Add(IrStatement.assign(place, this.lowerCoerced(source, targetTypeName, place.type)));
	}

	// An inner local may shadow an outer one, and an iterator's locals share the function with its caller's.
	private IrLocal addUniqueLocal(string name, IrType type)
	{
		var unique = name;
		for (int n = 1; !this.usedNames.Add(unique); ++n) unique = name + "_" + n;
		return this.function.addLocal(unique, type);
	}

	private Frame captureFrame()
	{
		var frame = new Frame();
		frame.meLocal = this.meLocal;
		frame.meOwner = this.meOwner;
		frame.meVariable = this.meVariable;
		frame.meIsBorrow = this.meIsBorrow;
		frame.mode = this.mode;
		return frame;
	}

	private void applyFrame(Frame frame)
	{
		this.meLocal = frame.meLocal;
		this.meOwner = frame.meOwner;
		this.meVariable = frame.meVariable;
		this.meIsBorrow = frame.meIsBorrow;
		this.mode = frame.mode;
	}

	// `for name = iterator(...)`: the iterator's body is written in place, and the loop body at each `yield`.
	private void lowerIteratorLoop(ForAction loop)
	{
		var call = loop.iteratorCall!;
		var iterator = call.funcDefine;
		if (iterator == null) throw unsupported("unresolved iterator");
		if (call.valueSpecialization != null) throw unsupported("specialized iterator");
		if (iterator.definition is not CodeScope body) throw unsupported("iterator without body");

		for (var parent = this.expansion; parent != null; parent = parent.caller)
		{
			if (parent.function == iterator) throw new Compiler.Error($"Recursive iterator expansion: {iterator.nameToken.toError()}");
		}

		var context = this.bound(call.getGenericContextTypeName());
		var owner = iterator.ownDefine as TypeDefine;
		if (owner != null && owner.isGeneric() && context != null && context.genericArgs != null)
		{
			var contextDefine = context.getTypeDefine();
			contextDefine = contextDefine?.getTypeDefine() ?? contextDefine;
			if (contextDefine != owner) throw unsupported("generic owner context");
		}

		// The receiver and arguments are evaluated once, by the caller, before the iterator starts.
		IrLocal? me = null;
		if (iterator.meToken != null)
		{
			if (owner == null) throw unsupported("receiver owner");
			var receiver = call.node.findMeNode() ?? (loop.condition as DotOperator)?.nodeA;
			if (receiver == null) throw new Compiler.Error($"Iterator requires a receiver: {iterator.nameToken.toError()}");
			var type = this.receiverType(owner, context);
			me = this.addUniqueLocal("ez_iter_me", type);
			this.statements.Add(IrStatement.assign(IrPlace.ofLocal(me), this.coerce(this.lowerValue(receiver), type)));
		}

		var count = call.arguments == null ? 0 : call.arguments.Length;
		if (count != (iterator.parameters == null ? 0 : iterator.parameters.Length)) throw unsupported("argument count");
		var parameterLocals = new IrLocal[count];
		for (int i = 0; i < count; ++i)
		{
			var parameter = iterator.parameters![i];
			if (parameter.isSpecializationParameter) throw unsupported("specialized iterator");
			var typeName = parameter.getTypeName();
			if (typeName != null) typeName = this.names.calleeType(typeName, iterator, context, null);
			var isRef = parameter.isIndirectRef(typeName);
			var type = this.lowerType(typeName);
			if (isRef) type = IrType.pointer(type);
			var local = this.addUniqueLocal("ez_iter__" + parameter.nameToken.toText(), type);
			this.lowerStore(IrPlace.ofLocal(local), call.arguments![i], isRef ? null : typeName);
			parameterLocals[i] = local;
		}

		var entered = new IteratorExpansion();
		entered.function = iterator;
		entered.loop = loop;
		entered.caller = this.expansion;
		entered.callerContext = this.names.context();
		entered.callerFrame = this.captureFrame();
		entered.endLabel = this.function.addLabel();

		var callerLocals = this.locals;
		this.locals = new Dictionary<NamedDefine, IrLocal>(callerLocals);
		for (int i = 0; i < count; ++i) this.locals[iterator.parameters![i]] = parameterLocals[i];

		this.names.setContext(this.names.iteratorContext(iterator, context));
		this.meLocal = me;
		this.meOwner = me == null ? null : owner;
		this.meVariable = null;
		this.meIsBorrow = false;
		this.mode = LoweringMode.Body;
		this.expansion = entered;

		var outer = this.statements;
		var block = new List<IrStatement>();
		this.statements = block;
		this.lowerScope(body);
		this.statements = outer;

		this.expansion = entered.caller;
		this.applyFrame(entered.callerFrame);
		this.names.setContext(entered.callerContext);
		this.locals = callerLocals;

		this.statements.Add(IrStatement.block(entered.endLabel, block));
	}

	// Binds the loop variable and writes the caller's loop body where the iterator yields.
	private void lowerYield(IteratorExpansion yielding, ReturnAction action)
	{
		if (action.result == null) throw unsupported("yield without value");
		var typeName = this.bound(yielding.function.getTypeName());
		var type = this.lowerType(typeName);
		var isRef = yielding.function.returnDefine != null && yielding.function.returnDefine.isIndirectRef(typeName);
		if (isRef) type = IrType.pointer(type);
		var value = this.lowerCoerced(action.result, isRef ? null : typeName, type);

		var iteratorContext = this.names.context();
		var iteratorFrame = this.captureFrame();
		var iteratorLocals = this.locals;
		this.names.setContext(yielding.callerContext);
		this.applyFrame(yielding.callerFrame);
		this.expansion = yielding.caller;

		var binding = yielding.loop.binding!;
		var bindingTypeName = this.bound(binding.getTypeName());
		var bindingType = this.lowerType(bindingTypeName);
		if (binding.isIndirectRef(bindingTypeName)) bindingType = IrType.pointer(bindingType);
		var local = this.addUniqueLocal("_" + binding.nameToken.toText(), bindingType);
		this.statements.Add(IrStatement.assign(IrPlace.ofLocal(local), this.coerce(value, bindingType)));

		this.locals = new Dictionary<NamedDefine, IrLocal>(iteratorLocals);
		this.locals[binding] = local;

		var previousYield = this.activeYield;
		var current = new ActiveYield();
		current.expansion = yielding;
		current.action = action;
		current.context = iteratorContext;
		current.locals = iteratorLocals;
		current.parent = previousYield;
		this.activeYield = current;

		// The body is a block of its own, so that a `continue` in it can leave it and let the iterator go on.
		current.continueLabel = this.function.addLabel();
		var yieldOuter = this.statements;
		var yieldBody = new List<IrStatement>();
		this.statements = yieldBody;
		this.lowerScope(yielding.loop.definition);
		this.statements = yieldOuter;
		this.statements.Add(IrStatement.block(current.continueLabel, yieldBody));

		this.activeYield = previousYield;
		this.locals = iteratorLocals;
		this.expansion = yielding;
		this.applyFrame(iteratorFrame);
		this.names.setContext(iteratorContext);
	}

	// Drops what the iterator holds at a `yield` when the loop body leaves without resuming it.
	private void lowerYieldCleanup(ActiveYield current)
	{
		var context = this.names.context();
		var callerLocals = this.locals;
		this.names.setContext(current.context);
		this.locals = current.locals;
		this.lowerCleanup(current.action.scopeExitFrees, current.action.freeScopeExits);
		this.locals = callerLocals;
		this.names.setContext(context);
	}

	private void lowerLoop(ForAction forAction)
	{
		if (forAction.iteratorCall != null)
		{
			this.lowerIteratorLoop(forAction);
			return;
		}

		var label = this.function.addLabel();
		var outer = this.statements;
		var body = new List<IrStatement>();
		this.statements = body;
		this.loops.Add(label);
		AllAdvance? loopAdvance = null;
		foreach (var bodyNode in forAction.definition.nodes)
		{
			if (bodyNode is AllAdvance found) loopAdvance = found;
		}
		this.loopAdvances.Add(loopAdvance);
		var isSliced = loopAdvance != null && this.sliceLoop == loopAdvance.all;
		if (isSliced)
		{
			this.statements = outer;
			this.lowerSliceStart(loopAdvance!);
			this.statements = body;
		}

		if (forAction.condition != null)
		{
			var condition = this.lowerTruth(forAction.condition);
			body.Add(IrStatement.branch(IrValue.unary(IrUnaryOp.Not, condition, this.boolType()), new List<IrStatement> { IrStatement.leave(label) }, null));
		}
		if (isSliced) this.lowerSliceFilter(loopAdvance!);
		this.lowerScope(forAction.definition);

		this.loops.RemoveAt(this.loops.Count - 1);
		this.loopAdvances.RemoveAt(this.loopAdvances.Count - 1);
		this.statements = outer;
		this.statements.Add(IrStatement.loop(label, body));
	}

	private void lowerBreak(BreakAction breakAction)
	{
		if (breakAction.isContinue)
		{
			this.lowerCleanup(breakAction.scopeExitFrees, breakAction.freeScopeExits);
			if (breakAction.iteratorTarget != null)
			{
				// The loop body was written where the iterator yields: leaving it lets the iterator go on.
				if (this.activeYield == null || this.activeYield.expansion.loop != breakAction.iteratorTarget)
					throw new Compiler.Error("Missing expansion for iterator continue.");
				this.statements.Add(IrStatement.leave(this.activeYield.continueLabel));
				return;
			}
			if (this.loops.Count == 0) throw unsupported("continue outside loop");
			// An `all` loop moves to its next row at the end of a pass, which a `continue` would skip.
			var advance = this.loopAdvances[this.loopAdvances.Count - 1];
			if (advance != null) this.lowerAllAdvance(advance);
			this.statements.Add(IrStatement.next());
			return;
		}
		if (breakAction.iteratorTarget != null)
		{
			this.lowerCleanup(breakAction.scopeExitFrees, breakAction.freeScopeExits);
			for (var current = this.activeYield; current != null; current = current.parent)
			{
				this.lowerYieldCleanup(current);
				if (current.expansion.loop == breakAction.iteratorTarget)
				{
					this.statements.Add(IrStatement.leave(current.expansion.endLabel));
					return;
				}
			}
			throw new Compiler.Error("Missing expansion for iterator break.");
		}
		if (this.loops.Count == 0) throw unsupported("break outside loop");
		this.lowerCleanup(breakAction.scopeExitFrees, breakAction.freeScopeExits);
		this.statements.Add(IrStatement.leave(this.loops[this.loops.Count - 1]));
	}

	private void lowerReturn(ReturnAction returnAction)
	{
		if (this.expansion != null && returnAction.ownDefine == this.expansion.function)
		{
			if (returnAction.isYield)
			{
				this.lowerYield(this.expansion, returnAction);
				return;
			}

			// The iterator ends: the loop that called it is done.
			for (var current = this.activeYield; current != null && current.expansion.caller == this.expansion; current = current.parent)
			{
				this.lowerYieldCleanup(current);
			}
			this.lowerCleanup(returnAction.scopeExitFrees, returnAction.freeScopeExits);
			this.statements.Add(IrStatement.leave(this.expansion.endLabel));
			return;
		}
		if (returnAction.isYield) throw unsupported("yield");
		if (returnAction.initSetup != null && returnAction.ownDefine == this.currentFunction) this.lowerInitSetup(returnAction.initSetup);

		IrValue? value = null;
		// The `return me` that ends an `init` belongs to the constructor, not to `__init`.
		if (returnAction.result != null && this.mode != LoweringMode.Initializer)
		{
			var funcDef = returnAction.ownDefine as FuncDefine;
			var typeName = this.bound(funcDef?.getTypeName());
			if (funcDef?.returnDefine == null || funcDef.returnDefine.isIndirectRef(typeName)) typeName = null;
			if (this.destination != null)
			{
				// The caller only passes storage that holds nothing yet, so the result is built in it.
				var target = IrPlace.ofTarget(IrValue.read(IrPlace.ofLocal(this.destination)));
				this.lowerStore(target, returnAction.result, typeName, true);
			}
			else
			{
				if (this.valueType.kind == IrTypeKind.Void) throw unsupported("value return in void function");
				value = this.lowerCoerced(returnAction.result, typeName, this.valueType);
			}
		}

		// The result is evaluated before cleanup runs, and held while it does.
		var outer = this.statements;
		var cleanup = new List<IrStatement>();
		this.statements = cleanup;
		for (var current = this.activeYield; current != null; current = current.parent)
		{
			this.lowerYieldCleanup(current);
		}
		this.lowerCleanup(returnAction.scopeExitFrees, returnAction.freeScopeExits);
		this.statements = outer;

		if (cleanup.Count != 0 && value != null) value = this.spill(value);
		this.statements.AddRange(cleanup);

		switch (this.mode != LoweringMode.Constructor ? this.form : FailureForm.None)
		{
			case FailureForm.Direct:
			case FailureForm.OutParam:
				value = IrValue.ofInteger(0, statusType);
				break;
			case FailureForm.Result:
				if (value == null) throw unsupported("missing result");
				var pair = IrPlace.ofLocal(this.function.addTemporary(this.function.returnType));
				this.statements.Add(IrStatement.assign(IrPlace.ofField(pair, resultItem, this.valueType), value));
				this.statements.Add(IrStatement.assign(IrPlace.ofField(pair, resultStatus, statusType), IrValue.ofInteger(0, statusType)));
				value = IrValue.read(pair);
				break;
		}
		this.statements.Add(IrStatement.ret(value));
	}

	private void lowerAssignment(BinaryOperator oper)
	{
		if (oper.swizzleTargets != null)
		{
			// The value is made whole first, so `v.xy = v.yx` reads both fields before it writes either.
			var whole = this.placeOf(this.spill(this.lowerValue(oper.swizzleValue!)));
			for (int i = 0; i < oper.swizzleTargets.Length; ++i)
			{
				var field = this.lowerPlace(oper.swizzleTargets[i]);
				var source = IrPlace.ofField(whole, "_" + oper.swizzleSources![i].nameToken.toText(), field.type);
				this.statements.Add(IrStatement.assign(field, IrValue.read(source)));
			}
			return;
		}

		if (oper.token.kind == Token.Kind.EqualOperator && oper.modeHost != null)
		{
			// The mode is stored, and `_mode` of the host moves its row to the range of the new value.
			var field = this.lowerPlace(oper.nodeA);
			var host = field;
			while (host.kind == IrPlaceKind.Field && host.parent != null) host = host.parent;
			if (host.kind != IrPlaceKind.Target || host.value == null) throw unsupported("mode assignment");
			host.value = this.spill(host.value);
			this.lowerStore(field, oper.nodeB, this.typeOf(oper.nodeA), false);
			var symbol = this.names.calleeSymbol(oper.modeHost.modeFuncDefine!, oper.modeHost.getTypeName(), null);
			this.statements.Add(IrStatement.call(symbol, new[] { host.value }, null));
			return;
		}

		if (oper.token.kind == Token.Kind.EqualOperator)
		{
			var target = this.lowerPlace(oper.nodeA);
			var targetTypeName = this.typeOf(oper.nodeA);

			// Assigning to a `ref` re-aims it: the store goes to the binding, never through it.
			var reboundName = TakeAction.unwrapParentheses(oper.nodeA) as Name;
			if (reboundName != null && reboundName is not TypeName && !reboundName.isMe && reboundName.define is DataDefine rebound &&
				rebound.nameToken.kind != Token.Kind.MeKeyword && (rebound is ParamDefine || rebound is VarDefine { } reboundLocal && reboundLocal.isLocal()) &&
				rebound.isIndirectRef(targetTypeName) &&
				target.kind == IrPlaceKind.Target && target.value!.kind == IrValueKind.Read)
			{
				this.lowerStore(target.value.place!, oper.nodeB, null);
				return;
			}

			if (TakeAction.unwrapParentheses(oper.nodeA) is DotOperator { nodeB: Name { define: VarDefine field } } &&
				field.isMember() && field.isIndirectRef(targetTypeName) &&
				target.kind == IrPlaceKind.Target && target.value!.kind == IrValueKind.Read)
			{
				target = target.value.place!;
				targetTypeName = null;
			}

			if (this.tryLowerAspectConstruct(oper, target, targetTypeName)) return;
			if (this.tryLowerReplace(oper, target, targetTypeName)) return;
			this.lowerStore(target, oper.nodeB, targetTypeName, this.isFreshField(target, oper.nodeB));
			return;
		}

		if (oper.appendOperands != null)
		{
			this.lowerTextAppend(oper);
			return;
		}

		IrBinaryOp op;
		switch (oper.token.kind)
		{
			case Token.Kind.PlusEqualOperator: op = IrBinaryOp.Add; break;
			case Token.Kind.MinusEqualOperator: op = IrBinaryOp.Subtract; break;
			case Token.Kind.MultiplyEqualOperator: op = IrBinaryOp.Multiply; break;
			case Token.Kind.DivideEqualOperator: op = IrBinaryOp.Divide; break;
			case Token.Kind.ModuloEqualOperator: op = IrBinaryOp.Modulo; break;
			default: throw unsupported("expression statement");
		}

		var place = this.lowerPlace(oper.nodeA);
		if (oper.funcDefine != null)
		{
			// `a += b` with an overloaded operator is `a = a + b`.
			var sum = this.lowerInvoke(oper.funcDefine, oper.nodeA, new[] { oper.nodeB }, place, true, null)!;
			if (sum.kind != IrValueKind.Read || sum.place != place) this.statements.Add(IrStatement.assign(place, this.coerce(sum, place.type)));
			return;
		}

		var current = IrValue.read(place);
		if (containsCall(oper.nodeB) && !this.isStable(current)) current = this.spill(current);
		var operand = this.lowerValue(oper.nodeB);
		this.statements.Add(IrStatement.assign(place, IrValue.binary(op, current, operand, place.type)));
	}

	// `me.field = Aspect(args)` inside an `init`: the aspect's `__init` runs on its slot in the entity's storage.
	private Call? aspectCall;
	private IrValue? aspectSlot;

	private bool tryLowerAspectConstruct(BinaryOperator oper, IrPlace target, TypeName? typeName)
	{
		if (typeName == null || typeName.hasPointerMarks() || typeName.isWeak()) return false;
		var typeDefine = typeName.getTypeDefine();
		var actual = typeDefine?.getTypeDefine() ?? typeDefine;
		if (actual == null || !actual.isAspect()) return false;

		var value = TakeAction.unwrapParentheses(oper.nodeB);
		var failHandler = value as FailHandler;
		if (failHandler != null) value = TakeAction.unwrapParentheses(failHandler.node);
		if (value is not Call call || call.funcDefine == null) return false;
		if (call.funcDefine.keyToken.kind != Token.Kind.InitKeyword || call.funcDefine.ownDefine != actual) return false;

		this.aspectCall = call;
		this.aspectSlot = IrValue.read(target);
		if (failHandler != null) this.lowerFailHandler(failHandler, false);
		else this.lowerCall(call, null, false);
		this.aspectCall = null;
		this.aspectSlot = null;
		return true;
	}


	// nothing else can reach the instance yet.
	private bool isFreshField(IrPlace target, Node source)
	{
		if (this.mode != LoweringMode.Initializer || this.meVariable == null) return false;
		if (target.kind != IrPlaceKind.Field) return false;
		var root = target;
		while (root.kind == IrPlaceKind.Field) root = root.parent!;
		if (root.kind != IrPlaceKind.Target) return false;
		var pointer = root.value!;
		if (pointer.kind != IrValueKind.Read || pointer.place!.kind != IrPlaceKind.Local || pointer.place.local != this.meVariable) return false;
		return !usesMe(source);
	}

	private static bool usesMe(Node node)
	{
		if (node is Literal) return false;
		if (node is Name name) return name.isMe || name.implicitInitializer != null;
		if (node is Parentheses parentheses) return usesMe(parentheses.node);
		if (node is UnaryOperator unary) return usesMe(unary.node);
		if (node is BinaryOperator binary) return usesMe(binary.nodeA) || usesMe(binary.nodeB);
		if (node is DotOperator dot) return dot.implicitInitializer != null || usesMe(dot.nodeA) || usesMe(dot.nodeB);
		if (node is TakeAction take) return usesMe(take.node);
		if (node is CopyAction copy) return usesMe(copy.node);
		if (node is Call call)
		{
			if (usesMe(call.node)) return true;
			if (call.arguments != null)
			{
				foreach (var argument in call.arguments)
				{
					if (usesMe(argument)) return true;
				}
			}
			return false;
		}
		return true;
	}

	// --- Expressions

	private IrPlace lowerPlace(Node node)
	{
		var value = this.lowerValue(node);
		if (value.kind != IrValueKind.Read) throw unsupported("place " + node.GetType().Name);
		return value.place!;
	}

	// Values computed ahead of the node that reads them, by the node.
	private readonly Dictionary<Node, IrValue> heldValues = new();

	private IrValue lowerValue(Node node)
	{
		if (this.heldValues.Count != 0 && this.heldValues.TryGetValue(node, out var heldValue)) return heldValue;
		if (node is Parentheses parentheses) return this.lowerValue(parentheses.node);
		if (node is Literal literal) return this.lowerLiteral(literal);
		if (node is TypeName) throw unsupported("type as value");
		if (node is Name name) return this.lowerName(name);
		if (node is Call call) return this.lowerCall(call, null, true)!;
		if (node is FailHandler failHandler) return this.lowerFailHandler(failHandler, true)!;
		if (node is FaultHandler faultHandler) return this.lowerFaultHandler(faultHandler, true)!;
		if (node is BinaryOperator binary) return this.lowerBinary(binary);
		if (node is DotOperator dot) return this.lowerDot(dot);
		if (node is AllOwner allOwner) return this.lowerAllOwner(allOwner);
		if (node is NodeHost nodeHost) return this.lowerNodeHost(nodeHost);

		if (node is TakeAction take)
		{
			// Taking an `out` local or `in` parameter is a compile-time transfer. Taking a field also clears it.
			if (take.isConsuming) return this.lowerConsumingTake(take);
			var source = this.lowerValue(take.node);
			if (!take.isNullingField) return source;
			if (source.kind != IrValueKind.Read || source.type.kind != IrTypeKind.Pointer) throw unsupported("take operand");
			var taken = this.spill(source);
			this.statements.Add(IrStatement.assign(source.place!, IrValue.ofNil(source.type)));
			return taken;
		}

		if (node is CopyAction copy)
		{
			if (copy.call != null) return this.lowerCall(copy.call, null, true)!;
			// A generic argument may turn out to be a type with a copy function.
			var copyType = this.typeOf(copy.node);
			var copyDefine = copyType?.getTypeDefine();
			copyDefine = copyDefine?.getTypeDefine() ?? copyDefine;
			if (copyType != null && copyDefine != null && copyDefine.copyFuncDefine != null && !copyType.isWeak() && !copyType.hasPointerMarks())
				return this.lowerInvokeIn(copyDefine.copyFuncDefine, copy.node, null, null, true, null, copyType, null)!;
			return this.lowerValue(copy.node); // Value types copy by assignment.
		}

		if (node is UnaryOperator unary)
		{
			if (unary.funcDefine != null) return this.lowerInvoke(unary.funcDefine, unary.node, null, null, true, null)!;
			var operand = unary.token.kind == Token.Kind.ExclamationMark ? this.lowerTruth(unary.node) : this.lowerValue(unary.node);
			switch (unary.token.kind)
			{
				case Token.Kind.MinusOperator: return IrValue.unary(IrUnaryOp.Negate, operand, operand.type);
				case Token.Kind.ExclamationMark: return IrValue.unary(IrUnaryOp.Not, operand, this.boolType());
				default: throw unsupported("unary operator");
			}
		}

		if (node is Bracket { indexCall: not null } indexed) return this.lowerCall(indexed.indexCall, null, true)!;

		if (node is Bracket { isValueOf: true } valueOf)
		{
			var referred = this.lowerValue(valueOf.node);
			if (this.typeOf(valueOf.node)?.pointerTokens != null)
			{
				if (referred.type.kind != IrTypeKind.Pointer) throw unsupported("value-of receiver");
				return IrValue.read(IrPlace.ofTarget(referred));
			}
			// A `ref` of an inline type already reads as the storage it refers to.
			if (referred.kind != IrValueKind.Read || referred.place!.kind != IrPlaceKind.Target)
				throw new Compiler.Error($"`[]` needs a pointer or a `ref` of a value type before it: {valueOf.openToken.toError()}" + Compiler.guide("ref"));
			return referred;
		}

		if (node is Bracket bracket && bracket.openToken.kind == Token.Kind.OpenBracket)
		{
			if (bracket.arguments == null || bracket.arguments.Length != 1) throw unsupported("index arguments");
			var pointer = this.lowerValue(bracket.node);
			var derefCount = bracket.getIndexDerefCount(this.typeOf(bracket.node));
			for (int i = 0; i < derefCount; ++i)
			{
				if (pointer.type.kind != IrTypeKind.Pointer) throw unsupported("index receiver");
				pointer = IrValue.read(IrPlace.ofTarget(pointer));
			}
			if (pointer.type.kind != IrTypeKind.Pointer) throw unsupported("index receiver");
			if (containsCall(bracket.arguments[0]) && !this.isStable(pointer)) pointer = this.spill(pointer);
			var index = this.lowerValue(bracket.arguments[0]);
			return IrValue.read(IrPlace.ofElement(pointer, index, pointer.type.target!));
		}

		throw unsupported("value " + node.GetType().Name);
	}

	private IrValue lowerLiteral(Literal literal)
	{
		if (literal.token.kind == Token.Kind.NoneLiteral) return IrValue.ofNil(IrType.voidType);
		if (literal is IntegerLiteral integer) return IrValue.ofInteger(integer.value, this.lowerType(literal.getTypeName()));
		if (literal is DecimalLiteral) return IrValue.ofDecimal(literal.token.toText(), this.lowerType(literal.getTypeName()));
		if (literal is BooleanLiteral boolean) return IrValue.ofBool(boolean.value, this.lowerType(literal.getTypeName()));
		if (literal.token.kind == Token.Kind.TextLiteral) return this.lowerTextLiteral(literal.token.toText());
		if (literal.token.kind == Token.Kind.CharLiteral)
			return IrValue.ofText(literal.token.toText(), this.lowerType(literal.getTypeName()));
		throw unsupported("literal " + literal.token.kind);
	}

	// Reads a local that may hold a borrow.
	private static IrValue readBinding(IrLocal local, bool isBorrow)
	{
		var value = IrValue.read(IrPlace.ofLocal(local));
		return isBorrow ? IrValue.read(IrPlace.ofTarget(value)) : value;
	}

	private IrValue lowerName(Name name)
	{
		if (name.implicitInitializer != null) return this.lowerCall(name.implicitInitializer, null, true)!;

		if (name.isMe && name.define is VarDefine meVar)
		{
			if (!this.locals.TryGetValue(meVar, out var instance)) throw unsupported("me");
			return readBinding(instance, this.meIsBorrow);
		}

		if (name.isMe)
		{
			if (this.meLocal == null || name.define != this.meOwner) throw unsupported("me");
			return readBinding(this.meLocal, this.meOwner!.isReceiverByReference() && !this.meOwner.isPointerWhenMember());
		}

		var define = name.define;
		if (define == null) throw unsupported("unresolved name");

		var substitute = this.names.specializationNode(define);
		if (substitute != null) return this.coerce(this.lowerValue(substitute), this.lowerType(this.typeOf(name)));

		var externAttr = define.getAttribute<CAttribute>();

		if (define is ParamDefine parameter)
		{
			if (!this.locals.TryGetValue(parameter, out var known)) throw unsupported("unknown parameter");
			return readBinding(known, parameter.isIndirectRef(this.bound(parameter.getTypeName())));
		}

		if (define is EnumValueDefine)
		{
			return IrValue.ofSymbol(externAttr != null ? externName(externAttr) : this.names.pathSymbol(define), this.lowerType(this.typeOf(name)));
		}

		if (define is not VarDefine variable) throw unsupported("name " + define.GetType().Name);

		if (variable.isDef())
		{
			var type = this.lowerType(this.typeOf(name));
			if (externAttr != null) return IrValue.ofSymbol(externName(externAttr), type);
			if (variable.assignment == null) throw unsupported("constant without value");
			return this.coerce(this.lowerValue(variable.assignment.node), type);
		}

		if (variable.isLocal())
		{
			if (!this.locals.TryGetValue(variable, out var known)) throw unsupported("unknown local");
			return readBinding(known, variable.isIndirectRef(this.bound(variable.getTypeName())));
		}

		if (!variable.isGlobal()) throw unsupported("bare member");
		var symbol = externAttr != null ? externName(externAttr) : this.names.pathSymbol(variable);
		return IrValue.read(IrPlace.ofGlobal(symbol, this.lowerType(this.typeOf(name))));
	}

	// The type of `owner.field` under the specialization being written.
	private TypeName? memberTypeOf(DotOperator dot)
	{
		var fieldTypeName = this.typeOf(dot);
		if (dot.nodeB is Name { define: VarDefine field } && field.isMember() && field.ownDefine is TypeDefine fieldOwner && fieldOwner.isGeneric())
		{
			// A field inherited from a generic base takes its type from the base as the receiver uses it.
			var receiverName = this.typeOf(dot.nodeA);
			var ownerName = this.baseContext(fieldOwner, receiverName);
			if (ownerName != null && ownerName != receiverName && field.getTypeName() is TypeName declared)
				fieldTypeName = this.bound(declared.substituteGenerics(ownerName));
		}
		return fieldTypeName;
	}

	private IrValue lowerDot(DotOperator dot)
	{
		if (dot.implicitInitializer != null) return this.lowerCall(dot.implicitInitializer, null, true)!;

		if (dot.memoryLayoutType != null)
		{
			int layout;
			if (dot.memoryLayoutValue is int fixedLayout)
			{
				layout = fixedLayout;
			}
			else
			{
				var resolved = MemoryLayout.resolve(this.bound(dot.memoryLayoutType)!);
				layout = dot.queriesMemorySize() ? resolved.size : resolved.alignment;
			}
			return IrValue.ofInteger(layout, this.lowerType(this.typeOf(dot)));
		}

		if (dot.nodeA.isTypeName()) return this.lowerValue(dot.nodeB); // Module or type qualifier.

		if (dot.nodeB is not Name member || member is TypeName) throw unsupported("member access");
		if (member.define is not VarDefine field || !field.isMember() || field.ownDefine is not TypeDefine fieldOwner) throw unsupported("member kind");

		// The storage that holds the fields.
		var owner = this.lowerValue(dot.nodeA);
		if (owner.type.kind == IrTypeKind.Weak) owner = IrValue.unary(IrUnaryOp.WeakPointer, owner, strongType(owner.type));
		IrPlace place;
		if (owner.type.kind == IrTypeKind.Pointer) place = IrPlace.ofTarget(owner);
		else place = this.placeOf(owner);
		// An extern aggregate is spelled as a primitive; its fields are reached by their extern names.
		var isExternAggregate = place.type.kind == IrTypeKind.Primitive && place.type.numeric == IrNumeric.None;
		if (place.type.kind != IrTypeKind.Struct && place.type.kind != IrTypeKind.Union && !isExternAggregate) throw unsupported("member owner");

		if (place.type.kind == IrTypeKind.Struct)
		{
			if (!this.namedDefines.TryGetValue(place.type.name!, out var placeDefine)) throw unsupported("member owner mismatch");
			var depth = placeDefine.getBaseDepth(fieldOwner);
			if (depth < 0) throw unsupported("member owner mismatch");
			place = this.basePlace(place, depth);
		}

		var fieldTypeName = this.memberTypeOf(dot);
		var fieldType = this.lowerType(fieldTypeName);
		var externAttr = field.getAttribute<CAttribute>();
		var symbol = externAttr != null ? externName(externAttr) : "_" + field.nameToken.toText();

		// A flexible array reads as the address of its first element.
		if (field.flexibleArrayToken != null) return IrValue.read(IrPlace.ofField(place, symbol, IrType.pointer(fieldType)));

		if (field.isIndirectRef(fieldTypeName))
		{
			var borrow = IrPlace.ofField(place, symbol, IrType.pointer(fieldType));
			return IrValue.read(IrPlace.ofTarget(IrValue.read(borrow)));
		}
		return IrValue.read(IrPlace.ofField(place, symbol, fieldType));
	}

	private IrValue lowerFieldEquality(TypeName typeName, IrPlace a, IrPlace b, IrType boolType)
	{
		var define = typeName.getTypeDefine();
		define = define?.getTypeDefine() ?? define;
		IrValue? all = null;
		foreach (var field in ((CodeScope)define!.definition!).varDefines!)
		{
			if (field.meToken == null) continue;
			var fieldTypeName = this.bound(field.getTypeName()!.substituteGenerics(typeName))!;
			var fieldType = this.lowerType(fieldTypeName);
			var symbol = "_" + field.nameToken.toText();
			// A `ref` field holds the address of what it borrows.
			if (field.isIndirectRef(fieldTypeName)) fieldType = IrType.pointer(fieldType);
			var fieldA = IrPlace.ofField(a, symbol, fieldType);
			var fieldB = IrPlace.ofField(b, symbol, fieldType);
			IrValue part;
			if (BinaryOperator.isPlainText(fieldTypeName) && fieldType.kind == IrTypeKind.Struct)
			{
				var order = IrPlace.ofLocal(this.function.addTemporary(IrType.primitive("int", IrNumeric.Signed, 4)));
				this.lowerTextCompare(IrValue.read(fieldA), IrValue.read(fieldB), order);
				part = IrValue.binary(IrBinaryOp.Equal, IrValue.read(order), IrValue.ofInteger(0, order.type), boolType);
			}
			else if (fieldType.kind == IrTypeKind.Struct) part = this.lowerFieldEquality(fieldTypeName, fieldA, fieldB, boolType);
			else if (fieldType.kind == IrTypeKind.Weak) part = IrValue.binary(IrBinaryOp.WeakEqual, IrValue.read(fieldA), IrValue.read(fieldB), boolType);
			else part = IrValue.binary(IrBinaryOp.Equal, IrValue.read(fieldA), IrValue.read(fieldB), boolType);
			all = all == null ? part : IrValue.binary(IrBinaryOp.And, all, part, boolType);
		}
		return all ?? IrValue.ofInteger(1, boolType);
	}

	// `a == b` through a declared `==`. Null when the values compare without one: a type parameter bound to a
	// number, a `Text`, a reference, or an `object` that declares none.
	private IrValue? lowerEqualityCall(BinaryOperator oper)
	{
		var callee = oper.funcDefine!;
		var context = this.typeOf(oper.nodeA);
		if (callee.ownDefine is TypeDefine trait && trait.isTrait())
		{
			if (context == null || context.hasPointerMarks() || context.isWeak() || context.hasQuestionMark()) return null;
			var define = context.getTypeDefine();
			define = define?.getTypeDefine() ?? define;
			var impl = define?.findTraitImpl(trait);
			if (impl == null || !impl.functions.TryGetValue(callee, out var target)) return null;
			callee = target;
		}
		var equal = this.lowerInvokeIn(callee, oper.nodeA, new[] { oper.nodeB }, null, true, null, context, null)!;
		if (oper.token.kind == Token.Kind.NotEqualOperator) return IrValue.unary(IrUnaryOp.Not, equal, this.boolType());
		return equal;
	}

	private IrValue lowerBinary(BinaryOperator oper)
	{
		if (oper.token.kind == Token.Kind.CastOperator) return this.lowerCast(oper);
		if (oper.foldedLiteral != null) return this.lowerTextLiteral(oper.foldedLiteral.token.toText());
		if (oper.concatCall != null) return this.lowerCall(oper.concatCall, null, true)!;
		if (oper.funcDefine != null)
		{
			if (oper.funcDefine.nameToken.kind != Token.Kind.IsEqualOperator)
				return this.lowerInvoke(oper.funcDefine, oper.nodeA, new[] { oper.nodeB }, null, true, null)!;
			var compared = this.lowerEqualityCall(oper);
			if (compared != null) return compared;
		}
		if (oper.token.kind is Token.Kind.IsEqualOperator or Token.Kind.NotEqualOperator && this.isTextOperand(oper.nodeA) && this.isTextOperand(oper.nodeB))
			return this.lowerTextEquality(oper);

		IrBinaryOp op;
		switch (oper.token.kind)
		{
			case Token.Kind.AndKeyword:
			case Token.Kind.OrKeyword:
				return this.lowerShortCircuit(oper);

			case Token.Kind.NilHandlerOperator:
				return this.lowerNilHandler(oper);

			case Token.Kind.PlusOperator: op = IrBinaryOp.Add; break;
			case Token.Kind.MinusOperator: op = IrBinaryOp.Subtract; break;
			case Token.Kind.MultiplyOperator: op = IrBinaryOp.Multiply; break;
			case Token.Kind.DivideOperator: op = IrBinaryOp.Divide; break;
			case Token.Kind.ModuloOperator: op = IrBinaryOp.Modulo; break;
			case Token.Kind.BitAndOperator: op = IrBinaryOp.BitAnd; break;
			case Token.Kind.BitOrOperator: op = IrBinaryOp.BitOr; break;
			case Token.Kind.IsEqualOperator: op = IrBinaryOp.Equal; break;
			case Token.Kind.NotEqualOperator: op = IrBinaryOp.NotEqual; break;
			case Token.Kind.LessThanOperator: op = IrBinaryOp.Less; break;
			case Token.Kind.LessThanOrEqualOperator: op = IrBinaryOp.LessEqual; break;
			case Token.Kind.GreaterThanOperator: op = IrBinaryOp.Greater; break;
			case Token.Kind.GreaterThanOrEqualOperator: op = IrBinaryOp.GreaterEqual; break;
			default: throw unsupported("assignment as value");
		}

		var a = this.lowerValue(oper.nodeA);
		if (containsCall(oper.nodeB) && !this.isStable(a)) a = this.spill(a);
		var b = this.lowerValue(oper.nodeB);
		var type = this.lowerType(this.typeOf(oper));

		if (op != IrBinaryOp.Equal && op != IrBinaryOp.NotEqual) return IrValue.binary(op, a, b, type);

		// Trait references are compared by the instance they refer to. A weak one is compared as a weak reference, below.
		if (a.type.kind != IrTypeKind.Weak && b.type.kind != IrTypeKind.Weak)
		{
			if (a.type.kind == IrTypeKind.Trait && a.kind != IrValueKind.Nil) a = IrValue.unary(IrUnaryOp.TraitPointer, a, voidPointerType);
			if (b.type.kind == IrTypeKind.Trait && b.kind != IrValueKind.Nil) b = IrValue.unary(IrUnaryOp.TraitPointer, b, voidPointerType);
			if (a.kind == IrValueKind.Nil && a.type.kind == IrTypeKind.Trait) a = IrValue.ofNil(voidPointerType);
			if (b.kind == IrValueKind.Nil && b.type.kind == IrTypeKind.Trait) b = IrValue.ofNil(voidPointerType);
		}

		// A `struct` or `piece` without `==` is compared field by field.
		if (a.type.kind == IrTypeKind.Struct && b.type.kind == IrTypeKind.Struct)
		{
			var comparedType = this.typeOf(oper.nodeA);
			if (comparedType != null && TypeDefine.comparesByFields(comparedType))
			{
				var sameFields = this.lowerFieldEquality(comparedType, this.placeOf(a), this.placeOf(b), type);
				return op == IrBinaryOp.Equal ? sameFields : IrValue.unary(IrUnaryOp.Not, sameFields, type);
			}
		}

		var aNil = a.kind == IrValueKind.Nil;
		var bNil = b.kind == IrValueKind.Nil;

		if (a.type.kind == IrTypeKind.Weak || b.type.kind == IrTypeKind.Weak)
		{
			IrValue same;
			if (aNil || bNil)
			{
				// A weak reference equals `nil` when it is no longer valid.
				same = IrValue.unary(IrUnaryOp.Not, IrValue.unary(IrUnaryOp.WeakIsValid, aNil ? b : a, type), type);
			}
			else
			{
				var weak = a.type.kind == IrTypeKind.Weak ? a.type : b.type;
				same = IrValue.binary(IrBinaryOp.WeakEqual, this.coerce(a, weak), this.coerce(b, weak), type);
			}
			return op == IrBinaryOp.Equal ? same : IrValue.unary(IrUnaryOp.Not, same, type);
		}

		if (aNil || bNil)
		{
			// Comparing an optional borrow with `nil` tests the borrow itself.
			if (aNil) b = borrowOf(b);
			else a = borrowOf(a);
		}
		else if (a.type.kind == IrTypeKind.Pointer && b.type.kind == IrTypeKind.Pointer)
		{
			var upcast = this.coerce(a, b.type);
			if (upcast != a) a = upcast;
			else b = this.coerce(b, a.type);
		}
		return IrValue.binary(op, a, b, type);
	}

	private static IrValue borrowOf(IrValue value)
	{
		if (value.type.kind == IrTypeKind.Pointer) return value;
		if (value.kind == IrValueKind.Read && value.place!.kind == IrPlaceKind.Target) return value.place.value!;
		return value;
	}

	private static bool isAggregateConversion(TypeName? source, TypeName target)
	{
		var sourceDefine = source?.getTypeDefine();
		var targetDefine = target.getTypeDefine();
		return AutoCastAttribute.allows(source, target) && sourceDefine?.isStruct() == true && targetDefine?.isStruct() == true &&
			!sourceDefine.hasAttribute<CAttribute>() && !targetDefine.hasAttribute<CAttribute>() && !target.hasPointerMarks();
	}

	private IrValue lowerAggregateConversion(Node source, TypeName sourceName, TypeName targetName)
	{
		var sourceLayout = MemoryLayout.resolve(sourceName);
		var targetLayout = MemoryLayout.resolve(targetName);
		if (sourceLayout.size != targetLayout.size || sourceLayout.alignment != targetLayout.alignment)
			throw new Compiler.Error($"Aggregate `@autoCast` requires equal size and alignment: {targetName.token.toError()}" + Compiler.guide("autoCast"));

		return IrValue.reinterpret(this.lowerValue(source), this.lowerType(targetName));
	}

	private IrValue lowerCast(BinaryOperator oper)
	{
		var targetName = this.typeOf(oper.nodeB);
		if (targetName == null) throw unsupported("cast target");
		var sourceName = this.typeOf(oper.nodeA);
		if (isAggregateConversion(sourceName, targetName)) return this.lowerAggregateConversion(oper.nodeA, sourceName!, targetName);
		var targetDefine = targetName.getTypeDefine();
		if (targetDefine != null && targetDefine.isPointerWhenPassed() != targetDefine.isPointerWhenMember() && !targetName.hasPointerMarks())
			throw unsupported("cast to inline owner");

		var target = this.lowerType(targetName);
		var source = this.lowerValue(oper.nodeA);
		if (target.kind == IrTypeKind.Pointer) source = borrowOf(source);
		// A cast takes its operand as written. A place of the pointee's own type, such as an element, yields its address.
		if (target.kind == IrTypeKind.Pointer && source.kind == IrValueKind.Read && source.type.kind != IrTypeKind.Pointer &&
			IrType.same(source.type, target.target!))
		{
			return this.addressOf(source.place!);
		}
		if (source.kind == IrValueKind.Nil) return IrValue.ofNil(target);
		return IrType.same(source.type, target) && !dropsConst(source.type, target) ? source : IrValue.cast(source, target);
	}

	// `const` does not change the representation, but C needs a cast to drop it from what a pointer refers to.
	private static bool dropsConst(IrType from, IrType to)
	{
		while (from.kind == IrTypeKind.Pointer && to.kind == IrTypeKind.Pointer)
		{
			from = from.target!;
			to = to.target!;
			if (from.isConst && !to.isConst) return true;
		}
		return false;
	}

	// `a ?? b`: `b` is evaluated only when `a` is `nil` or a stale weak reference.
	private IrValue lowerNilHandler(BinaryOperator oper)
	{
		var typeName = this.typeOf(oper);
		var type = this.lowerType(typeName);
		var exits = FailHandler.isExit(oper.nodeB);
		if (BinaryOperator.isBoolType(this.typeOf(oper.nodeA)))
		{
			// On a `Bool`, the fallback runs when the left side is false.
			var truth = this.spill(this.lowerTruth(oper.nodeA));
			var chosenBool = IrPlace.ofLocal(this.function.addTemporary(type));
			this.statements.Add(IrStatement.assign(chosenBool, truth));

			var enclosingBool = this.statements;
			var whenFalse = new List<IrStatement>();
			this.statements = whenFalse;
			if (exits) this.lowerStatement(oper.nodeB);
			else this.lowerStore(chosenBool, oper.nodeB, typeName, true);
			this.statements = enclosingBool;

			this.statements.Add(IrStatement.branch(IrValue.unary(IrUnaryOp.Not, truth, this.boolType()), whenFalse, null));
			return IrValue.read(chosenBool);
		}

		var first = this.lowerValue(oper.nodeA);
		if (first.type.kind != IrTypeKind.Weak && first.type.kind != IrTypeKind.Pointer && first.type.kind != IrTypeKind.Trait)
		{
			// An optional borrow of an inline value: the test and the choice are made on the borrows.
			var borrow = borrowOf(first);
			if (borrow.type.kind != IrTypeKind.Pointer) throw unsupported("`??` on an inline optional");
			borrow = this.spill(borrow);
			var chosen = IrPlace.ofLocal(this.function.addTemporary(borrow.type));
			this.statements.Add(IrStatement.assign(chosen, borrow));

			var enclosing = this.statements;
			var fallback = new List<IrStatement>();
			this.statements = fallback;
			if (exits) this.lowerStatement(oper.nodeB);
			else fallback.Add(IrStatement.assign(chosen, this.coerce(this.lowerValue(oper.nodeB), borrow.type)));
			this.statements = enclosing;

			var isNil = IrValue.binary(IrBinaryOp.Equal, borrow, IrValue.ofNil(borrow.type), this.boolType());
			this.statements.Add(IrStatement.branch(isNil, fallback, null));
			return IrValue.read(IrPlace.ofTarget(IrValue.read(chosen)));
		}
		var a = this.spill(first);

		IrValue isInvalid;
		if (a.type.kind == IrTypeKind.Weak)
			isInvalid = IrValue.unary(IrUnaryOp.Not, IrValue.unary(IrUnaryOp.WeakIsValid, a, this.boolType()), this.boolType());
		else if (a.type.kind == IrTypeKind.Pointer)
			isInvalid = IrValue.binary(IrBinaryOp.Equal, a, IrValue.ofNil(a.type), this.boolType());
		else if (a.type.kind == IrTypeKind.Trait)
			isInvalid = IrValue.binary(IrBinaryOp.Equal, IrValue.unary(IrUnaryOp.TraitPointer, a, voidPointerType), IrValue.ofNil(voidPointerType), this.boolType());
		else
			throw unsupported("`??` on an inline optional");

		var result = IrPlace.ofLocal(this.function.addTemporary(type));
		this.statements.Add(IrStatement.assign(result, this.coerce(a, type)));

		var outer = this.statements;
		var body = new List<IrStatement>();
		this.statements = body;
		if (exits) this.lowerStatement(oper.nodeB);
		else this.lowerStore(result, oper.nodeB, typeName, true);
		this.statements = outer;

		this.statements.Add(IrStatement.branch(isInvalid, body, null));
		return IrValue.read(result);
	}

	// The shared "is valid" test: a weak reference is valid while its target lives.
	private IrValue lowerTruth(Node node)
	{
		var value = this.lowerValue(node);
		if (value.type.kind == IrTypeKind.Weak) return IrValue.unary(IrUnaryOp.WeakIsValid, value, this.boolType());
		if (value.type.kind == IrTypeKind.Trait) return IrValue.binary(IrBinaryOp.NotEqual, IrValue.unary(IrUnaryOp.TraitPointer, value, voidPointerType), IrValue.ofNil(voidPointerType), this.boolType());
		return value;
	}

	private IrValue lowerShortCircuit(BinaryOperator oper)
	{
		var isAnd = oper.token.kind == Token.Kind.AndKeyword;
		var type = this.lowerType(this.typeOf(oper));
		var a = this.lowerTruth(oper.nodeA);

		if (!containsCall(oper.nodeB))
		{
			return IrValue.binary(isAnd ? IrBinaryOp.And : IrBinaryOp.Or, a, this.lowerTruth(oper.nodeB), type);
		}

		// The right side needs statements, and they must only run when the left side does not decide.
		var result = IrPlace.ofLocal(this.function.addTemporary(type));
		this.statements.Add(IrStatement.assign(result, IrValue.binary(IrBinaryOp.NotEqual, a, IrValue.ofInteger(0, type), type)));

		var outer = this.statements;
		var body = new List<IrStatement>();
		this.statements = body;
		var b = this.lowerTruth(oper.nodeB);
		body.Add(IrStatement.assign(result, IrValue.binary(IrBinaryOp.NotEqual, b, IrValue.ofInteger(0, type), type)));
		this.statements = outer;

		var test = IrValue.read(result);
		if (!isAnd) test = IrValue.unary(IrUnaryOp.Not, test, type);
		this.statements.Add(IrStatement.branch(test, body, null));
		return IrValue.read(result);
	}

	// --- Calls

	// A function of a `@flags` enum. Each is integer operations on the set, written where the call is.
	private IrValue? lowerFlagsCall(Call call, IrPlace? result, bool needValue)
	{
		var op = call.funcDefine!.flagsOp;
		var owner = (TypeDefine)call.funcDefine.ownDefine!;
		var type = this.namedType(owner, null);
		if (op == FlagsOp.Empty)
		{
			var empty = IrValue.ofInteger(0, type);
			if (result == null) return needValue ? empty : null;
			this.statements.Add(IrStatement.assign(result, empty));
			return needValue ? IrValue.read(result) : null;
		}
		var meNode = call.node.findMeNode() ?? throw unsupported("flags call without a receiver");
		var count = call.arguments == null ? 0 : call.arguments.Length;

		if (Flags.writes(op))
		{
			if (needValue) throw unsupported("void call as value");
			var place = this.lowerPlace(meNode);
			IrValue changed;
			if (op == FlagsOp.Clear) changed = IrValue.ofInteger(0, type);
			else
			{
				if (count != (op == FlagsOp.Set ? 2 : 1)) throw unsupported("argument count");
				var bits = this.coerce(this.lowerValue(call.arguments![0]), type);
				if (!this.isStable(bits)) bits = this.spill(bits);
				var held = IrValue.read(place);
				if (op == FlagsOp.Set)
				{
					// `state.set(bits, on)`: `on(bits)` when `on` is true, and `off(bits)` when it is not.
					var test = this.lowerValue(call.arguments![1]);
					var outer = this.statements;
					var whenOn = new List<IrStatement>();
					var whenOff = new List<IrStatement>();
					whenOn.Add(IrStatement.assign(place, IrValue.cast(IrValue.binary(IrBinaryOp.BitOr, held, bits, type), type)));
					whenOff.Add(IrStatement.assign(place, IrValue.cast(IrValue.binary(IrBinaryOp.BitAnd, held, IrValue.unary(IrUnaryOp.BitNot, bits, type), type), type)));
					outer.Add(IrStatement.branch(test, whenOn, whenOff));
					return null;
				}
				switch (op)
				{
					case FlagsOp.On: changed = IrValue.binary(IrBinaryOp.BitOr, held, bits, type); break;
					case FlagsOp.Off: changed = IrValue.binary(IrBinaryOp.BitAnd, held, IrValue.unary(IrUnaryOp.BitNot, bits, type), type); break;
					default: changed = IrValue.binary(IrBinaryOp.BitXor, held, bits, type); break;
				}
				changed = IrValue.cast(changed, type);
			}
			this.statements.Add(IrStatement.assign(place, changed));
			return null;
		}

		var boolean = this.boolType();
		var set = this.coerce(this.lowerValue(meNode), type);
		IrValue answer;
		if (op == FlagsOp.IsEmpty) answer = IrValue.binary(IrBinaryOp.Equal, set, IrValue.ofInteger(0, type), boolean);
		else if (op == FlagsOp.IsFull)
		{
			var all = (System.Numerics.BigInteger.One << Flags.valueCount(owner)) - 1;
			answer = IrValue.binary(IrBinaryOp.Equal, set, IrValue.ofInteger(all, type), boolean);
		}
		else
		{
			if (count != 1) throw unsupported("argument count");
			if (containsCall(call.arguments![0]) && !this.isStable(set)) set = this.spill(set);
			var bits = this.coerce(this.lowerValue(call.arguments![0]), type);
			if (op == FlagsOp.Has && !this.isStable(bits)) bits = this.spill(bits); // Read twice.
			var shared = IrValue.binary(IrBinaryOp.BitAnd, set, bits, type);
			if (op == FlagsOp.Has) answer = IrValue.binary(IrBinaryOp.Equal, shared, bits, boolean);
			else answer = IrValue.binary(IrBinaryOp.NotEqual, shared, IrValue.ofInteger(0, type), boolean);
		}
		if (result != null)
		{
			this.statements.Add(IrStatement.assign(result, answer));
			return needValue ? IrValue.read(result) : null;
		}
		return needValue ? answer : null;
	}

	private IrValue? lowerCall(Call call, IrPlace? result, bool needValue, bool fresh = false)
	{
		if (call.funcDefine == null) throw unsupported("unresolved call");
		if (call.heldNode != null && !this.heldValues.ContainsKey(call.heldNode))
		{
			// The swizzle of a computed value: compute it once, and let each letter read what is held.
			var heldNode = call.heldNode;
			this.heldValues[heldNode] = this.spill(this.lowerValue(heldNode));
			var swizzled = this.lowerCall(call, result, needValue, fresh);
			this.heldValues.Remove(heldNode);
			return swizzled;
		}
		if (call.isIteratorCall) throw unsupported("special call");
		if (call.funcDefine.flagsOp != FlagsOp.None) return this.lowerFlagsCall(call, result, needValue);
		if (call.concatOperands != null) return this.lowerTextConcat(call, result, needValue, fresh);
		if (call.baseInitOwner != null)
		{
			if (needValue) throw unsupported("base initializer as value");
			this.lowerBaseInit(call, call.baseInitOwner);
			return null;
		}
		var context = this.bound(call.getGenericContextTypeName());
		if (call == this.aspectCall)
		{
			var slot = this.aspectSlot!;
			this.aspectCall = null;
			this.lowerInvokeIn(call.funcDefine, null, call.arguments, null, false, slot, context, call.valueSpecialization, site: call);
			return null;
		}
		if ((needValue || initReports(call.funcDefine)) && isInlineInit(call.funcDefine))
		{
			var built = this.lowerConstruct(call, result, fresh, context);
			if (built != null) return built;
		}
		if (initReports(call.funcDefine) && !((TypeDefine)call.funcDefine.ownDefine!).isHeapType()) throw unsupported("fallible init call");
		var callee = this.constrainedCallee(call, ref context);
		return this.lowerInvokeIn(callee, call.node.findMeNode(), call.arguments, result, needValue, null, context, call.valueSpecialization, false, fresh, call);
	}

	// A call through a constraint names a function of the trait. The function that runs is the one that
	// implements it for the type the parameter is bound to in the specialization being written.
	private FuncDefine constrainedCallee(Call call, ref TypeName? context)
	{
		var declared = call.funcDefine!;
		if (declared.ownDefine is not TypeDefine trait || !trait.isTrait()) return declared;

		var receiver = call.node.findMeNode() ?? throw unsupported("trait call without a receiver");
		var type = this.typeOf(receiver);
		var define = type?.getTypeDefine();
		define = define?.getTypeDefine() ?? define;
		if (define == trait) return declared; // A binding of the trait: the function it declares calls through the table.
		var impl = define?.findTraitImpl(trait);
		if (impl == null || !impl.functions.TryGetValue(declared, out var target))
			throw unsupported($"`{declared.nameToken.toText()}` of the trait `{trait.nameToken.toText()}` for `{define?.nameToken.toText()}`");
		context = type;
		return target;
	}

	// An `init` of a type stored inline, which has an `__init` that builds into storage the caller provides.
	private static bool isInlineInit(FuncDefine callee)
	{
		if (callee.keyToken.kind != Token.Kind.InitKeyword || callee.isAlias) return false;
		if (callee.ownDefine is not TypeDefine owner) return false;
		if (owner.isHeapType() || owner.isPointerWhenMember()) return false;
		if (callee.hasAttribute<CAttribute>()) return false;
		return callee.definition is CodeScope;
	}

	// Builds an inline value where it will live: directly in `result` when that is fresh, otherwise in a
	// temporary that is committed afterwards, so the old value stays readable while the arguments are evaluated.
	private IrValue? lowerConstruct(Call call, IrPlace? result, bool fresh, TypeName? context)
	{
		var callee = call.funcDefine!;
		var typeName = callee.getTypeName();
		if (typeName == null || callee.returnDefine == null) return null;
		typeName = this.names.calleeType(typeName, callee, context, call.valueSpecialization);
		if (callee.returnDefine.isIndirectRef(typeName)) return null;
		var type = this.lowerType(typeName);
		if (type.kind != IrTypeKind.Struct && type.kind != IrTypeKind.Union) return null;

		var destination = result;
		if (destination == null || !fresh || !IrType.same(destination.type, type))
			destination = IrPlace.ofLocal(this.function.addTemporary(type));

		this.lowerInvokeIn(callee, null, call.arguments, null, false, IrValue.addressOf(destination), context, call.valueSpecialization, site: call);
		var value = IrValue.read(destination);
		if (result == null || destination == result) return value;
		this.statements.Add(IrStatement.assign(result, this.coerce(value, result.type)));
		return IrValue.read(result);
	}

	// `me.base(args)` inside an `init`: a `memory` type allocates through its base, other types initialize their base part.
	// `me(args)` runs another `init` of the same type.
	private void lowerBaseInit(Call call, TypeDefine owner)
	{
		if (this.meVariable == null) throw unsupported("base receiver");
		var me = IrPlace.ofLocal(this.meVariable);
		var context = this.bound(call.getGenericContextTypeName());

		if (owner.isMemory())
		{
			var allocated = this.lowerInvokeIn(call.funcDefine!, null, call.arguments, null, true, null, context, call.valueSpecialization)!;
			this.statements.Add(IrStatement.assign(me, IrValue.cast(allocated, me.type)));
			return;
		}

		// `me(args)`: another `init` of the same type runs on the same storage.
		if (call.isDelegatingInit)
		{
			if (me.type.kind != IrTypeKind.Pointer) throw unsupported("delegating initializer");
			this.lowerInvokeIn(call.funcDefine!, null, call.arguments, null, false, IrValue.read(me), context, call.valueSpecialization, site: call);
			return;
		}

		var baseDefine = owner.getBaseDefine();
		if (baseDefine == null || me.type.kind != IrTypeKind.Pointer) throw unsupported("base initializer");
		var basePart = IrPlace.ofField(IrPlace.ofTarget(IrValue.read(me)), baseField, this.namedType(baseDefine, context));
		this.lowerInvokeIn(call.funcDefine!, null, call.arguments, null, false, IrValue.addressOf(basePart), context, call.valueSpecialization, site: call);
	}

	// The concrete type a generic `owner` is used as when the receiver's type derives from it.
	private TypeName? baseContext(TypeDefine owner, TypeName? context)
	{
		if (context == null) return null;
		var define = context.getTypeDefine();
		define = define?.getTypeDefine() ?? define;
		if (define == null || define == owner || define is GenericDefine) return context;
		if (define.getBaseDepth(owner) <= 0) return context;

		TypeName? name = null;
		if (context.genericArgs != null) name = context;
		while (define != owner)
		{
			var baseDefine = define.getBaseDefine()!;
			TypeName? baseName = null;
			if (baseDefine.isGeneric())
			{
				baseName = define.getBaseTypeName();
				if (baseName == null) return context;
				if (name != null) baseName = baseName.substituteGenerics(name);
				else baseName = this.bound(baseName);
			}
			define = baseDefine;
			name = baseName;
		}
		if (name == null) return context;
		return name;
	}

	// A call whose generic context is its receiver, such as an operator.
	private IrValue? lowerInvoke(FuncDefine callee, Node? meNode, Node[]? argumentNodes, IrPlace? result, bool needValue, IrValue? basePart)
	{
		var context = meNode == null ? null : this.typeOf(meNode);
		return this.lowerInvokeIn(callee, meNode, argumentNodes, result, needValue, basePart, context, null, true);
	}

	// Receiver, then arguments, left to right, each evaluated once. Returns the result when `needValue` is set.
	// With `basePart` set, the call runs the callee's `__init` on that storage.
	// `context` is the concrete type a generic owner is used as; `values` are the callee's specialization arguments.
	// `copyReceiver` gives an operator its own copy of a struct receiver: operators build their result in `me`.
	// `fresh` says `result` holds nothing yet, so a callee with a hidden destination may build directly in it.
	// A fresh text lent to a borrowing parameter lives in a temporary until the call has returned.
	private IrValue? lowerInvokeIn(FuncDefine callee, Node? meNode, Node[]? argumentNodes, IrPlace? result, bool needValue, IrValue? basePart, TypeName? context, Generic[]? values, bool copyReceiver = false, bool fresh = false, Call? site = null)
	{
		var mark = this.pendingTexts.Count;
		var value = this.lowerInvokeCore(callee, meNode, argumentNodes, result, needValue, basePart, context, values, copyReceiver, fresh, site);
		if (this.pendingTexts.Count > mark)
		{
			this.lowerPendingTextDrops(mark);
			this.pendingTexts.RemoveRange(mark, this.pendingTexts.Count - mark);
		}
		return value;
	}

	private IrValue? lowerInvokeCore(FuncDefine callee, Node? meNode, Node[]? argumentNodes, IrPlace? result, bool needValue, IrValue? basePart, TypeName? context, Generic[]? values, bool copyReceiver, bool fresh, Call? site)
	{
		var isInit = callee.keyToken.kind == Token.Kind.InitKeyword;
		var isFini = callee.keyToken.kind == Token.Kind.FiniKeyword;
		if (callee.keyToken.kind != Token.Kind.FuncKeyword && !isFini && !(isInit && callee.ownDefine is TypeDefine)) throw unsupported("call kind");

		var owner = callee.ownDefine as TypeDefine;
		if (owner != null && owner.isGeneric()) context = this.baseContext(owner, context);
		if (owner != null && owner.isGeneric())
		{
			if (context == null || context.genericArgs == null)
			{
				if (!this.names.isActiveOwner(owner)) throw unsupported("generic owner");
			}
			else
			{
				var contextDefine = context.getTypeDefine();
				contextDefine = contextDefine?.getTypeDefine() ?? contextDefine;
				if (contextDefine != owner) throw unsupported("generic owner context");
			}
		}

		var hasReceiver = callee.meToken != null && !isInit;
		if (hasReceiver != (meNode != null)) throw unsupported("receiver mismatch");

		var returnType = IrType.voidType;
		var isBorrow = false;
		var viaDestination = false;
		var returnTypeName = callee.getTypeName();
		if (basePart == null && returnTypeName != null && callee.returnDefine != null)
		{
			returnTypeName = this.names.calleeType(returnTypeName, callee, context, values);
			returnType = this.lowerType(returnTypeName);
			isBorrow = callee.returnDefine.isIndirectRef(returnTypeName);
			if (isBorrow) returnType = IrType.pointer(returnType);
			viaDestination = returnsThroughDestination(callee, returnTypeName);
		}
		else
		{
			returnTypeName = null;
		}
		var calleeForm = basePart == null ? failureForm(callee, returnTypeName) : FailureForm.None;
		if (basePart != null && initReports(callee)) calleeForm = FailureForm.Direct;
		if (calleeForm == FailureForm.OutParam) viaDestination = true;
		if (needValue && returnType.kind == IrTypeKind.Void) throw unsupported("void call as value");

		var count = argumentNodes == null ? 0 : argumentNodes.Length;
		var fixedCount = callee.getFixedParameterCount();
		if (callee.hasVarArgs() ? count < fixedCount : count != fixedCount) throw unsupported("argument count");

		var nodes = new List<Node>();
		var lowered = new List<IrValue>();

		if (hasReceiver)
		{
			nodes.Add(meNode!);
			var receiver = this.lowerValue(meNode!);
			if (copyReceiver && receiver.type.kind == IrTypeKind.Struct && owner!.isStruct()) receiver = this.spill(receiver);
			lowered.Add(this.coerce(receiver, this.receiverType((TypeDefine)callee.ownDefine!, context)));
		}

		for (int i = 0; i < count; ++i)
		{
			var argument = argumentNodes![i];
			if (i >= fixedCount)
			{
				// A variadic argument is passed as written; C applies its default promotions.
				nodes.Add(argument);
				if (containsCall(argument))
				{
					for (int earlier = 0; earlier < lowered.Count; ++earlier)
					{
						if (!this.isStable(lowered[earlier])) lowered[earlier] = this.spill(lowered[earlier]);
					}
				}
				if (TakeAction.unwrapParentheses(argument) is TextLiteral bareArgument)
				{
					lowered.Add(IrValue.ofText(bareArgument.token.toText(), cStringType));
					continue;
				}
				if (BinaryOperator.isFreshText(argument))
				{
					lowered.Add(this.textCharacters(IrValue.read(this.lowerPendingText(argument))));
					continue;
				}
				var variadic = this.lowerValue(argument);
				var toParam = findToParam(this.typeOf(argument));
				if (this.isTextType(variadic.type)) variadic = this.textCharacters(variadic);
				else if (toParam != null)
				{
					var toParamType = this.lowerType(this.bound(toParam.getTypeName()));
					variadic = IrValue.read(IrPlace.ofField(this.placeOf(variadic), "_" + toParam.nameToken.toText(), toParamType));
				}
				lowered.Add(variadic);
				continue;
			}

			var parameter = callee.parameters![i];
			if (parameter.isSpecializationParameter) continue; // Part of the callee's name, not an argument.
			var typeName = parameter.getTypeName();
			if (typeName != null) typeName = this.names.calleeType(typeName, callee, context, values);
			nodes.Add(argument);

			// A later argument's call must not change what an earlier one already read.
			if (containsCall(argument))
			{
				for (int earlier = 0; earlier < lowered.Count; ++earlier)
				{
					if (!this.isStable(lowered[earlier])) lowered[earlier] = this.spill(lowered[earlier]);
				}
			}

			if (typeName != null && typeName.define == Compiler.cType_Void && !typeName.hasPointerMarks())
			{
				// A bare C `Void` parameter stands for a macro argument and takes the expression as written.
				if (argument.isTypeName())
				{
					var argumentType = this.typeOf(argument);
					this.lowerType(argumentType); // Rejects types this pass cannot spell yet.
					// A generic parameter stands for the storage of one item: a pointer for a heap type, not its allocation.
					var argumentDefine = argument.getTypeDefine();
					var isGenericParameter = argumentDefine is GenericDefine { valueType: null };
					var typeText = isGenericParameter ? this.names.storageSymbol(argumentType!) : this.names.typeSymbol(argumentType!);
					lowered.Add(IrValue.ofSymbol(typeText, IrType.voidType));
				}
				else
				{
					lowered.Add(this.lowerValue(argument));
				}
				continue;
			}

			var isRef = parameter.isIndirectRef(typeName);
			var type = this.lowerType(typeName);
			if (isRef && this.isTextType(type) && BinaryOperator.isFreshText(argument))
			{
				lowered.Add(this.addressOf(this.lowerPendingText(argument)));
				continue;
			}
			// A fresh text lent to a C string parameter: the temporary holds it, and its characters are passed.
			if (!isRef && isCharPointer(type) && BinaryOperator.isFreshText(argument))
			{
				lowered.Add(this.textCharacters(IrValue.read(this.lowerPendingText(argument))));
				continue;
			}
			if (isRef) type = IrType.pointer(type);
			lowered.Add(this.lowerCoerced(argument, isRef ? null : typeName, type));
		}

		if (basePart != null) lowered.Insert(0, basePart);
		var symbol = this.names.calleeSymbol(callee, context, values);
		if (basePart != null) symbol += initSuffix;

		if (viaDestination)
		{
			// Anything but fresh storage is built in a temporary and committed afterwards, so `x = f(x)` stays correct.
			var destination = result;
			if (!needValue || destination == null || !fresh || !IrType.same(destination.type, returnType))
				destination = IrPlace.ofLocal(this.function.addTemporary(returnType));
			lowered.Add(IrValue.addressOf(destination));
			if (calleeForm == FailureForm.OutParam)
			{
				var status = IrPlace.ofLocal(this.function.addTemporary(statusType));
				this.statements.Add(IrStatement.call(symbol, lowered.ToArray(), status));
				this.lowerStatusCheck(IrValue.read(status), callee, site);
			}
			else
			{
				this.statements.Add(IrStatement.call(symbol, lowered.ToArray(), null));
			}
			if (!needValue) return null;
			var built = IrValue.read(destination);
			if (result == null || destination == result) return built;
			this.statements.Add(IrStatement.assign(result, this.coerce(built, result.type)));
			return IrValue.read(result);
		}

		var arguments = lowered.ToArray();
		if (calleeForm != FailureForm.None)
		{
			// The call always lands in a temporary, so a live target keeps its value when the call fails.
			IrValue? item = null;
			switch (calleeForm)
			{
				case FailureForm.Direct:
					var status = IrPlace.ofLocal(this.function.addTemporary(statusType));
					this.statements.Add(IrStatement.call(symbol, arguments, status));
					this.lowerStatusCheck(IrValue.read(status), callee, site);
					break;

				case FailureForm.Result:
					var pair = IrPlace.ofLocal(this.function.addTemporary(this.resultStructType(returnTypeName!)));
					this.statements.Add(IrStatement.call(symbol, arguments, pair));
					var pairStatus = IrValue.read(IrPlace.ofField(pair, resultStatus, statusType));
					this.lowerStatusCheck(pairStatus, callee, site);
					item = IrValue.read(IrPlace.ofField(pair, resultItem, returnType));
					break;

				default:
					var pointer = IrPlace.ofLocal(this.function.addTemporary(returnType));
					this.statements.Add(IrStatement.call(symbol, arguments, pointer));
					if (EffectAnalysis.mayFail(callee))
					{
						var failure = this.failureValue(callee, returnTypeName!, returnType);
						this.lowerFailCheck(IrValue.binary(IrBinaryOp.Equal, IrValue.read(pointer), failure, this.boolType()), callee);
					}
					if (EffectAnalysis.mayFault(callee))
					{
						var faultResult = this.faultValue(callee, returnTypeName!, returnType);
						this.lowerFaultCheck(IrValue.binary(IrBinaryOp.Equal, IrValue.read(pointer), faultResult, this.boolType()), site);
					}
					item = IrValue.read(pointer);
					if (isBorrow) item = IrValue.read(IrPlace.ofTarget(item));
					break;
			}
			if (!needValue || item == null) return null;
			if (result == null) return item;
			this.statements.Add(IrStatement.assign(result, this.coerce(item, result.type)));
			return IrValue.read(result);
		}

		if (!needValue)
		{
			this.statements.Add(IrStatement.call(symbol, arguments, null));
			return null;
		}

		if (result != null && IrType.same(result.type, returnType))
		{
			this.statements.Add(IrStatement.call(symbol, arguments, result));
			return IrValue.read(result);
		}

		var temporary = IrPlace.ofLocal(this.function.addTemporary(returnType));
		this.statements.Add(IrStatement.call(symbol, arguments, temporary));
		var value = IrValue.read(temporary);
		if (isBorrow) value = IrValue.read(IrPlace.ofTarget(value));
		if (result != null)
		{
			this.statements.Add(IrStatement.assign(result, this.coerce(value, result.type)));
			return IrValue.read(result);
		}
		return value;
	}

	// --- Conversions

	private IrValue lowerCoerced(Node source, TypeName? targetTypeName, IrType target)
	{
		if (targetTypeName != null && AutoCastAttribute.allows(this.typeOf(source), targetTypeName))
		{
			var sourceTypeName = this.typeOf(source);
			if (isAggregateConversion(sourceTypeName, targetTypeName)) return this.lowerAggregateConversion(source, sourceTypeName!, targetTypeName);
			return IrValue.cast(this.lowerValue(source), target);
		}
		// A text literal whose target is a C string stays a bare C literal: no record is made for it.
		if (isCharPointer(target) && TakeAction.unwrapParentheses(source) is TextLiteral bare) return IrValue.ofText(bare.token.toText(), cStringType);
		return this.coerce(this.lowerValue(source), target);
	}

	private IrValue spill(IrValue value)
	{
		var temporary = IrPlace.ofLocal(this.function.addTemporary(value.type));
		this.statements.Add(IrStatement.assign(temporary, value));
		return IrValue.read(temporary);
	}

	private IrPlace placeOf(IrValue value)
	{
		if (value.kind == IrValueKind.Read) return value.place!;
		return this.spill(value).place!;
	}

	private IrValue addressOf(IrPlace place)
	{
		var root = place;
		while (root.kind == IrPlaceKind.Field) root = root.parent!;
		if (root.kind == IrPlaceKind.Local) this.addressed.Add(root.local!.name);
		return IrValue.addressOf(place);
	}

	// The IR has no implicit conversions: addresses, upcasts, weak references and numeric changes are all explicit.
	private IrValue coerce(IrValue value, IrType target)
	{
		if (value.kind == IrValueKind.Nil) return IrValue.ofNil(target);
		if (IrType.same(value.type, target)) return value;

		if (target.kind == IrTypeKind.Weak)
		{
			var toTrait = target.target!.kind == IrTypeKind.Trait;
			if (value.type.kind == IrTypeKind.Weak)
			{
				// A weak reference of an implementing type keeps its generation and gains the table.
				if (toTrait && value.type.target!.kind == IrTypeKind.Struct) return IrValue.traitFrom(value, this.tableSymbol(value.type.target, target.target), target);
				return value;
			}
			if (toTrait) return IrValue.unary(IrUnaryOp.WeakFrom, this.coerce(value, target.target), target);
			return IrValue.unary(IrUnaryOp.WeakFrom, borrowOf(value), target);
		}

		if (value.type.kind == IrTypeKind.Weak)
		{
			value = IrValue.unary(IrUnaryOp.WeakPointer, value, strongType(value.type));
			if (IrType.same(value.type, target)) return value;
		}

		var from = value.type;
		if (target.kind == IrTypeKind.Trait && from.kind == IrTypeKind.Pointer)
		{
			// An instance becomes a trait reference with the table of its own type.
			var instance = value;
			if (from.target!.kind == IrTypeKind.Pointer) instance = IrValue.read(IrPlace.ofTarget(value));
			if (IrType.same(instance.type.target!, target)) return IrValue.read(IrPlace.ofTarget(instance));
			if (instance.type.target!.kind != IrTypeKind.Struct) throw unsupported("conversion to a trait");
			return IrValue.traitFrom(instance, this.tableSymbol(instance.type.target, target), target);
		}
		// A value held in place (a `struct` field of an instance) becomes a trait reference to where it is.
		if (target.kind == IrTypeKind.Trait && from.kind == IrTypeKind.Struct && value.kind == IrValueKind.Read)
		{
			return IrValue.traitFrom(this.addressOf(value.place!), this.tableSymbol(from, target), target);
		}

		// A `Text` passed where a C string is expected is its characters; a literal stays a bare C literal.
		if (isCharPointer(target) && (this.isTextType(from) || (from.kind == IrTypeKind.Pointer && this.isTextType(from.target!))))
			return this.textCharacters(value);

		if (target.kind == IrTypeKind.Pointer)
		{
			var pointee = target.target!;
			if (from.kind == IrTypeKind.Pointer)
			{
				var depth = this.baseDepth(from.target!, pointee);
				if (depth > 0) return this.addressOf(this.basePlace(IrPlace.ofTarget(value), depth));
				if (IrType.same(from.target!, target)) return IrValue.read(IrPlace.ofTarget(value));
				// A borrow of storage that itself holds a pointer.
				if (IrType.same(from, pointee) && value.kind == IrValueKind.Read) return this.addressOf(value.place!);
				return value; // C converts between pointer types, such as to and from `void*`.
			}

			if (IrType.same(from, pointee)) return this.addressOf(this.placeOf(value));
			var up = this.baseDepth(from, pointee);
			if (up > 0) return this.addressOf(this.basePlace(this.placeOf(value), up));
			// Storage passed where a `void*` is expected goes by address.
			if (pointee.kind == IrTypeKind.Void && value.kind == IrValueKind.Read) return this.addressOf(value.place!);
			return value;
		}

		if (from.kind == IrTypeKind.Pointer)
		{
			if (IrType.same(from.target!, target)) return IrValue.read(IrPlace.ofTarget(value));
			var depth = this.baseDepth(from.target!, target);
			if (depth > 0) return IrValue.read(this.basePlace(IrPlace.ofTarget(value), depth));
			return value;
		}

		var inline = this.baseDepth(from, target);
		if (inline > 0) return IrValue.read(this.basePlace(this.placeOf(value), inline));

		if (from.numeric == IrNumeric.None || target.numeric == IrNumeric.None) return value;

		if (target.numeric == IrNumeric.Decimal)
		{
			if (value.kind == IrValueKind.Decimal) return IrValue.ofDecimal(value.text!, target);
			if (value.kind == IrValueKind.Unary && value.unaryOp == IrUnaryOp.Negate && value.a!.kind == IrValueKind.Decimal)
				return IrValue.unary(IrUnaryOp.Negate, IrValue.ofDecimal(value.a.text!, target), target);
		}
		else if (value.kind == IrValueKind.Integer)
		{
			return IrValue.ofInteger(value.integer, target);
		}

		if (from.numeric == target.numeric && from.size == target.size) return value;
		return IrValue.cast(value, target);
	}

	// What a weak reference gives when it is used: a pointer to the instance, or the trait reference.
	private static IrType strongType(IrType weak)
	{
		return weak.target!.kind == IrTypeKind.Trait ? weak.target : IrType.pointer(weak.target);
	}

	// True while a reference refers to an instance. A trait reference is tested by its instance.
	private IrValue isSetTest(IrValue value)
	{
		if (value.type.kind == IrTypeKind.Trait) value = IrValue.unary(IrUnaryOp.TraitPointer, value, voidPointerType);
		return IrValue.binary(IrBinaryOp.NotEqual, value, IrValue.ofNil(value.type), this.boolType());
	}

	// `me` inside a node: the host, found from the address of the node, which is inline in it.
	private IrValue lowerNodeHost(NodeHost nodeHost)
	{
		var node = this.addressOf(this.placeOf(this.lowerValue(nodeHost.it)));
		var hostType = this.lowerType(nodeHost.host.getTypeName()!);
		if (hostType.kind != IrTypeKind.Pointer) hostType = IrType.pointer(hostType);
		var path = "";
		foreach (var field in nodeHost.path)
		{
			if (path.Length != 0) path += ".";
			path += "_" + field;
		}
		var host = IrValue.hostOf(node, path, hostType);
		// A heap host is used through its pointer; an inline one (a `piece`) as the value it points at.
		if (nodeHost.host.isStoreHeap()) return host;
		return IrValue.read(IrPlace.ofTarget(host));
	}

	// The owner of an `all` loop's row: the instance from the entity type's array, with the table the row holds.
	private IrValue lowerAllOwner(AllOwner owner)
	{
		var arrayAddress = IrValue.reinterpret(this.lowerValue(owner.owners), IrType.pointer(IrType.pointer(voidPointerType)));
		var array = IrValue.read(IrPlace.ofTarget(arrayAddress));
		var instance = IrValue.read(IrPlace.ofElement(array, this.lowerValue(owner.index), voidPointerType));
		if (owner.offset != null)
		{
			// The node above, inside the instance. Where no node implements the trait the table is nil and so is the reference.
			var table = this.spill(this.lowerValue(owner.table));
			var bytes = IrValue.reinterpret(instance, IrType.pointer(charType));
			var node = IrValue.reinterpret(this.addressOf(IrPlace.ofElement(bytes, this.lowerValue(owner.offset), charType)), voidPointerType);
			var traitType = this.lowerType(owner.trait);
			var result = this.function.addTemporary(traitType);
			this.statements.Add(IrStatement.assign(IrPlace.ofLocal(result), IrValue.ofNil(traitType)));
			var found = new List<IrStatement>();
			found.Add(IrStatement.assign(IrPlace.ofLocal(result), IrValue.traitFromTable(node, table, traitType)));
			this.statements.Add(IrStatement.branch(IrValue.binary(IrBinaryOp.NotEqual, IrValue.reinterpret(table, voidPointerType), IrValue.ofNil(voidPointerType), this.boolType()), found, null));
			return IrValue.read(IrPlace.ofLocal(result));
		}
		return IrValue.traitFromTable(instance, this.lowerValue(owner.table), this.lowerType(owner.trait));
	}

	// The end of a pass through an `all` loop's body (see `AllAdvance`).
	// --- `all ... by`
	//
	// The loop, already rewritten into plain loops over the rows of each entity type, becomes a function of its
	// own. Every worker runs all of it, and each takes the pieces of rows that are its: piece `p` of a type's
	// rows belongs to slice `p % slices`. What the body reads of the function around it is reached through a
	// pointer, which holds while that function waits for the loop.

	private AllAction? sliceLoop;
	private IrLocal sliceLocal = null!;
	private IrLocal slicesLocal = null!;
	private IrLocal pieceLocal = null!; // The rows in one piece.
	private IrLocal pieceEndLocal = null!; // The end of the piece being worked on.
	private IrLocal? pieceGiven; // The piece size written in the header, read in the function around the loop.

	private void lowerByLoop(AllAction all)
	{
		if (this.sliceLoop != null) throw new Compiler.Error($"An `all ... by` loop inside another is not supported: {all.byToken.toError()}" + Compiler.guide("by"));
		if (this.expansion != null) throw new Compiler.Error($"An `all ... by` loop in an iterator is not supported yet: {all.byToken.toError()}");

		var around = this.function;
		var size = this.sizeType();

		this.pieceGiven = null;
		if (all.by != null)
		{
			this.pieceGiven = around.addTemporary(size);
			this.statements.Add(IrStatement.assign(IrPlace.ofLocal(this.pieceGiven), this.coerce(this.lowerValue(all.by), size)));
		}

		var outerCount = around.locals.Count;
		var worker = new IrFunction($"{around.name}__by{around.outlined.Count}", IrType.voidType);
		worker.isLocal = false;
		worker.token = all.byToken;
		worker.externs = around.externs;
		var context = worker.addParameter("ez_context", IrType.pointer(voidPointerType));
		this.sliceLocal = worker.addParameter("ez_slice", size);
		this.slicesLocal = worker.addParameter("ez_slices", size);
		this.pieceLocal = around.addLocal($"ez_piece{around.outlined.Count}", size);
		this.pieceEndLocal = around.addLocal($"ez_pieceEnd{around.outlined.Count}", size);

		var outer = this.statements;
		var outerLoops = new List<int>(this.loops);
		var outerAdvances = new List<AllAdvance?>(this.loopAdvances);
		var body = new List<IrStatement>();
		this.statements = body;
		this.loops.Clear();
		this.loopAdvances.Clear();
		this.sliceLoop = all;

		if (this.pieceGiven != null) body.Add(IrStatement.call("Ez_all_given", new[] { IrValue.read(IrPlace.ofLocal(this.pieceGiven)) }, IrPlace.ofLocal(this.pieceLocal)));
		else body.Add(IrStatement.assign(IrPlace.ofLocal(this.pieceLocal), IrValue.ofInteger(1, size)));
		body.Add(IrStatement.assign(IrPlace.ofLocal(this.pieceEndLocal), IrValue.ofInteger(0, size)));
		this.lowerScope(all.definition);

		this.sliceLoop = null;
		this.statements = outer;
		this.loops.Clear();
		this.loops.AddRange(outerLoops);
		this.loopAdvances.Clear();
		this.loopAdvances.AddRange(outerAdvances);

		// What the body declared moves with it.
		var own = new HashSet<IrLocal>();
		for (var i = outerCount; i < around.locals.Count; ++i) own.Add(around.locals[i]);
		worker.locals.AddRange(around.locals.GetRange(outerCount, around.locals.Count - outerCount));
		around.locals.RemoveRange(outerCount, around.locals.Count - outerCount);
		foreach (var parameter in worker.parameters) own.Add(parameter);

		var labels = new HashSet<int>();
		collectLabels(body, labels);
		var captured = new List<IrLocal>();
		var pointers = new Dictionary<IrLocal, IrLocal>();
		this.outline(body, own, labels, captured, pointers, worker, all);

		var prologue = new List<IrStatement>();
		for (var i = 0; i < captured.Count; ++i)
		{
			var entry = IrPlace.ofElement(IrValue.read(IrPlace.ofLocal(context)), IrValue.ofInteger(i, size), voidPointerType);
			var pointer = pointers[captured[i]];
			prologue.Add(IrStatement.assign(IrPlace.ofLocal(pointer), IrValue.cast(IrValue.read(entry), pointer.type)));
		}
		worker.body.AddRange(prologue);
		worker.body.AddRange(body);
		around.outlined.Add(worker);

		// `context = Ez_all_context(n)`, an address in each entry, `Ez_all_run(worker, context)`.
		var contextType = IrType.pointer(voidPointerType);
		var held = IrPlace.ofLocal(around.addTemporary(contextType));
		this.statements.Add(IrStatement.call("Ez_all_context", new[] { IrValue.ofInteger(captured.Count, size) }, held));
		for (var i = 0; i < captured.Count; ++i)
		{
			var entry = IrPlace.ofElement(IrValue.read(held), IrValue.ofInteger(i, size), voidPointerType);
			this.statements.Add(IrStatement.assign(entry, IrValue.cast(IrValue.addressOf(IrPlace.ofLocal(captured[i])), voidPointerType)));
		}
		this.statements.Add(IrStatement.call("Ez_all_run", new[] { IrValue.ofSymbol(worker.name, voidPointerType), IrValue.read(held) }, null));
	}

	// Before a loop over the rows of one entity type: no piece is being worked on, and `by *` picks its size.
	private void lowerSliceStart(AllAdvance advance)
	{
		var size = this.sizeType();
		this.statements.Add(IrStatement.assign(IrPlace.ofLocal(this.pieceEndLocal), IrValue.ofInteger(0, size)));
		if (this.pieceGiven != null) return;
		var count = IrValue.cast(this.lowerValue(advance.count), size);
		this.statements.Add(IrStatement.call("Ez_all_piece", new[] { count, IrValue.read(IrPlace.ofLocal(this.slicesLocal)) }, IrPlace.ofLocal(this.pieceLocal)));
	}

	// At the start of a pass: `if index >= pieceEnd { p = index / piece; if p % slices != slice { index = (p + 1) * piece; continue } pieceEnd = (p + 1) * piece }`
	private void lowerSliceFilter(AllAdvance advance)
	{
		var size = this.sizeType();
		var truth = this.boolType();
		var index = this.placeOf(this.lowerValue(advance.index));
		var row = IrValue.cast(IrValue.read(index), size);
		var piece = IrValue.read(IrPlace.ofLocal(this.pieceLocal));
		var pieceEnd = IrPlace.ofLocal(this.pieceEndLocal);

		var number = IrPlace.ofLocal(this.function.addTemporary(size));
		var next = IrValue.binary(IrBinaryOp.Multiply, IrValue.binary(IrBinaryOp.Add, IrValue.read(number), IrValue.ofInteger(1, size), size), piece, size);
		var others = new List<IrStatement>();
		others.Add(IrStatement.assign(index, IrValue.cast(next, index.type)));
		others.Add(IrStatement.next());

		var find = new List<IrStatement>();
		find.Add(IrStatement.assign(number, IrValue.binary(IrBinaryOp.Divide, row, piece, size)));
		var owner = IrValue.binary(IrBinaryOp.Modulo, IrValue.read(number), IrValue.read(IrPlace.ofLocal(this.slicesLocal)), size);
		find.Add(IrStatement.branch(IrValue.binary(IrBinaryOp.NotEqual, owner, IrValue.read(IrPlace.ofLocal(this.sliceLocal)), truth), others, null));
		find.Add(IrStatement.assign(pieceEnd, next));

		this.statements.Add(IrStatement.branch(IrValue.binary(IrBinaryOp.GreaterEqual, row, IrValue.read(pieceEnd), truth), find, null));
	}

	private static void collectLabels(List<IrStatement>? statements, HashSet<int> labels)
	{
		if (statements == null) return;
		foreach (var statement in statements)
		{
			if (statement.kind == IrStatementKind.Loop || statement.kind == IrStatementKind.Block) labels.Add(statement.label);
			collectLabels(statement.body, labels);
			collectLabels(statement.elseBody, labels);
			if (statement.cases != null)
			{
				foreach (var switchCase in statement.cases) collectLabels(switchCase.body, labels);
			}
		}
	}

	// Rewrites the statements of a `by` loop for the function they move to: a local of the function around the
	// loop is reached through a pointer.
	private void outline(List<IrStatement>? statements, HashSet<IrLocal> own, HashSet<int> labels, List<IrLocal> captured, Dictionary<IrLocal, IrLocal> pointers, IrFunction worker, AllAction all)
	{
		if (statements == null) return;
		foreach (var statement in statements)
		{
			if (statement.kind == IrStatementKind.Return || (statement.kind == IrStatementKind.Break && !labels.Contains(statement.label)))
			{
				var where = statement.token != null ? statement.token.Value.toError() : all.byToken.toError();
				throw new Compiler.Error($"The body of an `all ... by` loop runs on other threads, so nothing in it leaves the function around the loop: no `return`, and no `fail` or `fault` that is not handled in the body: {where}" + Compiler.guide("by"));
			}
			if (statement.place != null) statement.place = this.outlinePlace(statement.place, own, captured, pointers, worker);
			if (statement.value != null) statement.value = this.outlineValue(statement.value, own, captured, pointers, worker);
			if (statement.arguments != null)
			{
				for (var i = 0; i < statement.arguments.Length; ++i) statement.arguments[i] = this.outlineValue(statement.arguments[i], own, captured, pointers, worker);
			}
			this.outline(statement.body, own, labels, captured, pointers, worker, all);
			this.outline(statement.elseBody, own, labels, captured, pointers, worker, all);
			if (statement.cases != null)
			{
				foreach (var switchCase in statement.cases) this.outline(switchCase.body, own, labels, captured, pointers, worker, all);
			}
		}
	}

	private IrPlace outlinePlace(IrPlace place, HashSet<IrLocal> own, List<IrLocal> captured, Dictionary<IrLocal, IrLocal> pointers, IrFunction worker)
	{
		switch (place.kind)
		{
			case IrPlaceKind.Local:
				if (own.Contains(place.local!)) return place;
				if (!pointers.TryGetValue(place.local!, out var pointer))
				{
					pointer = worker.addLocal($"ez_of_{place.local!.name}", IrType.pointer(place.local.type));
					pointers.Add(place.local, pointer);
					captured.Add(place.local);
				}
				return IrPlace.ofTarget(IrValue.read(IrPlace.ofLocal(pointer)));
			case IrPlaceKind.Field:
				return IrPlace.ofField(this.outlinePlace(place.parent!, own, captured, pointers, worker), place.symbol!, place.type);
			case IrPlaceKind.Element:
				return IrPlace.ofElement(this.outlineValue(place.value!, own, captured, pointers, worker), this.outlineValue(place.index!, own, captured, pointers, worker), place.type);
			case IrPlaceKind.Target:
				var target = IrPlace.ofTarget(this.outlineValue(place.value!, own, captured, pointers, worker));
				target.type = place.type;
				return target;
			default:
				return place;
		}
	}

	private IrValue outlineValue(IrValue value, HashSet<IrLocal> own, List<IrLocal> captured, Dictionary<IrLocal, IrLocal> pointers, IrFunction worker)
	{
		if (value.place == null && value.a == null && value.b == null) return value;
		var copy = (IrValue)value.shallowCopy();
		if (value.place != null) copy.place = this.outlinePlace(value.place, own, captured, pointers, worker);
		if (value.a != null) copy.a = this.outlineValue(value.a, own, captured, pointers, worker);
		if (value.b != null) copy.b = this.outlineValue(value.b, own, captured, pointers, worker);
		return copy;
	}

	private void lowerAllAdvance(AllAdvance advance)
	{
		var index = this.placeOf(this.lowerValue(advance.index));
		var one = IrValue.ofInteger(1, index.type);

		// `if live < count { count = live }`
		var count = this.placeOf(this.lowerValue(advance.count));
		var live = this.coerce(this.lowerValue(advance.live), count.type);
		var shrink = new List<IrStatement>();
		shrink.Add(IrStatement.assign(count, live));
		this.statements.Add(IrStatement.branch(IrValue.binary(IrBinaryOp.Less, live, IrValue.read(count), this.boolType()), shrink, null));

		if (advance.all.mayGrow)
		{
			for (var i = 0; i + 1 < advance.storage.Length; i += 2)
			{
				var array = this.placeOf(this.lowerValue(advance.storage[i]));
				this.statements.Add(IrStatement.assign(array, this.coerce(this.lowerValue(advance.storage[i + 1]), array.type)));
			}
		}

		if (advance.bound == null || advance.slot == null)
		{
			this.statements.Add(IrStatement.assign(index, IrValue.binary(IrBinaryOp.Add, IrValue.read(index), one, index.type)));
			return;
		}

		// `index = index + 1`, unless the slot now holds another entity than the pass began with.
		var bound = this.lowerValue(advance.bound);
		var slot = this.lowerValue(advance.slot);
		if (bound.type.kind == IrTypeKind.Trait) bound = IrValue.unary(IrUnaryOp.TraitPointer, bound, voidPointerType);
		else bound = IrValue.reinterpret(bound, voidPointerType);
		if (slot.type.kind == IrTypeKind.Trait) slot = IrValue.unary(IrUnaryOp.TraitPointer, this.spill(slot), voidPointerType);
		else slot = IrValue.reinterpret(slot, voidPointerType);
		var same = IrValue.cast(IrValue.binary(IrBinaryOp.Equal, bound, slot, this.boolType()), index.type);
		this.statements.Add(IrStatement.assign(index, IrValue.binary(IrBinaryOp.Add, IrValue.read(index), same, index.type)));
	}

	// See `ModeRuntime`.
	private void lowerModeRuntime(ModeRuntime node)
	{
		var held = this.placeOf(this.lowerValue(node.held));
		var me = IrValue.reinterpret(this.lowerValue(node.instance), voidPointerType);
		var zero = IrValue.ofInteger(0, held.type);
		if (node.isDrop)
		{
			var drop = new List<IrStatement>
			{
				IrStatement.assign(held, zero),
				IrStatement.call("Ez__mode_drop", new[] { me }, null)
			};
			this.statements.Add(IrStatement.branch(IrValue.binary(IrBinaryOp.NotEqual, IrValue.read(held), zero, this.boolType()), drop, null));
			return;
		}

		var size = this.sizeType();
		var depth = IrPlace.ofGlobal(freeDepthSymbol, size);
		var move = IrValue.cast(IrValue.ofSymbol(this.names.functionSymbol(node.move), killPointerType), killPointerType);
		var add = new List<IrStatement>
		{
			IrStatement.assign(held, IrValue.ofInteger(1, held.type)),
			IrStatement.call("Ez__mode_hold", new[] { move, me }, null)
		};
		var wait = new List<IrStatement>
		{
			IrStatement.branch(IrValue.binary(IrBinaryOp.Equal, IrValue.read(held), zero, this.boolType()), add, null),
			IrStatement.ret(null)
		};
		this.statements.Add(IrStatement.branch(IrValue.binary(IrBinaryOp.NotEqual, IrValue.read(depth), IrValue.ofInteger(0, size), this.boolType()), wait, null));
	}

	private void lowerAllOwnerSetup(AllOwnerSetup setup)
	{
		var owners = this.placeOf(this.lowerValue(setup.owners));
		var entities = this.placeOf(this.lowerValue(setup.entities));
		this.statements.Add(IrStatement.assign(owners, IrValue.reinterpret(this.addressOf(entities), owners.type)));

		if (setup.offset != null)
		{
			var tableField = this.placeOf(this.lowerValue(setup.table));
			var offsetField = this.placeOf(this.lowerValue(setup.offset));
			if (setup.implementer == null)
			{
				this.statements.Add(IrStatement.assign(tableField, IrValue.ofNil(tableField.type)));
				this.statements.Add(IrStatement.assign(offsetField, IrValue.ofInteger(0, offsetField.type)));
				return;
			}
			var upSymbol = tableName(this.names.pathSymbol(setup.implementer), this.names.pathSymbol(setup.trait));
			this.function.addExtern(upSymbol, IrType.tableType);
			this.statements.Add(IrStatement.assign(tableField, IrValue.reinterpret(IrValue.ofSymbol("(void*)" + upSymbol, voidPointerType), tableField.type)));
			var where = "0";
			if (setup.path != null && setup.path.Length != 0)
			{
				var fields = "";
				foreach (var field in setup.path)
				{
					if (fields.Length != 0) fields += ".";
					fields += "_" + field.nameToken.toText();
				}
				where = $"offsetof(struct {this.names.pathSymbol(setup.entity)}, {fields})";
			}
			this.statements.Add(IrStatement.assign(offsetField, IrValue.reinterpret(IrValue.ofSymbol(where, offsetField.type), offsetField.type)));
			return;
		}

		var symbol = tableName(this.names.pathSymbol(setup.entity), this.names.pathSymbol(setup.trait));
		this.function.addExtern(symbol, IrType.tableType);
		var table = this.placeOf(this.lowerValue(setup.table));
		this.statements.Add(IrStatement.assign(table, IrValue.reinterpret(IrValue.ofSymbol("(void*)" + symbol, voidPointerType), table.type)));
	}

	// The table of the functions with which `type` implements `trait`; the module of `type` defines it.
	private string tableSymbol(IrType type, IrType trait)
	{
		if (!this.namedDefines.TryGetValue(type.name!, out var typeDefine) || typeDefine.isGeneric()) throw unsupported("trait table of a generic type");
		if (!this.namedDefines.TryGetValue(trait.name!, out var traitDefine)) throw unsupported("trait table");
		// Reached through generic code, where the type is only known once it is expanded (`Thread<T Task>`).
		if (TraitImpl.tablesOf(typeDefine).Count == 0)
		{
			throw new Compiler.Error($"A reference of the trait `{traitDefine.nameToken.toText()}` is to an `object` or an `entity`, and `{typeDefine.nameToken.toText()}` is neither: {typeDefine.nameToken.toError()}");
		}
		var symbol = tableName(this.names.pathSymbol(typeDefine), this.names.pathSymbol(traitDefine));
		this.function.addExtern(symbol, IrType.tableType);
		return symbol;
	}

	internal static string tableName(string type, string trait)
	{
		return type + "__as_" + trait;
	}

	// The body of a function a trait declares: it calls the entry of the table the reference carries.
	private void lowerDispatch(FuncDefine funcDef, TypeDefine trait)
	{
		var me = IrValue.read(IrPlace.ofLocal(this.meLocal!));
		var instance = IrValue.unary(IrUnaryOp.TraitPointer, me, voidPointerType);
		var arguments = new List<IrValue>();
		arguments.Add(instance);
		for (int i = 1; i < this.function.parameters.Count; ++i) arguments.Add(IrValue.read(IrPlace.ofLocal(this.function.parameters[i])));

		var slot = trait.traitSlot(funcDef);
		if (slot < 0) throw unsupported("trait function");
		var resultType = this.function.returnType;
		if (resultType.kind == IrTypeKind.Void)
		{
			var call = IrStatement.callTable(me, slot, arguments.ToArray(), null, resultType);
			if (slot >= TypeDefine.traitFixedSlots) this.statements.Add(call);
			else
			{
				// Destroying a reference that refers to nothing does nothing.
				var body = new List<IrStatement>();
				body.Add(call);
				this.statements.Add(IrStatement.branch(IrValue.binary(IrBinaryOp.NotEqual, instance, IrValue.ofNil(voidPointerType), this.boolType()), body, null));
			}
			return;
		}

		var result = IrPlace.ofLocal(this.function.addTemporary(resultType));
		this.statements.Add(IrStatement.callTable(me, slot, arguments.ToArray(), result, resultType));
		this.statements.Add(IrStatement.ret(IrValue.read(result)));
	}

	// --- Stability

	private bool isStablePlace(IrPlace place)
	{
		switch (place.kind)
		{
			case IrPlaceKind.Local: return !this.addressed.Contains(place.local!.name);
			case IrPlaceKind.Field: return this.isStablePlace(place.parent!);
			default: return false;
		}
	}

	// True when no call can change the value.
	private bool isStable(IrValue value)
	{
		switch (value.kind)
		{
			case IrValueKind.Integer:
			case IrValueKind.Decimal:
			case IrValueKind.Bool:
			case IrValueKind.Nil:
			case IrValueKind.Text:
			case IrValueKind.Symbol:
				return true;
			case IrValueKind.Read: return this.isStablePlace(value.place!);
			case IrValueKind.AddressOf: return value.place!.kind != IrPlaceKind.Element && (value.place.kind != IrPlaceKind.Target || this.isStable(value.place.value!));
			case IrValueKind.Unary:
			case IrValueKind.Cast:
			case IrValueKind.Reinterpret:
				return this.isStable(value.a!);
			case IrValueKind.Binary: return this.isStable(value.a!) && this.isStable(value.b!);
			default: return false;
		}
	}

	private static bool containsCall(Node node)
	{
		if (node is Literal) return false;
		if (node is Call || node is CopyAction || node is TakeAction) return true;
		if (node is Parentheses parentheses) return containsCall(parentheses.node);
		if (node is Name name) return name.implicitInitializer != null;
		if (node is UnaryOperator unary) return unary.funcDefine != null || containsCall(unary.node);
		if (node is BinaryOperator binary) return binary.funcDefine != null || binary.concatCall != null || containsCall(binary.nodeA) || containsCall(binary.nodeB);
		if (node is DotOperator dot) return dot.implicitInitializer != null || containsCall(dot.nodeA) || containsCall(dot.nodeB);
		if (node is Bracket bracket)
		{
			if (bracket.indexCall != null) return true;
			if (containsCall(bracket.node)) return true;
			if (bracket.arguments != null)
			{
				foreach (var argument in bracket.arguments)
				{
					if (containsCall(argument)) return true;
				}
			}
			return false;
		}
		return true;
	}
}
