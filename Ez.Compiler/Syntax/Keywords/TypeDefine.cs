using System.Collections.Generic;
namespace Ez;

using System.Linq;
using System.Collections.Concurrent;

public class GenericDefine : TypeDefine
{
	public int index;
	internal TypeName? valueType;
	internal Node? constraintNode; // `<Item Drawable>`: the constraint as written.
	private TypeDefine? constraint;
	private bool isConstraintResolved;

	// A constraint the compiler answers itself, named where a trait goes.
	// Zeroable: a value that is valid as zeroed storage. Numeric: a number.
	internal enum BuiltIn { None, Zeroable, Numeric }
	private BuiltIn builtIn;

	internal BuiltIn getBuiltInConstraint()
	{
		if (this.scopedConstraint != null) return BuiltIn.None;
		this.getConstraint();
		return this.builtIn;
	}

	// Inside a function of `impl List<Item Equal> { }`, and while one of its calls is checked: what that `impl`
	// requires of this parameter.
	internal TypeDefine? scopedConstraint;

	// Whether a type argument fits `trait`, without reporting.
	internal static bool fitsTrait(Generic argument, TypeDefine trait)
	{
		var name = argument.typeName;
		var given = name?.getTypeDefine() ?? argument.typeNode.findTail<TypeName>()?.getTypeDefine();
		given = given?.getTypeDefine() ?? given;
		if (given == null) return false;
		if (given is GenericDefine) return true;
		var isReference = name != null && (name.hasPointerMarks() || name.isWeak() || name.hasQuestionMark());
		if (trait == Compiler.ezTrait_Equal)
		{
			if (isReference) return true;
			if (given.isNumeric || given.isBoolean || given.isEnum() || given.isTrait() || given == Compiler.ezType_Text?.getTypeDefine()) return true;
			if (TypeDefine.comparesByFields(name ?? argument.typeNode.findTail<TypeName>())) return true;
			if ((given.isObject() || given.isEntity()) && given.findTraitImpl(trait) == null) return given.findEqualOperator() == null;
		}
		if (name != null && name.hasPointerMarks()) return false;
		return given.findTraitImpl(trait) != null;
	}

	// What a type argument must be: a trait it implements, or the header type of its category (`Object`, `Entity`).
	// Null without a constraint, and for a built-in one.
	internal TypeDefine? getConstraint()
	{
		if (this.scopedConstraint != null) return this.scopedConstraint;
		if (this.isConstraintResolved || this.constraintNode == null) return this.constraint;
		this.isConstraintResolved = true;

		if (this.constraintNode is TypeName { genericArgs: null } written && !written.hasDecorations())
		{
			switch (written.token.toText())
			{
				case "Zeroable": this.builtIn = BuiltIn.Zeroable; return null;
				case "Numeric": this.builtIn = BuiltIn.Numeric; return null;
			}
		}

		this.constraintNode.resolveStructure(this.ownModule, this.ownScope, null);
		var define = this.constraintNode.getTypeDefine();
		define = define?.getTypeDefine() ?? define;
		if (define == null || this.constraintNode.getTypeName()?.hasDecorations() == true || !define.isTrait())
			throw new Compiler.Error($"The constraint of `{this.nameToken.toText()}` must be a trait, `Object`, `Entity`, `Zeroable` or `Numeric`: {this.nameToken.toError()}");
		this.constraint = define;
		return define;
	}

	// The trait a value of this type parameter offers the functions of.
	internal TypeDefine? getConstraintTrait()
	{
		var define = this.getConstraint();
		return define != null && define.isTrait() ? define : null;
	}

	// A type argument must fit the constraint. `owner` is the generic type, `token` the place the argument is written.
	internal void validateArgument(Generic argument, KeyDefine owner, Token token)
	{
		var pinned = argument.typeName?.getTypeDefine() ?? argument.typeNode.findTail<TypeName>()?.getTypeDefine();
		pinned = pinned?.getTypeDefine() ?? pinned;
		if (pinned != null && pinned is not GenericDefine && pinned.isPiece() && pinned.isPinnedPiece() &&
			argument.typeName?.hasPointerMarks() != true && argument.typeName?.isWeak() != true)
			throw new Compiler.Error($"{pinned.describePinned()} stays where it is, so `{owner.nameToken.toText()}` cannot hold one: {token.toError()}");

		var wanted = this.getConstraint();
		if (this.builtIn != BuiltIn.None && this.scopedConstraint == null)
		{
			this.validateBuiltInArgument(argument, owner, token);
			return;
		}
		if (wanted == null) return;

		var given = argument.typeName?.getTypeDefine() ?? argument.typeNode.findTail<TypeName>()?.getTypeDefine();
		given = given?.getTypeDefine() ?? given;
		if (given == null) return;

		var parameter = this.nameToken.toText();
		var ownerName = owner.nameToken.toText();
		var wantedName = wanted.nameToken.toText();
		var marks = argument.typeName;
		if (wanted == Compiler.ezTrait_Equal && given is not GenericDefine)
		{
			// A reference compares as the instance it refers to, and the built-in values compare themselves.
			if (marks != null && (marks.hasPointerMarks() || marks.isWeak() || marks.hasQuestionMark())) return;
			if (given.isNumeric || given.isBoolean || given.isEnum() || given.isTrait() || given == Compiler.ezType_Text?.getTypeDefine()) return;
			if (TypeDefine.comparesByFields(marks ?? argument.typeNode.findTail<TypeName>())) return;
			if ((given.isObject() || given.isEntity()) && given.findTraitImpl(wanted) == null)
			{
				var own = given.findEqualOperator();
				if (own == null) return; // Compared as the instance.
				throw new Compiler.Error($"`{given.nameToken.toText()}` declares `==` ({own.nameToken.toError()}). Write `impl {given.nameToken.toText()} as {wantedName} {{ }}` so that `{ownerName}` compares with it: {token.toError()}");
			}
		}
		if (marks != null && marks.hasPointerMarks())
			throw new Compiler.Error($"`{ownerName}` requires `{parameter}` to be `{wantedName}`, and a pointer is not: {token.toError()}");

		// A type parameter passed on must carry the same constraint.
		if (given is GenericDefine forwarded)
		{
			if (forwarded.getConstraint() == wanted) return;
			throw new Compiler.Error($"`{ownerName}` requires `{parameter}` to be `{wantedName}`. Declare the type parameter as `{forwarded.nameToken.toText()} {wantedName}`: {token.toError()}");
		}

		// `Object` and `Entity`: any type of the category.
		if (wanted.isBuiltInTrait())
		{
			var category = wanted.traitCategory!;
			if (given.keyToken.kind == category.keyToken.kind && !given.isTrait()) return;
			if (given.isTrait() && given.traitCategory == category) return;
			throw new Compiler.Error($"`{ownerName}` requires `{parameter}` to be an `{category.keyToken.toText()}`, and `{given.nameToken.toText()}` is declared as `{given.keyToken.toText()}`: {token.toError()}");
		}

		var impl = given.findTraitImpl(wanted);
		if (impl != null)
		{
			// Implemented by a base type: the base's functions run on this type's instances (see `BaseFreeAnalysis`).
			if (impl.type != given) TraitImpl.inheritedUses.Add(new TraitImpl.InheritedUse(given, impl, token));
			TraitImpl.recordUse(owner.ownModule, impl);
			return;
		}
		throw new Compiler.Error($"`{given.nameToken.toText()}` does not implement `{wantedName}`, which `{ownerName}` requires of `{parameter}` ({this.nameToken.toError()}). Write `impl {given.nameToken.toText()} as {wantedName} {{ }}`: {token.toError()}");
	}

	private void validateBuiltInArgument(Generic argument, KeyDefine owner, Token token)
	{
		var name = argument.typeName;
		var given = name?.getTypeDefine() ?? argument.typeNode.findTail<TypeName>()?.getTypeDefine();
		given = given?.getTypeDefine() ?? given;
		if (given == null) return;

		var parameter = this.nameToken.toText();
		var ownerName = owner.nameToken.toText();
		var wantedName = this.builtIn == BuiltIn.Zeroable ? "Zeroable" : "Numeric";
		var hasMarks = name != null && (name.hasPointerMarks() || name.isWeak() || name.hasQuestionMark());

		if (given is GenericDefine forwarded && !hasMarks)
		{
			if (forwarded.getBuiltInConstraint() == this.builtIn) return;
			// A number is valid as zeroed storage.
			if (this.builtIn == BuiltIn.Zeroable && forwarded.getBuiltInConstraint() == BuiltIn.Numeric) return;
			throw new Compiler.Error($"`{ownerName}` requires `{parameter}` to be `{wantedName}`. Declare the type parameter as `{forwarded.nameToken.toText()} {wantedName}`: {token.toError()}");
		}

		var givenName = name != null ? name.token.toText() : given.nameToken.toText();
		if (this.builtIn == BuiltIn.Numeric)
		{
			if (!hasMarks && given.isNumeric && !given.isBoolean) return;
			throw new Compiler.Error($"`{ownerName}` requires `{parameter}` to be `Numeric`, a number type, and `{givenName}` is not: {token.toError()}");
		}

		if (hasMarks || given.isNumeric || given.isBoolean) return;
		throw new Compiler.Error($"`{ownerName}` requires `{parameter}` to be `Zeroable`: a number, a `Bool`, an optional (`{givenName}?`), a weak reference (`{givenName}!`) or a pointer. A value of it starts as zeroed storage, and a `{givenName}` is not valid that way: {token.toError()}" + Compiler.guide("weak"));
	}

	private UsedGenerics[]? checkedDropSpecializations;
	private bool specializationMayDropOwner = true;

	internal bool mayDropSpecializedOwner()
	{
		if (this.ownDefine is not TypeDefine owner || owner.usedGenerics == null) return true;
		var specializations = owner.usedGenerics;
		if (this.checkedDropSpecializations == specializations) return this.specializationMayDropOwner;

		this.specializationMayDropOwner = specializations.Length == 0;
		foreach (var specialization in specializations)
		{
			if (!specialization.argumentMayOwn(this.index)) continue;
			this.specializationMayDropOwner = true;
			break;
		}
		this.checkedDropSpecializations = specializations;
		return this.specializationMayDropOwner;
	}

	public GenericDefine(
		Module? ownModule,
		KeyDefine ownDefine,
		CodeScope? ownScope,
		TypeName name,
		int index
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		Token.StructKeyword,
		null,
		name,
		null,
		null
	) {
		this.index = index;
	}
}

public partial class TypeDefine : KeyDefine
{
	public TypeName name;
	public GenericDefine[]? genericDefines;
	public UsedGenerics[]? usedGenerics;
	protected Node? baseTypeNode;
	protected TypeName? baseTypeName;
	protected TypeDefine? baseTypeDefine;
	private TypeDefine? aliasTypeDefine;
	internal TypeName? aliasTargetTypeName;

	public bool isNumeric;
	public bool isBoolean; // `@boolean`: numeric storage, but not a number.

	internal FuncDefine? copyFuncDefine;
	internal FuncDefine? freeFuncDefine;
	internal FuncDefine? killFuncDefine;
	internal FuncDefine? abortFuncDefine; // Entities: gives back the slot and storage of an instance whose `init` failed.
	internal static readonly Token _abort_NameToken = Token.Name("_abort");
	internal VarDefine? lostRoot;
	internal VarDefine? lostDepth;
	internal VarDefine? deadRoot;
	
	internal bool usesMemberTake;
	internal CopyAction[]? genericCopyActions;
	internal FreeAction[]? genericFreeActions;
	internal TakeAction[]? genericTakeActions;
	private bool isCheckingCopyMembers;
	private bool isCheckingRecursion;
	private bool isVerifiedAcyclic;
	//internal FuncDefine? dropFuncDefine;

	internal Node? writtenBaseNode => this.baseTypeNode; // The base as it is written, for `NameIndex`.

	public bool isAlias() { return this.definition is Assignment; }
	public bool isEnum() { return this.keyToken.kind == Token.Kind.EnumKeyword; }
	public bool isFlags() { return this.keyToken.kind == Token.Kind.EnumKeyword && this.hasAttribute<FlagsAttribute>(); }
	internal CodeScope? flagsScope; // The functions of a `@flags` enum. See `Flags`.
	public bool isUnion() { return this.keyToken.kind == Token.Kind.UnionKeyword; }
	public bool isStruct() { return this.keyToken.kind == Token.Kind.StructKeyword; }
	public bool isObject() { return this.keyToken.kind == Token.Kind.ObjectKeyword; }
	public bool isPiece() { return this.keyToken.kind == Token.Kind.PieceKeyword; }
	public bool isEntity() { return this.keyToken.kind == Token.Kind.EntityKeyword; }
	public bool isError() { return this.keyToken.kind == Token.Kind.ErrorKeyword; }
	public bool isAspect() { return this.keyToken.kind == Token.Kind.AspectKeyword; }
	public bool isTuple() { return this.keyToken.kind == Token.Kind.TupleKeyword; }

	internal bool isStoreHeap()
	{
		// A binding of trait type refers to an instance on the heap, as a binding of an `object` or `entity` type does.
		return this.keyToken.kind
			is Token.Kind.TraitKeyword
			or Token.Kind.ObjectKeyword
			or Token.Kind.EntityKeyword
			or Token.Kind.ErrorKeyword
			or Token.Kind.MemoryKeyword;
	}

	internal bool isStoreInline()
	{
		return this.keyToken.kind
			is Token.Kind.EnumKeyword
			or Token.Kind.UnionKeyword
			or Token.Kind.StructKeyword
			or Token.Kind.PieceKeyword
			or Token.Kind.AspectKeyword
			or Token.Kind.TupleKeyword;
	}

	public bool isGeneric()
	{
		return
			this.genericDefines != null &&
			this.genericDefines.Length > 0;
	}

	internal bool isMemory()
	{
		return this.keyToken.kind
			is Token.Kind.MemoryKeyword;
	}

	internal bool isOwningHeapType()
	{
		// `var x Trait` owns an `object` that implements the trait. An entity is never owned by a binding.
		if (this.isTrait()) return this.traitCategory == null || !this.traitCategory.isEntity();
		return this.keyToken.kind
			is Token.Kind.ObjectKeyword
			or Token.Kind.ErrorKeyword
			or Token.Kind.MemoryKeyword;
	}

	internal bool isOwningInlineType()
	{
		return this.keyToken.kind
			is Token.Kind.PieceKeyword
			or Token.Kind.TupleKeyword;
	}
	
	public bool isOwningModifierAllowed()
	{
		return
			this.isOwningHeapType() ||
			this.isOwningInlineType();
	}

	internal VarDefine? getFlexibleVarDefine()
	{
		return (this.isMemory() &&
			this.definition is CodeScope scope &&
			scope.varDefines?.LastOrDefault(member => member.meToken != null) is { flexibleArrayToken: not null } tail
		) ? tail : null;
	}
	
	internal TypeDefine? getHeapHeaderDefine()
	{
		switch (this.keyToken.kind)
		{
			case Token.Kind.MemoryKeyword: return Compiler.ezType_Memory;
			case Token.Kind.ObjectKeyword: return Compiler.ezType_Object;
			case Token.Kind.EntityKeyword: return Compiler.ezType_Entity;
			case Token.Kind.ErrorKeyword: return Compiler.ezType_Error;
		};
		return null;
	}

	internal static readonly Token _dead_NameToken = Token.Name("_dead");
	internal static readonly Token _lost_NameToken = Token.Name("_lost");
	internal static readonly Token _lost_depth_NameToken = Token.Name("_lost_depth");

	internal static readonly Token _drop_NameToken = Token.Name("_drop");
	internal static readonly Token _free_NameToken = Token.Name("_free");
	internal static readonly Token _kill_NameToken = Token.Name("_kill");
	internal static readonly Token finiName = Token.Name("_fini");
	internal static readonly Token copierName = Token.Name("_copied");
	internal static readonly Token senderName = Token.Name("_sent");
	internal FuncDefine? sender; // The user-written `send() { }` of a `piece` or `tuple`: it runs after the fields were sent.
	internal static readonly Token _send_NameToken = Token.Name("_send");
	internal FuncDefine? sendFuncDefine; // Makes a value ready to go to another thread. See `SendAction`.
	internal SendAction[]? genericSendActions;
	internal FuncDefine? copier; // The user-written `copy() { }` of a `piece` or `tuple`: it runs on the new record after its fields are copied.
	internal FuncDefine? finalizer;
	internal FuncDefine? exitFinalizer;
	private bool plannedExitFinalizer;
	private static readonly Token exitFinalizerName = Token.Name("_exit");

	internal FuncDefine? prepareExitFinalizer()
	{
		if (this.plannedExitFinalizer) return this.exitFinalizer;
		this.plannedExitFinalizer = true;
		
		if (this.killFuncDefine == null || this.definition is not CodeScope scope) return null;
		
		var body = new CodeScope();
		this.injectFinalizerCalls(body);
		this.injectFreeMemberCalls(body, this, new Name(Token.MeKeyword), null, false, true);
		
		if (body.nodes == null || body.nodes.Length == 0) return null;
		
		this.exitFinalizer = this.injectDestructor(scope, exitFinalizerName);
		this.exitFinalizer.setDefinition(body);
		
		foreach (var node in body.nodes)
		{
			if (node is IfAction branch)
			{
				branch.ownDefine = this.exitFinalizer;
			}
		}
		
		return this.exitFinalizer;
	}

	internal static readonly Token _copy_NameToken = Token.Name("_copy");
	internal static readonly Token _clone_NameToken = Token.Name("clone");

	internal static readonly string objectNext_Name = "next";
	internal static readonly string objectGenID_Name = "genID";
	internal static readonly Token objectNext_NameToken = Token.Name(objectNext_Name);
	internal static readonly Token objectGenID_NameToken = Token.Name(objectGenID_Name);

	internal static readonly Token entityIndex_NameToken = Token.Name("index");
	internal static readonly Token entityArray_NameToken = Token.Name("entities");
	internal static readonly Token entityCapacity_NameToken = Token.Name("capacity");
	internal static readonly Token entityCount_NameToken = Token.Name("count");
	internal static readonly Token entityMove_NameToken = Token.Name("move");
	internal static readonly Token repairIndex_NameToken = Token.Name("repairIndex");
	internal static readonly Token repairSlots_NameToken = Token.Name("repairSlots");
	internal static readonly Token repairEntity_NameToken = Token.Name("repairEntity");
	//internal static readonly Token entitySlots_NameToken = Token.Name("entitySlots");
	//internal static readonly Token tailIndex_NameToken = Token.Name("tailIndex");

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
				if (name.genericArgs[i].typeNode is GenericValueParameter value)
				{
					this.genericDefines[i] = new GenericDefine(ownModule, this, ownScope, new TypeName(value.token, null, null), i) { valueType = value.declaredType };
					value.define = this.genericDefines[i]; // So the type's own name binds to each specialization's value.
					continue;
				}
				if (name.genericArgs[i].typeNode is not TypeName paramTypeName ||
					paramTypeName.genericArgs != null ||
					paramTypeName.hasDecorations())
				{
					throw new Compiler.Error($"Invalid generic parameter on type definition: {this.nameToken.toError()}");
				}

				var genericDef = new GenericDefine(ownModule, this, ownScope, paramTypeName, i);
				genericDef.constraintNode = paramTypeName.constraintNode;
				paramTypeName.constraintNode = null;
				this.genericDefines[i] = genericDef;
				name.genericArgs[i].typeName = paramTypeName;
			}
		}

		//// Assign base type token.
		//this.baseNode = baseNode;

		// A boolean is stored as a signed integer of its extern size.
		this.isBoolean = this.hasAttribute<BooleanAttribute>();
		if (this.isBoolean && !this.hasAttribute<IntegerAttribute>())
		{
			var withInteger = new List<Attribute>(this.attributes!);
			withInteger.Add(new IntegerAttribute(true));
			this.attributes = withInteger.ToArray();
		}
		var integer = this.getAttribute<IntegerAttribute>();
		if (integer != null) integer.typeDefine = this;
		this.isNumeric = integer != null || this.hasAttribute<DecimalAttribute>();

		// Add `entity` types to global static list for `all` statements.
		if (this.isEntity())
		{
			Compiler.addEntityDefine(this);
		}
	}

	public override void injectPreResolve(Module? ownModule, CodeScope? ownScope, Node? context)
	{
		if (this.isNumeric && !this.isBoolean) this.injectNumericFunctions();
		if (this.hasAttribute<FlagsAttribute>())
		{
			Flags.validate(this);
			if (this.ownModule != null) Flags.inject(this, this.ownModule);
		}
		Mode.validate(this);
		if (this.hasFreeFunc()) this.injectFreeFuncDefs();
		if (this.isEntity()) this.injectEntityVars();
		if (this.needsInjectedInit()) this.injectInit();

		base.injectPreResolve(ownModule, ownScope, context);
	}

	// A type that declares no `init` gets `init() { }`: every field takes its default.
	// An `init` in an `impl` of the type's own module counts as declared; one another module added does not.
	private bool needsInjectedInit()
	{
		if (this is GenericDefine || this.isAlias() || this.isNumeric || this.ownModule == null) return false;
		if (this.hasAttribute<CAttribute>() || InitDefault.isHeaderType(this)) return false;
		switch (this.keyToken.kind)
		{
			case Token.Kind.StructKeyword:
			case Token.Kind.PieceKeyword:
			case Token.Kind.ObjectKeyword:
			case Token.Kind.EntityKeyword:
			case Token.Kind.AspectKeyword:
				break;
			default:
				return false;
		}
		if (this.definition == null) return true;
		if (this.definition is not CodeScope scope) return false;
		if (scope.funcDefines != null)
		{
			foreach (var function in scope.funcDefines)
			{
				if (function.keyToken.kind == Token.Kind.InitKeyword && function.extensionScope == null) return false;
			}
		}
		return true;
	}

	private void injectInit()
	{
		var module = this.ownModule!;
		var scope = this.getOrCreateCodeScope();
		var nodes = scope.injectTemplate(module.ownPackage!, module, this, $"<injected init of {this.nameToken.toText()}>", "init() { }");
		foreach (var node in nodes)
		{
			if (node is FuncDefine function) function.isInjectedInit = true;
		}
	}

	private void injectNumericFunctions()
	{
		var module = this.ownModule!;
		var scope = this.getOrCreateCodeScope();
		var type = this.nameToken.toText();
		
		if (this.hasAttribute<DecimalAttribute>())
		{
			var representation = this.getAttribute<CAttribute>()?.nameLiteral.token.toText().Trim('"');
			var suffix = representation switch { "float" => "f", "double" => "", "long double" => "l", _ => null };
			if (suffix == null) return;

			var math = $$"""
				func abs(n {{type}}) {{type}} = C.Math.fabs{{suffix}}(n)
				func exp(n {{type}}) {{type}} = C.Math.exp{{suffix}}(n)
				func log(n {{type}}) {{type}} = C.Math.log{{suffix}}(n)
				func log2(n {{type}}) {{type}} = C.Math.log2{{suffix}}(n)
				func sin(n {{type}}) {{type}} = C.Math.sin{{suffix}}(n)
				func cos(n {{type}}) {{type}} = C.Math.cos{{suffix}}(n)
				func sqrt(n {{type}}) {{type}} = C.Math.sqrt{{suffix}}(n)
				func ceil(n {{type}}) {{type}} = C.Math.ceil{{suffix}}(n)
				func floor(n {{type}}) {{type}} = C.Math.floor{{suffix}}(n)
				func round(n {{type}}) {{type}} = C.Math.round{{suffix}}(n)
				
				func me.abs() {{type}} @GLSL("abs") { return C.Math.fabs{{suffix}}(me) }
				func me.exp() {{type}} @GLSL("exp") { return C.Math.exp{{suffix}}(me) }
				func me.log() {{type}} @GLSL("log") { return C.Math.log{{suffix}}(me) }
				func me.log2() {{type}} @GLSL("log2") { return C.Math.log2{{suffix}}(me) }
				func me.sin() {{type}} @GLSL("sin") { return C.Math.sin{{suffix}}(me) }
				func me.cos() {{type}} @GLSL("cos") { return C.Math.cos{{suffix}}(me) }
				func me.sqrt() {{type}} @GLSL("sqrt") { return C.Math.sqrt{{suffix}}(me) }
				func me.ceil() {{type}} @GLSL("ceil") { return C.Math.ceil{{suffix}}(me) }
				func me.floor() {{type}} @GLSL("floor") { return C.Math.floor{{suffix}}(me) }
				func me.round() {{type}} { return C.Math.round{{suffix}}(me) }

				func tan(n {{type}}) {{type}} = C.Math.tan{{suffix}}(n)
				func me.tan() {{type}} @GLSL("tan") { return C.Math.tan{{suffix}}(me) }

				func pow(n {{type}}, e {{type}}) {{type}} = C.Math.pow{{suffix}}(n, e)
				func me.pow(e {{type}}) {{type}} @GLSL("pow") { return C.Math.pow{{suffix}}(me, e) }

				func me.sin(n {{type}}) {{type}} { return C.Math.sin{{suffix}}(me) * n }
				func me.cos(n {{type}}) {{type}} { return C.Math.cos{{suffix}}(me) * n }

				func min(a {{type}}, b {{type}}) {{type}} = C.Math.fmin{{suffix}}(a, b)
				func max(a {{type}}, b {{type}}) {{type}} = C.Math.fmax{{suffix}}(a, b)
				func mod(a {{type}}, b {{type}}) {{type}} = C.Math.fmod{{suffix}}(a, b)

				func me.min(n {{type}}) {{type}} @GLSL("min") { return C.Math.fmin{{suffix}}(me, n) }
				func me.max(n {{type}}) {{type}} @GLSL("max") { return C.Math.fmax{{suffix}}(me, n) }
				func me.mod(n {{type}}) {{type}} { return C.Math.fmod{{suffix}}(me, n) }

				func clamp(n {{type}}, low {{type}}, high {{type}}) {{type}} { return C.Math.fmin{{suffix}}(C.Math.fmax{{suffix}}(n, low), high) }
				func me.clamp(low {{type}}, high {{type}}) {{type}} @GLSL("clamp") { return C.Math.fmin{{suffix}}(C.Math.fmax{{suffix}}(me, low), high) }

				func asin(n {{type}}) {{type}} = C.Math.asin{{suffix}}(n)
				func acos(n {{type}}) {{type}} = C.Math.acos{{suffix}}(n)
				func atan(n {{type}}) {{type}} = C.Math.atan{{suffix}}(n)
				func atan(a {{type}}, b {{type}}) {{type}} = C.Math.atan2{{suffix}}(a, b)

				func me.asin() {{type}} @GLSL("asin") { return C.Math.asin{{suffix}}(me) }
				func me.acos() {{type}} @GLSL("acos") { return C.Math.acos{{suffix}}(me) }
				func me.atan() {{type}} @GLSL("atan") { return C.Math.atan{{suffix}}(me) }
				func me.atan(n {{type}}) {{type}} @GLSL("atan") { return C.Math.atan2{{suffix}}(me, n) }
				""";
			
			scope.injectTemplate(module.ownPackage!, module, this, $"<injected {type} math>", math);
		}
		else
		{
			var text = $$"""
				func min(a {{type}}, b {{type}}) {{type}} { if a < b { return a } return b }
				func max(a {{type}}, b {{type}}) {{type}} { if a > b { return a } return b }
				func me.min(n {{type}}) {{type}} @GLSL("min") { if me < n { return me } return n }
				func me.max(n {{type}}) {{type}} @GLSL("max") { if me > n { return me } return n }
				func clamp(n {{type}}, low {{type}}, high {{type}}) {{type}} { if n < low { return low } if n > high { return high } return n }
				func me.clamp(low {{type}}, high {{type}}) {{type}} @GLSL("clamp") { if me < low { return low } if me > high { return high } return me }
				iter countTo(n {{type}}) {{type}}
				{
					var i {{type}} = 0
					for i < n {
						yield i
						i = {{type}}::(i + 1)
					}
				}
				iter countFrom(a {{type}}, b {{type}}) {{type}}
				{
					var i {{type}} = a
					for i < b {
						yield i
						i = {{type}}::(i + 1)
					}
				}
				iter countDown(n {{type}}) {{type}}
				{
					var i {{type}} = n
					for i > 0 {
						yield i
						i = {{type}}::(i - 1)
					}
				}
				iter countBack(a {{type}}, b {{type}}) {{type}}
				{
					if b < a { return }
					var i {{type}} = b
					for true {
						yield i
						if i == a { break }
						i = {{type}}::(i - 1)
					}
				}
				""";
		
			scope.injectTemplate(module.ownPackage!, module, this, $"<injected {type} numeric functions>", text);
		}
	}

	private bool isRegisteredHost;

	// An `object` or `piece` that holds aspects gets its rows and joins the hosts that `all` loops look through.
	// Done for every type before any loop makes its table, so a loop of one module finds the hosts of a module after it.
	internal void registerAspectHost()
	{
		if (this.isRegisteredHost || this.isEntity() || !this.isAspectHost()) return;
		this.isRegisteredHost = true;
		this.injectAspectHostVars();
		this.injectEntityAspectVars();
		Compiler.addEntityDefine(this);
	}

	internal static void registerAspectHosts(CodeScope scope)
	{
		foreach (var node in scope.nodes)
		{
			if (node is not KeyDefine define || define.definition is not CodeScope inner) continue;
			if (node is TypeDefine type) type.registerAspectHost();
			if (node is TypeDefine || node is Module) registerAspectHosts(inner);
		}
	}

	public override void injectPostResolve(Module? ownModule, CodeScope? ownScope, Node? context)
	{
		this.validateBaseHierarchy();
		this.validateTypeRecursion();
		this.validatePathAliases();

		if (this.isEntity()) this.injectEntityAspectVars();
		else this.registerAspectHost();
		this.injectMode();
		if (this.hasFreeFunc()) this.injectFreeFuncCode();
		if (this.needsCopyFunc()) this.injectCopyFuncDefAndCode();
		this.injectSendFuncCode();

		base.injectPostResolve(ownModule, ownScope, context);
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		// Each specialization of the outer type would write the inner one again.
		if (this is not GenericDefine && this.ownDefine is TypeDefine outer && outer.isGeneric() && !this.nameToken.isGenerated() && this.nameToken.line >= 0)
			throw new Compiler.Error($"A type declared inside a generic type is not supported yet. Declare `{this.nameToken.toText()}` beside `{outer.nameToken.toText()}`, with the type parameters it needs: {this.nameToken.toError()}");

		if (this.genericDefines != null)
			foreach (var parameter in this.genericDefines)
				parameter.valueType?.resolveStructure(ownModule, this.definition as CodeScope ?? ownScope, null);
		this.selfTypeName = this.createSelfTypeName(true);
		if (this.baseTypeNode != null)
		{
			var baseResolveScope = (this.definition is CodeScope selfTypeScope) ? selfTypeScope : ownScope;
			this.baseTypeNode.resolveStructure(ownModule, baseResolveScope, null);
			this.baseTypeName = this.baseTypeNode.getTypeName();
			this.baseTypeDefine = this.baseTypeName!.getTypeDefine();

			var baseActualType = this.baseTypeDefine?.getTypeDefine() ?? this.baseTypeDefine;
			if (this.isMemory() || baseActualType?.isMemory() == true)
			{
				throw new Compiler.Error($"`memory` types do not support explicit inheritance: {this.nameToken.toError()}" + Compiler.guide("memory"));
			}

			if (baseActualType != null && (this.keyToken.kind == Token.Kind.AspectKeyword) != (baseActualType.keyToken.kind == Token.Kind.AspectKeyword))
			{
				throw new Compiler.Error($"`aspect` types cannot inherit from or serve as base for non-`aspect` types: {this.nameToken.toError()}" + Compiler.guide("aspect"));
			}

			// A `tuple` may hold `ref` and `out` fields, which only another `tuple` can inherit.
			if (baseActualType != null && baseActualType.isTuple() && !this.isTuple())
			{
				throw new Compiler.Error($"Only a `tuple` can inherit from a `tuple`: {this.nameToken.toError()}" + Compiler.guide("tuple"));
			}

			// A `piece` is inline and owned in place, so its base is laid out and destroyed the same way: another `piece`.
			if (baseActualType != null && baseActualType is not GenericDefine && this.keyToken.kind == Token.Kind.PieceKeyword && baseActualType.keyToken.kind != Token.Kind.PieceKeyword)
			{
				throw new Compiler.Error($"A `piece` can only inherit from another `piece`, and `{baseActualType.nameToken.toText()}` is declared as `{baseActualType.keyToken.toText()}`: {this.nameToken.toError()}" + Compiler.guide("piece"));
			}

			// A base is embedded, shares its functions and stands in for the derived type, so both are stored,
			// passed and destroyed the same way: they have one category. A `tuple` may extend a `piece`.
			// The base of a `trait` names the category of the types that may implement it: `trait Killable Entity`.
			if (this.isTrait() && baseActualType != null && Compiler.isShaderRoot(baseActualType))
			{
				// `trait LitShader GPU.Shader`: a kind of shader, which a shader module takes.
				this.traitCategory = baseActualType;
			}
			else if (this.isTrait())
			{
				// `trait Killable Entity`. The two built-in traits name their header type instead.
				if (baseActualType != null && baseActualType.isBuiltInTrait())
				{
					if (baseActualType == Compiler.ezTrait_Entity) baseActualType = Compiler.ezType_Entity;
					else baseActualType = Compiler.ezType_Object;
				}
				else if (!this.isBuiltInTrait()) baseActualType = null;
				if (baseActualType == null || (baseActualType != Compiler.ezType_Object && baseActualType != Compiler.ezType_Entity))
					throw new Compiler.Error($"The base of a `trait` is a category: `Object` or `Entity`, which limits the types that implement it, or `GPU.Shader`, which makes it a kind of shader: {this.nameToken.toError()}" + Compiler.guide("trait"));
				this.traitCategory = baseActualType;
			}
			else if (baseActualType != null && baseActualType.isTrait())
			{
				throw new Compiler.Error($"A `trait` is not a base type. Implement it with `impl {this.nameToken.toText()} as {baseActualType.nameToken.toText()} {{ }}`: {this.nameToken.toError()}" + Compiler.guide("trait"));
			}

			if (!this.isTrait() && baseActualType != null && baseActualType is not GenericDefine && baseActualType.keyToken.kind != this.keyToken.kind &&
				!(this.isTuple() && baseActualType.keyToken.kind == Token.Kind.PieceKeyword))
			{
				var own = this.keyToken.toText();
				var other = baseActualType.keyToken.toText();
				throw new Compiler.Error($"`{this.nameToken.toText()}` is declared as `{own}`, so its base must be declared as `{own}` too, and `{baseActualType.nameToken.toText()}` is declared as `{other}`: {this.nameToken.toError()}");
			}

			this.validateBaseHierarchy();
		}
		else if (this.definition is CodeScope && !this.hasAttribute<CAttribute>())
		{
			var header = this.getHeapHeaderDefine();

			if (header != null && header != this)
			{
				this.baseTypeDefine = header;
				this.baseTypeName = new TypeName(header.nameToken, null, null)
				{
					define = header,
					typeDefine = header
				};
			}
		}

		if (this.isTrait()) this.validateTraitMembers();

		var definitionScope = this.definition is Assignment ? new CodeScope { owner = this } : ownScope;
		this.definition?.resolveStructure(ownModule, definitionScope);
		this.flagsScope?.resolveStructure(ownModule, ownScope);
		
		if (this.attributes != null)
		{
			foreach (var attribute in this.attributes)
			{
				if (attribute is AutoCastAttribute conversion)
				{
					conversion.target.resolveStructure(ownModule, new CodeScope { owner = this }, null);
				}
				if (attribute is NeedsAttribute needs)
				{
					if (this.definition is not CodeScope || this.isTrait() || this.isAspect())
						throw new Compiler.Error($"`@needs` is written on a type that has fields, and not on a `trait` or an `aspect`: {this.nameToken.toError()}" + Compiler.guide("needs"));
					needs.target.resolveStructure(ownModule, new CodeScope { owner = this }, null);
					var needed = needs.target.getTypeDefine();
					needed = needed?.getTypeDefine() ?? needed;
					if (needed == null || needed == this || needed.definition is not CodeScope || needs.target.getTypeName()?.hasDecorations() == true)
						throw new Compiler.Error($"`@needs` names another type, plainly: `@needs(Context)`: {this.nameToken.toError()}" + Compiler.guide("needs"));
				}
			}
		}
		
		this.validateNonEmptyLayout();

		// Handle type aliases.
		if (this.definition is Assignment assignDef)
		{
			var targetTypeDef = assignDef.node.getTypeDefine();

			//if (ownModule == Compiler.ezModule)
			//{
			//	if (this.nameToken.isText(Token.source_Ez_Integer.text) && Compiler.ezType_Integer != null) targetTypeDef = Compiler.ezType_Integer;
			//	else if (this.nameToken.isText(Token.source_Ez_Number.text) && Compiler.ezType_Number != null) targetTypeDef = Compiler.ezType_Number;
			//}

			if (targetTypeDef == null) throw new Compiler.Error($"Failed to resolve type alias: Assignment is not a TypeDefine {this.nameToken.toText()}");
			if (targetTypeDef == this) throw new Compiler.Error($"Cyclic type alias definition detected on `{this.nameToken.toText()}`: {this.nameToken.toError()}");
			
			this.aliasTypeDefine = targetTypeDef;
			this.aliasTargetTypeName = targetTypeDef != assignDef.node.getTypeDefine()
				? targetTypeDef.getTypeName()
				: assignDef.node.getTypeName();
		}
	}

	private void validateNonEmptyLayout()
	{
		if (this.definition is Assignment ||
			this.hasAttribute<CAttribute>() ||
			this.isNumeric) return;

		switch (this.keyToken.kind)
		{
			case Token.Kind.EnumKeyword:
				if (this.definition is EnumScope { valueDefines.Length: > 0 }) return;
				throw new Compiler.Error($"An enum requires at least one value: {this.nameToken.toError()}");
			
			case Token.Kind.UnionKeyword:
			case Token.Kind.StructKeyword:
			case Token.Kind.AspectKeyword:
			case Token.Kind.TupleKeyword:
			case Token.Kind.PieceKeyword:
				if (this.getBaseDefine() != null) return;
				if (this.definition is CodeScope { varDefines: not null } scope)
				{
					foreach (var field in scope.varDefines)
					{
						if (field.isMember()) return;
					}
				}
				if (this.nodeHost != null)
				{
					Token.lastShown = this.nameToken;
					throw new Compiler.Error($"A node needs at least one field, of its own or from a trait it takes: the node `{this.writtenName()}` of `{this.nodeHost.nameToken.toText()}` has none (line {this.nameToken.line}).");
				}
				throw new Compiler.Error($"A type with no storage requires at least one instance field: {this.nameToken.toError()}");
		}
	}

	// ---

	internal MemoryLayout? memoryLayout;
	internal MemoryLayout? externLayout;
	internal readonly ConcurrentDictionary<UsedGenerics, MemoryLayout> specializedMemoryLayouts = new();

	internal bool usesMe; // For a `trait`: a function names `Me`, so the trait is a constraint only.
	// `def me.name = me.path.to.field`: another name for a field at a path inside this type.
	internal sealed class PathAlias
	{
		internal Token name;
		internal Token[] path = [];
	}

	internal List<PathAlias>? pathAliases;
	// For a trait: the fields it declares, each parsed again in a type that takes the trait.
	internal struct TraitField { internal Token name; internal Parser parser; }
	internal readonly System.Collections.Generic.List<TraitField> traitFields = new();

	internal PathAlias? findPathAlias(Token name)
	{
		TypeDefine? type = this;
		while (type != null)
		{
			if (type.pathAliases != null)
			{
				foreach (var alias in type.pathAliases)
				{
					if (alias.name.isText(name)) return alias;
				}
			}
			type = type.getBaseDefine();
		}
		return null;
	}

	private VarDefine? findMemberField(Token name)
	{
		TypeDefine? type = this;
		while (type != null)
		{
			if (type.definition is CodeScope scope && scope.varDefines != null)
			{
				foreach (var field in scope.varDefines)
				{
					if (field.isMember() && field.nameToken.isText(name)) return field;
				}
			}
			type = type.getBaseDefine();
		}
		return null;
	}

	// Each path names fields that exist, and no alias takes the name of a field or a function.
	private void validatePathAliases()
	{
		if (this.pathAliases == null) return;
		foreach (var alias in this.pathAliases)
		{
			var name = alias.name.toText();
			if (this.findMemberField(alias.name) != null)
				throw new Compiler.Error($"`{name}` is already a field of `{this.nameToken.toText()}`, so it cannot also name a path: {alias.name.toError()}");
			if (this.definition is CodeScope { funcDefines: not null } scope)
			{
				foreach (var function in scope.funcDefines)
				{
					if (function.meToken != null && function.nameToken.isText(alias.name))
						throw new Compiler.Error($"`{name}` is already a function of `{this.nameToken.toText()}`, so it cannot also name a path: {alias.name.toError()}");
				}
			}

			var current = this;
			var written = this.nodeHost != null ? "it" : "me";
			foreach (var step in alias.path)
			{
				var nested = current.findPathAlias(step);
				var field = nested == null ? current.findMemberField(step) : null;
				if (nested == null && field == null)
					throw new Compiler.Error($"`{written}` has no field `{step.toText()}`, so `{name}` names nothing: {step.toError()}");
				written += "." + step.toText();
				if (nested != null)
				{
					// Another alias on the way: follow where it leads.
					foreach (var inner in nested.path)
					{
						var innerField = current.findMemberField(inner);
						var innerType = innerField?.getTypeDefine();
						innerType = innerType?.getTypeDefine() ?? innerType;
						if (innerType == null) break;
						current = innerType;
					}
					continue;
				}
				var next = field!.getTypeDefine();
				next = next?.getTypeDefine() ?? next;
				if (next == null) break;
				current = next;
			}
		}
	}

	// For an anonymous node (`var me.body { ... }`): the type it is part of, the type or node that holds its
	// field, and the name of that field.
	internal TypeDefine? nodeHost;
	internal TypeDefine? nodeParent;
	internal string? nodeField;

	// The type as a program writes it, for a message. A node has no name of its own (`Scene_panel_start` is the
	// compiler's), so it is named by its path from the type it is part of: `me.panel.start`.
	internal string writtenName()
	{
		if (this.nodeHost == null || this.nodeField == null) return this.nameToken.toText();
		var path = "";
		for (var node = this; node != null && node.nodeHost != null && node.nodeField != null; node = node.nodeParent) path = "." + node.nodeField + path;
		return "me" + path;
	}

	internal TypeDefine? traitCategory; // For a `trait` with a base: the header type of the category that may implement it.

	// `GPU.Shader`, or a trait with it as its base: what a shader module takes.
	internal bool isShaderTrait()
	{
		return this.isTrait() && (Compiler.isShaderRoot(this) || (this.traitCategory != null && Compiler.isShaderRoot(this.traitCategory)));
	}

	// A trait for types declares functions with `me`. A kind of shader is taken by a module, which has no `me`.
	// `GPU.Shader` itself declares what a shader offers as a value, with `me`.
	private void validateTraitMembers()
	{
		var isShader = this.isShaderTrait() && !Compiler.isShaderRoot(this);
		if (isShader && this.traitFields.Count != 0)
			throw new Compiler.Error($"`{this.nameToken.toText()}` is a kind of shader, which a module takes, so it declares no field: {this.traitFields[0].name.toError()}");
		if (this.definition is not CodeScope { funcDefines: not null } scope) return;
		foreach (var function in scope.funcDefines)
		{
			// Only what the trait writes: the compiler gives every trait functions of its own.
			if (function.nameToken.isGenerated()) continue;
			if (isShader && function.meToken != null)
				throw new Compiler.Error($"`{this.nameToken.toText()}` is a kind of shader, which a module takes, so its functions are written without `me`, as `func {function.nameToken.toText()}(...)`: {function.nameToken.toError()}");
			if (!isShader && function.meToken == null)
				throw new Compiler.Error($"A `trait` declares member functions only, as `func me.name(...)`: {function.nameToken.toError()}" + Compiler.guide("trait"));
		}
	}

	// The traits this type implements itself, each by one `impl Type as Trait`.
	internal List<TraitImpl>? traitImpls;

	internal bool isTrait()
	{
		return this.keyToken.kind == Token.Kind.TraitKeyword;
	}

	// The table of an implementing type starts with its two destructors, then holds the trait's functions as declared.
	internal const int traitFixedSlots = 2;

	internal List<FuncDefine> traitFunctions()
	{
		var functions = new List<FuncDefine>();
		if (this.definition is CodeScope scope && scope.funcDefines != null)
		{
			foreach (var function in scope.funcDefines)
			{
				if (function != this.freeFuncDefine && function != this.killFuncDefine) functions.Add(function);
			}
		}
		return functions;
	}

	internal int traitSlot(FuncDefine function)
	{
		if (function == this.freeFuncDefine) return 0;
		if (function == this.killFuncDefine) return 1;
		var index = this.traitFunctions().IndexOf(function);
		return index < 0 ? -1 : index + traitFixedSlots;
	}

	// The `impl` that makes this type implement `trait`: its own, or the one of a base type.
	// A `struct` or `piece` that declares no `==` compares field by field when every field compares: a number,
	// a `Bool`, an enum, a `Text`, a reference to an `object` or `entity`, or such a struct or piece.
	// `name` is the type as it is used, so the fields of a generic type have their types.
	internal static bool comparesByFields(TypeName? name, int depth = 0)
	{
		if (name == null || depth > 16) return false;
		if (name.hasPointerMarks() || name.isWeak() || name.hasQuestionMark()) return false;
		var define = name.getTypeDefine();
		define = define?.getTypeDefine() ?? define;
		if (define == null || define is GenericDefine || define.isNumeric || define.isBoolean) return false;
		if (!define.isStruct() && define.keyToken.kind != Token.Kind.PieceKeyword) return false;
		if (define == Compiler.ezType_Text?.getTypeDefine()) return false; // Compared by its characters.
		if (define.hasAttribute<CAttribute>() || define.getBaseDefine() != null || define.findEqualOperator() != null) return false;
		if (define.definition is not CodeScope { varDefines: not null } scope) return false;

		var hasField = false;
		foreach (var field in scope.varDefines)
		{
			if (field.meToken == null) continue;
			hasField = true;
			var fieldType = field.getTypeName()?.substituteGenerics(name);
			if (fieldType == null || fieldType.hasPointerMarks()) return false;
			var fieldDefine = fieldType.getTypeDefine();
			fieldDefine = fieldDefine?.getTypeDefine() ?? fieldDefine;
			if (fieldDefine == null) return false;

			// A reference to an `object` or `entity` compares as the instance.
			var isInstance = fieldDefine is not GenericDefine && !fieldDefine.isTrait() && (fieldDefine.isObject() || fieldDefine.isEntity());
			if (fieldType.isWeak() || fieldType.hasQuestionMark())
			{
				if (!isInstance) return false;
				continue;
			}
			if (isInstance)
			{
				if (fieldDefine.findEqualOperator() != null) return false;
				continue;
			}
			if (fieldDefine == Compiler.ezType_Text?.getTypeDefine()) continue;
			if (fieldDefine is GenericDefine parameter)
			{
				// Inside generic code: the parameter must be known to compare.
				if (parameter.getBuiltInConstraint() == GenericDefine.BuiltIn.Numeric || parameter.getConstraint() == Compiler.ezTrait_Equal) continue;
				return false;
			}
			if (fieldDefine.isNumeric || fieldDefine.isBoolean || fieldDefine.isEnum()) continue;
			if (!comparesByFields(fieldType, depth + 1)) return false;
		}
		return hasField;
	}

	// The `==` this type declares, itself or in a base type.
	internal FuncDefine? findEqualOperator()
	{
		for (TypeDefine? type = this; type != null; type = type.getBaseDefine())
		{
			if (type.definition is not CodeScope { funcDefines: not null } scope) continue;
			foreach (var function in scope.funcDefines)
			{
				if (function.nameToken.kind == Token.Kind.IsEqualOperator && function.meToken != null) return function;
			}
		}
		return null;
	}

	internal bool isBuiltInTrait()
	{
		return this == Compiler.ezTrait_Object || this == Compiler.ezTrait_Entity;
	}

	// How this type implements `Object` or `Entity`: every type of the category does, with no function to supply.
	private TraitImpl? builtInImpl;

	internal TraitImpl? findBuiltInImpl()
	{
		if (this.builtInImpl != null) return this.builtInImpl;
		if (this.isTrait() || InitDefault.isHeaderType(this) || this is GenericDefine) return null;
		TypeDefine? trait = null;
		if (this.isObject()) trait = Compiler.ezTrait_Object;
		else if (this.isEntity()) trait = Compiler.ezTrait_Entity;
		if (trait == null || this.ownModule == null) return null;
		this.builtInImpl = new TraitImpl(this, trait, this.ownModule, this.nameToken, false);
		return this.builtInImpl;
	}

	internal TraitImpl? findTraitImpl(TypeDefine trait)
	{
		if (trait.isBuiltInTrait())
		{
			var builtIn = this.findBuiltInImpl();
			return builtIn != null && builtIn.trait == trait ? builtIn : null;
		}
		for (TypeDefine? type = this; type != null; type = type.getBaseDefine())
		{
			if (type.traitImpls == null) continue;
			foreach (var impl in type.traitImpls)
			{
				if (impl.trait == trait) return impl;
			}
		}
		return null;
	}

	private sealed record AssignmentConstraint(TypeName target, TypeName source, Token token);
	private List<AssignmentConstraint>? genericAssignments;

	internal void recordGenericAssignment(TypeName target, TypeName source, Token token)
	{
		if (!target.dependsOn(this) && !source.dependsOn(this)) return;
		(this.genericAssignments ??= new()).Add(new AssignmentConstraint(target, source, token));
	}

	// ---


	// A derived type cannot declare a function a base type has: a call would pick one by the static type of the
	// instance, without a rule that says so. What redeclaring means is decided with `trait`.
	private void validateBaseFunctions()
	{
		if (this.definition is not CodeScope { funcDefines: not null } scope) return;
		var baseType = this.getBaseDefine();
		while (baseType != null && !InitDefault.isHeaderType(baseType))
		{
			if (baseType.definition is CodeScope { funcDefines: not null } baseScope)
			{
				foreach (var own in scope.funcDefines)
				{
					if (own.nameToken.isGenerated() || own.keyToken.isGenerated()) continue;
					if (own.keyToken.kind == Token.Kind.InitKeyword || own.keyToken.kind == Token.Kind.FiniKeyword) continue;
					foreach (var inherited in baseScope.funcDefines)
					{
						if (inherited.keyToken.kind != own.keyToken.kind || (inherited.meToken == null) != (own.meToken == null)) continue;
						if (!inherited.nameToken.isText(own.nameToken) || !hasSameParameters(own, inherited)) continue;
						throw new Compiler.Error($"`{this.nameToken.toText()}` cannot declare `{own.nameToken.toText()}`: its base `{baseType.nameToken.toText()}` has a function with this name and these parameters ({inherited.nameToken.toError()}). Give it another name: {own.nameToken.toError()}");
					}
				}
			}
			baseType = baseType.getBaseDefine();
		}
	}

	internal static bool hasSameParameters(FuncDefine first, FuncDefine second)
	{
		var firstCount = first.parameters == null ? 0 : first.parameters.Length;
		var secondCount = second.parameters == null ? 0 : second.parameters.Length;
		if (firstCount != secondCount) return false;
		for (var i = 0; i < firstCount; ++i)
		{
			var a = first.parameters![i];
			var b = second.parameters![i];
			if (a.keyToken.kind != b.keyToken.kind) return false;
			var aType = a.getTypeName();
			var bType = b.getTypeName();
			if (aType == null || bType == null || !UsedGenerics.typeNamesMatch(aType, bType)) return false;
		}
		return true;
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		this.validateBaseFunctions();
		AutoCopy.validate(this);
		if (this.hasAttribute<IntegerAttribute>() || this.hasAttribute<DecimalAttribute>())
		{
			if (!this.hasAttribute<CAttribute>())
				throw new Compiler.Error($"Numeric type requires explicit extern size and alignment: {this.nameToken.toError()}");
			this.externLayout = MemoryLayout.resolve(this.getTypeName()!);
		}
		if (this.baseTypeNode != null)
		{
			var baseResolveScope = (this.definition is CodeScope selfTypeScope) ? selfTypeScope : ownScope;
			this.baseTypeNode.resolveStatements(ownModule, baseResolveScope, null, caller);
		}

		var definitionScope = this.definition is Assignment ? new CodeScope { owner = this } : ownScope;
		this.definition?.resolveStatements(ownModule, definitionScope);
	}

	// ---

	private bool hasFreeFunc()
	{
		return this.isTrait() ||
			this.isOwningHeapType() ||
			this.isEntity() ||
			this.isAspect() ||
			this.isOwningInlineType();
	}

	private void injectFreeFuncDefs()
	{
		if (this.ownModule == null) return; // TODO: Throw error?
		if (this.definition is not CodeScope codeDef) return; // TODO: Throw error?

		freeFuncDefine = this.injectDestructor(codeDef, _free_NameToken);
		if (this.hasSendFunc()) sendFuncDefine = this.injectDestructor(codeDef, _send_NameToken);
		if (this.isTrait())
		{
			// Declarations: the table of the implementing type holds its destructors.
			killFuncDefine = this.injectDestructor(codeDef, _kill_NameToken);
			freeFuncDefine.isDeclaration = true;
			killFuncDefine.isDeclaration = true;
			return;
		}
		if (this.isOwningInlineType() || this.isAspect())
		{
			killFuncDefine = this.injectDestructor(codeDef, _kill_NameToken);
			return;
		}
		
		if (!this.isHeapType() || this.hasAttribute<CAttribute>()) return;
		
		killFuncDefine = this.injectDestructor(codeDef, _kill_NameToken);
		// For an object it is filled in, and used, only when the object turns out to hold aspects.
		if (this.isEntity() || this.isObject()) abortFuncDefine = this.injectDestructor(codeDef, _abort_NameToken);
		// Filled in, and used, only when the type turns out to have a mode.
		if (this.isEntity() || this.isObject()) modeFuncDefine = this.injectDestructor(codeDef, Mode.func_NameToken);
				
		Node makeRootType() => new DotOperator(
			Token.DotOperator,
			new TypeName(Token.C, null, null),
			new TypeName(Compiler.cType_Void!.nameToken, null, [Token.MultiplyOperator])
		);
		
		// The head of the lost list. Each `free` scope the type is registered with owns what lies above its marker.
		lostRoot = codeDef.injectVarDefine(_lost_NameToken, makeRootType(), this.ownModule, this, true);
		lostRoot.isCompilerGenerated = true;
		lostRoot.isThreadLocal = !this.isEntity();

		// The free depth of the scope this type is currently registered with, or zero.
		var depthType = new DotOperator(
			Token.DotOperator,
			new TypeName(Token.C, null, null),
			new TypeName(Compiler.cType_Size!.nameToken, null, null)
		);
		lostDepth = codeDef.injectVarDefine(_lost_depth_NameToken, depthType, this.ownModule, this, true);
		lostDepth.isCompilerGenerated = true;
		lostDepth.isThreadLocal = !this.isEntity();
		
		if (this.isMemory()) return;
		
		deadRoot = codeDef.injectVarDefine(_dead_NameToken, makeRootType(), this.ownModule, this, true);
		deadRoot.isCompilerGenerated = true;
		deadRoot.isThreadLocal = !this.isEntity();
	}

	// An `object`, a `piece` and a `tuple` may go to another thread. An entity and an aspect stay with the storage.
	private bool hasSendFunc()
	{
		if (this is GenericDefine || this.hasAttribute<CAttribute>() || this.definition is not CodeScope) return false;
		if (this.isTrait() || this.isEntity() || this.isAspect() || this.isMemory()) return false;
		return this.isOwningInlineType() || this.keyToken.kind == Token.Kind.ObjectKeyword;
	}

	// `_send`: sends each owned field, then runs the `send()` members, base first.
	private void injectSendFuncCode()
	{
		if (this.sendFuncDefine?.definition is not CodeScope body) return;
		// A raw owner keeps its items where the compiler does not look, so it says itself how they are sent.
		if (this.hasAttribute<SendsAttribute>() && this.sender == null && this.finalizer != null && this.definition is CodeScope ownScope && ownScope.varDefines != null)
		{
			foreach (var varDef in ownScope.varDefines)
			{
				if (!varDef.isMember()) continue;
				var varType = varDef.getTypeName();
				if (varType == null || (varDef.flexibleArrayToken == null && !varType.hasPointerMarks())) continue;
				var itemDefine = varDef.getTypeDefine();
				if ((itemDefine?.getTypeDefine() ?? itemDefine) is not GenericDefine { valueType: null } item) continue;
				throw new Compiler.Error($"`{this.nameToken.toText()}` is marked `@sends` and keeps values of `{item.nameToken.toText()}` behind `{varDef.nameToken.toText()}`, where the compiler does not follow them. Declare `send() {{ ... }}` beside `fini`, with a `send` of each value: {this.nameToken.toError()}");
			}
		}
		for (TypeDefine? currentType = this; currentType != null; currentType = currentType.getBaseDefine())
		{
			if (currentType.definition is not CodeScope currentCodeDef || currentCodeDef.varDefines == null) continue;
			foreach (var varDef in currentCodeDef.varDefines)
			{
				if (!isSentField(varDef)) continue;
				var memberExpr = new DotOperator(Token.DotOperator, new Name(Token.MeKeyword), new Name(varDef.nameToken));
				body.addNode(new SendAction(this.ownModule, this.sendFuncDefine, body, Token.Name("send"), memberExpr) { memberOwner = currentType });
			}
		}
		var senders = new List<FuncDefine>();
		for (TypeDefine? type = this; type != null; type = type.getBaseDefine())
		{
			if (type.sender != null) senders.Insert(0, type.sender);
		}
		foreach (var senderDefine in senders)
		{
			var method = new Name(senderDefine.nameToken) { define = senderDefine, isPrebound = true };
			var target = new DotOperator(Token.DotOperator, new Name(Token.MeKeyword), method);
			body.addNode(new Call(target, Token.OpenParameter, Token.CloseParameter));
		}
	}

	// A field whose value the record owns. An `@unsafe` field is the business of the type's own `send()`.
	private static bool isSentField(VarDefine varDef)
	{
		if (!varDef.isMember() || varDef.isRef() || varDef.isOut() || varDef.hasAttribute<UnsafeAttribute>()) return false;
		var varType = varDef.getTypeName();
		if (varType == null || varType.isWeak() || varType.hasPointerMarks()) return false;
		return varDef.getTypeDefine() != null;
	}

	// True when a value of this type may hold something that `_send` has to change: a type with a `send()` in it.
	// A type parameter counts, since what it stands for is not known here.
	internal static bool needsSend(TypeName? typeName, HashSet<TypeDefine>? seen = null)
	{
		if (typeName == null || typeName.isWeak() || typeName.hasPointerMarks()) return false;
		var define = typeName.getTypeDefine();
		define = define?.getTypeDefine() ?? define;
		if (define == null) return false;
		if (define is GenericDefine generic) return generic.valueType == null;
		if (define.sendFuncDefine == null) return false;
		seen ??= new HashSet<TypeDefine>();
		if (!seen.Add(define)) return false;
		for (TypeDefine? type = define; type != null; type = type.getBaseDefine())
		{
			if (type.sender != null) return true;
			if (type.definition is not CodeScope scope || scope.varDefines == null) continue;
			foreach (var varDef in scope.varDefines)
			{
				if (isSentField(varDef) && needsSend(varDef.getTypeName(), seen)) return true;
			}
		}
		return false;
	}

	internal static void useSend(Module? module, TypeName typeName, TypeDefine actual)
	{
		if (actual.sendFuncDefine == null || !needsSend(typeName)) return;
		module?.addUsedTypeDefine(actual);
		module?.addUsedFuncDefine(actual.sendFuncDefine);
		if (actual.sendFuncDefine.ownModule != module) actual.sendFuncDefine.isUsedByOtherModules = true;
	}

	internal void registerGenericSendAction(SendAction sendAction)
	{
		this.genericSendActions = (this.genericSendActions == null)
			? [sendAction]
			: this.genericSendActions.Add(sendAction);

		if (this.usedGenerics != null)
		{
			foreach (var usedGen in this.usedGenerics)
			{
				var contextTypeName = this.makeInstantiatedTypeName(usedGen);
				this.validateGenericSendAction(sendAction, contextTypeName);
			}
		}
	}

	// A `send` of a generic-typed value runs the `_send` of whatever the specialization puts there.
	internal void validateGenericSendAction(SendAction sendAction, TypeName? contextTypeName)
	{
		var subTypeName = sendAction.node.getTypeName();
		if (sendAction.memberOwner != null && sendAction.memberOwner != this)
		{
			var baseName = this.baseTypeNameOf(sendAction.memberOwner, contextTypeName);
			if (baseName != null) subTypeName = subTypeName?.substituteGenerics(baseName);
		}
		else if (contextTypeName != null)
		{
			subTypeName = subTypeName?.substituteGenerics(contextTypeName);
		}
		var subTypeDef = subTypeName?.getTypeDefine();
		if (subTypeName == null || subTypeDef == null || subTypeName.isWeak() || subTypeName.hasPointerMarks()) return;
		var actualSubTypeDef = subTypeDef.getTypeDefine() ?? subTypeDef;
		if (actualSubTypeDef is GenericDefine) return;
		useSend(this.ownModule, subTypeName, actualSubTypeDef);
	}

	private FuncDefine injectDestructor(CodeScope codeDef, Token name)
	{
		var func = new FuncDefine(
			this.ownModule,
			this,
			codeDef,
			Token.FuncKeyword,
			Token.MeKeyword,
			name,
			null,
			null,
			null
		);

		func.setDefinition(new CodeScope());
		codeDef.addNode(func);
		return func;
	}

	private void injectFreeFuncCode()
	{
		if (this.ownModule == null) return; // TODO: Throw error?
		if (this.definition is not CodeScope) return; // TODO: Throw error?

		if (this.freeFuncDefine == null || this.isTrait()) return;
		if (this.isOwningInlineType() || this.isAspect())
		{
			if (this.killFuncDefine?.definition is CodeScope killCode && this.freeFuncDefine.definition is CodeScope freeCode)
			{
				// Inline storage cannot wait on a lost list, so `fini` runs at the drop on both paths.
				this.injectFinalizerCalls(killCode);
				this.injectFreeMemberCalls(killCode, this, new Name(Token.MeKeyword), this.killFuncDefine, false);
				// `_free` drops owned members through their own `_free`, so each heap member defers while a free scope is active.
				this.injectFinalizerCalls(freeCode);
				this.injectFreeMemberCalls(freeCode, this, new Name(Token.MeKeyword), this.freeFuncDefine, true);
				// A piece with aspects gives its row back where it is dropped.
				if (this.isPiece() && this.isAspectHost())
				{
					this.injectEntityRemoval(killCode, this.killFuncDefine);
					killCode.resolveStructure(this.ownModule, this.definition as CodeScope);
					this.injectEntityRemoval(freeCode, this.freeFuncDefine);
					freeCode.resolveStructure(this.ownModule, this.definition as CodeScope);
				}
			}
			return;
		}

		if (this.abortFuncDefine != null && this.abortFuncDefine.definition is CodeScope abortCode &&
			this != Compiler.ezType_Entity && this.deadRoot != null && this.isStorageHost())
		{
			this.injectEntityRemoval(abortCode, this.abortFuncDefine);
			abortCode.resolveStructure(this.ownModule, this.definition as CodeScope);
			abortCode.addNode(assign(heapMember(Token.MeKeyword, objectGenID_Name), new BinaryOperator(Token.PlusOperator, heapMember(Token.MeKeyword, objectGenID_Name), new IntegerLiteral(Token.OneLiteral))));
			abortCode.addNode(assign(heapMember(Token.MeKeyword, objectNext_Name), this.deadRootName()));
			abortCode.addNode(assign(this.deadRootName(), new Name(Token.MeKeyword)));
		}

		var destructor = this.killFuncDefine ?? this.freeFuncDefine;
		if (destructor.definition is not CodeScope funcCodeDef) return;

		if (this.killFuncDefine != null)
		{
			this.injectFreeDispatch();
		}

		this.injectFinalizerCalls(funcCodeDef);

		// Walk this type, its base types, and embedded aspects to add owned-member drops.
		this.injectFreeMemberCalls(funcCodeDef, this, new Name(Token.MeKeyword), destructor, false);
		if ((this.isEntity() && this != Compiler.ezType_Entity) || this.isAspectHost())
		{
			this.injectEntityRemoval(funcCodeDef, destructor);
			funcCodeDef.resolveStructure(this.ownModule, this.definition as CodeScope);
		}

		if (this.deadRoot != null)
		{
			Node generation() => heapMember(Token.MeKeyword, objectGenID_Name);
			
			if (!this.isError()) funcCodeDef.addNode(assign(generation(), new BinaryOperator(Token.PlusOperator, generation(), new IntegerLiteral(Token.OneLiteral))));
			funcCodeDef.addNode(assign(heapMember(Token.MeKeyword, objectNext_Name), this.deadRootName()));
			funcCodeDef.addNode(assign(this.deadRootName(), new Name(Token.MeKeyword)));
		}
		else if (this.isMemory() && this.killFuncDefine != null)
		{
			var pointer = new BinaryOperator(
				Token.CastOperator,
				new Name(Token.MeKeyword),
				new DotOperator(
					Token.DotOperator,
					new TypeName(Token.C, null, null),
					new TypeName(Token.C_Void, null, [Token.MultiplyOperator])
				)
			);

			funcCodeDef.addNode(allocatorCall(Token.Ez_RAM_freeFlex, pointer));
		}
	}

	private Name deadRootName() =>
		new Name(this.deadRoot!.nameToken) { define = this.deadRoot };

	private static Node heapMember(Token instance, string member) =>
		new DotOperator(
			Token.DotOperator,
			new Name(instance),
			new Name(Token.Name(member))
		);

	private static Node assign(Node target, Node value) =>
		new BinaryOperator(Token.EqualOperator, target, value);

	internal static Call heapLibraryCall(Token name, params Node[] arguments) =>
		new Call(
			new DotOperator(
				Token.DotOperator,
				new DotOperator(
					Token.DotOperator,
					new TypeName(Token.C, null, null),
					new TypeName(Token.C_Lib, null, null)
				),
				new Name(name)
			),
			Token.OpenParameter,
			Token.CloseParameter,
			arguments
		);

	private static Call allocatorCall(Token name, params Node[] arguments) =>
		new Call(
			new DotOperator(Token.DotOperator, new DotOperator(Token.DotOperator, new TypeName(Token.Ez, null, null), new TypeName(Token.Ez_RAM, null, null)), new Name(name)),
			Token.OpenParameter,
			Token.CloseParameter,
			arguments
		);

	internal Node[] buildHeapAllocation(FuncDefine function, CodeScope scope, Token instance, TypeName type, Node? tailSize = null)
	{
		var isEntity = this.isEntity();
		var variable = new VarDefine(this.ownModule, function, scope, isEntity ? Token.RefKeyword : Token.OutKeyword, null, instance, type, null, null)
		{
			isCompilerGenerated = true
		};
		
		Node size = heapLibraryCall(Token.C_sizeof, type);
		if (tailSize != null)
		{
			size = new BinaryOperator(Token.PlusOperator, heapLibraryCall(Token.C_sizeof, Compiler.ezType_Memory!.makeSelfTypeName()), tailSize);
			return [
				variable,
				assign(new Name(instance), allocatorCall(Token.Ez_RAM_allocFlex, size)),
				assign(heapMember(instance, objectNext_Name), new Literal(Token.NoneLiteral))
			];
		}
		
		var reuse = new LocalScope();
		reuse.addNode(assign(new Name(instance), this.deadRootName()));
		reuse.addNode(assign(this.deadRootName(), heapMember(instance, objectNext_Name)));
		
		var fresh = new LocalScope();
		Node allocationCall = allocatorCall(Token.Ez_RAM_allocFlex, size);
		if (this.isObject() || this.isError() || isEntity)
		{
			var alignment = new Call(new DotOperator(Token.DotOperator, new TypeName(Token.C, null, null),
				new Name(Token.Ez_RAM_alignof)), Token.OpenParameter, Token.CloseParameter, [type]);
			allocationCall = allocatorCall(Token.Ez_RAM_allocFixed, size, alignment);
		}
		fresh.addNode(assign(new Name(instance), allocationCall));
		if (!this.isError()) fresh.addNode(assign(heapMember(instance, objectGenID_Name), new IntegerLiteral(Token.ZeroLiteral)));
		fresh.addNode(assign(heapMember(instance, objectNext_Name), new Literal(Token.NoneLiteral)));

		Node[] allocation = [
			variable,
			new IfAction(this.ownModule, function, scope, Token.IfKeyword, this.deadRootName(), reuse),
			new ElseAction(this.ownModule, function, scope, Token.ElseKeyword, null, fresh)
		];

		if (isEntity || this.isAspectHost())
		{
			return [.. allocation, .. this.buildEntityRegistrationNodes(instance, function, scope)];
		}
		
		return allocation;
	}

	private void injectFreeDispatch()
	{
		var scope = (CodeScope)this.freeFuncDefine!.definition!;

		// `Lowering.lowerFreeDeferral` puts the deferral to the lost list in front of this call.
		scope.addNode(
			new Call(
				new DotOperator(
					Token.DotOperator,
					new Name(Token.MeKeyword),
					new Name(this.killFuncDefine!.nameToken) { define = this.killFuncDefine }
				),
				Token.OpenParameter,
				Token.CloseParameter
			)
		);
	}

	private static Call memberDestructorCall(Node receiver, Token name) =>
		new Call(new DotOperator(Token.DotOperator, receiver, new Name(name)), Token.OpenParameter, Token.CloseParameter);

	private void injectFinalizerCalls(CodeScope body)
	{
		for (TypeDefine? type = this; type != null; type = type.getBaseDefine())
		{
			if (type.finalizer is not FuncDefine finalizer) continue;
			
			var method = new Name(finalizer.nameToken) { define = finalizer, isPrebound = true };
			var target = new DotOperator(Token.DotOperator, new Name(Token.MeKeyword), method);

			body.addNode(new Call(target, Token.OpenParameter, Token.CloseParameter));
		}
	}

	private void injectFreeMemberCalls(CodeScope funcCodeDef, TypeDefine ownerType, Node rootExpr, FuncDefine? destructor, bool deferHeapDrops, bool exitOnly = false)
	{
		TypeDefine? currentType = ownerType;
		while (currentType != null)
		{
			if (currentType.definition is CodeScope currentCodeDef && currentCodeDef.varDefines != null)
			{
				// The fields of a type go from the last declared to the first, as locals do, and those of its base after
				// them. So a field may be made from one declared before it (`@needs`).
				for (int fieldIndex = currentCodeDef.varDefines.Length - 1; fieldIndex >= 0; --fieldIndex)
				{
					var varDef = currentCodeDef.varDefines[fieldIndex];
					if (!varDef.isMember()) continue; // Skip globals.
					if (varDef.isRef()) continue; // Skip ref bindings.
					if (varDef.isOut()) continue; // Skip out bindings -- Safety enforced elsewhere.
					if (varDef.hasAttribute<UnsafeAttribute>()) continue; // The type's own code manages an `@unsafe` field.

					var varType = varDef.getTypeName()!;
					if (varType.isWeak()) continue; // Skip weak references.
					if (varType.hasPointerMarks()) continue; // Skip raw pointers.

					var varTypeDef = varDef.getTypeDefine();
					if (varTypeDef == null) continue;

					var actualVarTypeDef = varTypeDef.getTypeDefine() ?? varTypeDef;
					var memberExpr = new DotOperator(
						Token.DotOperator,
						rootExpr,
						new Name(varDef.nameToken)
					);

					if (actualVarTypeDef is GenericDefine { valueType: null })
					{
						// A field of a generic type owns whatever its specialization stores there.
						// TODO: finalize such a field at program exit too (`exitOnly`).
						if (exitOnly) continue;
						funcCodeDef.addNode(new FreeAction(this.ownModule, destructor, funcCodeDef, Token.FreeKeyword, memberExpr) { usesKill = !deferHeapDrops, memberOwner = currentType });
						continue;
					}

					var isInline = actualVarTypeDef.isOwningInlineType() || actualVarTypeDef.isAspect();
					if (isInline || (actualVarTypeDef.isHeapType() && !actualVarTypeDef.hasAttribute<CAttribute>()))
					{
						Call memberKillCall;
						if (exitOnly)
						{
							var exit = actualVarTypeDef.prepareExitFinalizer();
							if (exit == null) continue;

							var method = new Name(exit.nameToken) { define = exit, isPrebound = true };
							memberKillCall = new Call(new DotOperator(Token.DotOperator, memberExpr, method), Token.OpenParameter, Token.CloseParameter);
						}
						else
						{
							memberKillCall = memberDestructorCall(memberExpr, deferHeapDrops ? _free_NameToken : _kill_NameToken);
						}

						if (!varDef.isOptional())
						{
							// Ez: `<memberFreeCall>`
							funcCodeDef.addNode(memberKillCall);
						}
						else
						{
							// Ez: `if <rootExpr>.member != nil { <memberFreeCall> }`
							var memberFreeIfAction = new IfAction(
								this.ownModule,
								destructor,
								funcCodeDef,
								Token.IfKeyword,
								new BinaryOperator(
									Token.NotEqualOperator,
									new DotOperator(
										Token.DotOperator,
										rootExpr,
										new Name(varDef.nameToken)
									),
									new Literal(Token.NoneLiteral)
								),
								new LocalScope() {
									openToken = Token.OpenBrace,
									closeToken = Token.CloseBrace,
									nodes = new Node[] { memberKillCall }
								}
							);

							funcCodeDef.addNode(memberFreeIfAction);
						}
					}
				}
			}

			currentType = currentType.getBaseDefine();
		}
	}

	// Bound once during structure resolution. Consumers must not resolve or mutate it.
	internal TypeName selfTypeName { get; private set; } = null!;

	public TypeName makeSelfTypeName() => this.createSelfTypeName(false);

	private TypeName createSelfTypeName(bool bind)
	{
		Generic[]? genericArgs = null;
		if (this.genericDefines != null)
		{
			genericArgs = new Generic[this.genericDefines.Length];
			for (int i = 0; i < this.genericDefines.Length; ++i)
			{
				var parameter = this.genericDefines[i];
				if (parameter.valueType == null)
				{
					var name = new TypeName(parameter.nameToken, null, null);
					if (bind) name.define = name.typeDefine = parameter;
					genericArgs[i] = new Generic(name) { typeName = bind ? name : null };
				}
				else
				{
					var name = new Name(parameter.nameToken);
					if (bind) name.define = parameter;
					genericArgs[i] = new Generic(name) { typeName = bind ? parameter.valueType.getTypeName() : null };
				}
			}
		}

		var self = new TypeName(this.nameToken, genericArgs, null);
		if (bind) self.define = self.typeDefine = this;
		return self;
	}

	// A `piece` that stays where it is: a node of its host, or one whose aspects are stored outside it.
	// It is only ever borrowed.
	public bool isPinnedPiece() { return this.nodeHost != null || this.hasAspectMembers(); }

	internal string describePinned()
	{
		if (this.nodeHost != null) return $"A node of `{this.nodeHost.nameToken.toText()}` is part of it and";
		return "A `piece` containing `aspect` fields";
	}

	public bool hasAspectMembers()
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
						if (!varDef.isMember() || varDef.isCompilerGenerated) continue;

						var varTypeName = varDef.getTypeName();
						if (varTypeName == null || varTypeName.hasPointerMarks()) continue;

						var varTypeDef = varDef.getTypeDefine();
						if (varTypeDef == null) continue;

						var actualVarTypeDef = varTypeDef.getTypeDefine() ?? varTypeDef;
						if (actualVarTypeDef.keyToken.kind == Token.Kind.AspectKeyword)
						{
							return true;
						}
						if (actualVarTypeDef.keyToken.kind == Token.Kind.PieceKeyword &&
							actualVarTypeDef != this &&
							actualVarTypeDef.hasAspectMembers())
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

	private bool isCheckingRawMemory;

	// True when a copy of the type would share raw memory that its finalizer releases: the type, a base or an owned
	// field declares a `fini` next to a raw pointer field. The generated copy duplicates the pointer, not what it points at.
	public bool ownsRawMemory()
	{
		if (this.isCheckingRawMemory || this.hasAttribute<CAttribute>()) return false;
		this.isCheckingRawMemory = true;

		try
		{
			TypeDefine? currentType = this;
			while (currentType != null)
			{
				if (currentType.definition is CodeScope currentCodeDef && currentCodeDef.varDefines != null)
				{
					foreach (var varDef in currentCodeDef.varDefines)
					{
						if (!varDef.isMember() || varDef.isCompilerGenerated) continue;

						var varTypeName = varDef.getTypeName();
						if (varTypeName == null) continue;
						if (varTypeName.hasPointerMarks())
						{
							// A type that writes its own `copy` says what happens to the memory.
							if (currentType.finalizer != null && currentType.copier == null) return true;
							continue;
						}
						if (varTypeName.isWeak() || !varDef.isVar()) continue;

						var varTypeDef = varDef.getTypeDefine();
						var actualVarTypeDef = varTypeDef?.getTypeDefine() ?? varTypeDef;
						if (actualVarTypeDef == null || actualVarTypeDef is GenericDefine) continue;
						if (actualVarTypeDef.isOwningModifierAllowed() && actualVarTypeDef.ownsRawMemory()) return true;
					}
				}

				currentType = currentType.getBaseDefine();
			}

			return false;
		}
		finally
		{
			this.isCheckingRawMemory = false;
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
		if (this is GenericDefine || this.isAlias() || this.isEnum() || this.hasAttribute<CAttribute>())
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
			actualTypeDef.hasAttribute<CAttribute>() ||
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
			throw new Compiler.Error($"Infinite type recursion detected in `{this.nameToken.toText()}`{fieldInfo}: recursive type cycles must be broken with `?`, `!`, or `*`" + Compiler.guide("recursion"));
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
							(fieldTypeName.hasQuestionMark() || fieldTypeName.isWeak()))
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
							case Token.Kind.ErrorKeyword:
							case Token.Kind.MemoryKeyword:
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
		if (this.hasAttribute<CAttribute>()) return false;
		if (this.definition is not CodeScope) return false;

		return this.keyToken.kind == Token.Kind.ObjectKeyword ||
			this.keyToken.kind == Token.Kind.EntityKeyword ||
			this.keyToken.kind == Token.Kind.TupleKeyword ||
			this.keyToken.kind == Token.Kind.PieceKeyword;
	}

	private void injectCopyFuncDefAndCode()
	{
		if (this.ownModule == null) return;
		if (this.definition is not CodeScope codeDef) return;

		var isObject = (this.keyToken.kind == Token.Kind.ObjectKeyword);
		var isEntity = (this.keyToken.kind == Token.Kind.EntityKeyword);
		var isTuple = (this.keyToken.kind == Token.Kind.TupleKeyword);
		if (this.isMemory()) return;
		Token? returnKeyToken = (isObject || isTuple)
			? Token.OutKeyword
			: (isEntity ? Token.RefKeyword : null);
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

		if (isObject || isEntity)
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

			foreach (var node in this.buildHeapAllocation(this.copyFuncDefine, funcCodeDef, _clone_NameToken, this.makeSelfTypeName()))
			{
				funcCodeDef.addNode(node);
			}
		}
		else
		{
			// Ez: `var/out _clone SelfType`
			var cloneVarDef = new VarDefine(
				this.ownModule,
				this.copyFuncDefine,
				funcCodeDef,
				isTuple ? Token.OutKeyword : Token.VarKeyword,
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
		this.injectCopyMemberAssignments(
			funcCodeDef,
			this,
			new Name(Token.MeKeyword),
			new Name(_clone_NameToken)
		);

		// Ez: `_clone._copied()`, base first: the user-written `copy` adjusts the record whose fields were just copied.
		var copiers = new List<FuncDefine>();
		for (TypeDefine? type = this; type != null; type = type.getBaseDefine())
		{
			if (type.copier != null) copiers.Insert(0, type.copier);
		}
		foreach (var copierDefine in copiers)
		{
			var method = new Name(copierDefine.nameToken) { define = copierDefine, isPrebound = true };
			var target = new DotOperator(Token.DotOperator, new Name(_clone_NameToken), method);
			funcCodeDef.addNode(new Call(target, Token.OpenParameter, Token.CloseParameter));
		}

		// Ez: `return take _clone` (or `return _clone` for non-`out` return)
		Node returnResult = (returnKeyToken != null && returnKeyToken.Value.kind == Token.Kind.OutKeyword)
			? new TakeAction(
				this.ownModule,
				this.copyFuncDefine,
				funcCodeDef,
				Token.TakeKeyword,
				new Name(_clone_NameToken)
			)
			: new Name(_clone_NameToken);

		funcCodeDef.addNode(
			new ReturnAction(
				this.ownModule,
				this.copyFuncDefine,
				funcCodeDef,
				Token.ReturnKeyword,
				returnResult
			)
		);

		this.copyFuncDefine.resolveStructure(this.ownModule, codeDef, null);
	}

	private void injectCopyMemberAssignments(
		CodeScope funcCodeDef,
		TypeDefine ownerType,
		Node sourceRootExpr,
		Node targetRootExpr
	)
	{
		TypeDefine? currentType = ownerType;
		while (currentType != null)
		{
			if (currentType == currentType.getHeapHeaderDefine()) break;
			if (currentType.definition is CodeScope currentCodeDef && currentCodeDef.varDefines != null)
			{
				foreach (var varDef in currentCodeDef.varDefines)
				{
					if (!varDef.isMember()) continue;

					var varTypeName = varDef.getTypeName();
					if (varTypeName == null) continue;

					var varTypeDef = varDef.getTypeDefine();
					var actualVarTypeDef = varTypeDef?.getTypeDefine() ?? varTypeDef;
					var isAspectMember = actualVarTypeDef != null && actualVarTypeDef.keyToken.kind == Token.Kind.AspectKeyword;

					Node memberSourceExpr = new DotOperator(
						Token.DotOperator,
						sourceRootExpr,
						new Name(varDef.nameToken)
					);

					Node memberTargetExpr = new DotOperator(
						Token.DotOperator,
						targetRootExpr,
						new Name(varDef.nameToken)
					);

					if (isAspectMember && !varTypeName.isWeak() && !varTypeName.hasPointerMarks())
					{
						this.injectCopyMemberAssignments(
							funcCodeDef,
							actualVarTypeDef!,
							memberSourceExpr,
							memberTargetExpr
						);
						continue;
					}

					var shouldDeepCopy = (varDef.isVar() || varDef.isOut()) &&
						!varTypeName.isWeak() &&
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
							memberTargetExpr,
							memberSourceExpr
						)
					);
				}
			}

			currentType = currentType.getBaseDefine();
		}
	}

	// ---

	private void injectEntityVars()
	{
		if (this.ownModule == null) return; // TODO: Throw error?
		if (this.definition is not CodeScope codeDef) return; // TODO: Throw error?

		// TODO: Use `Compiler.literalType_Size` once it's available.
		var sizeTypeNameToken = Compiler.ezType_Int!.nameToken;

		// Inject `global` ECS backing arrays (`entityArray` and `entityCount`).
		// A piece is stored inline in its host, so its array holds where each instance is.
		Token[] ptrMarks = this.isPiece() ? [Token.MultiplyOperator, Token.ArrayPointer] : [Token.ArrayPointer];
		var entityArrayVar = codeDef.injectVarDefine(entityArray_NameToken, this.nameToken, ptrMarks, this.ownModule, this, true);
		var entityCountVar = codeDef.injectVarDefine(entityCount_NameToken, sizeTypeNameToken, null, this.ownModule, this, true);
		codeDef.injectVarDefine(entityCapacity_NameToken, sizeTypeNameToken, null, this.ownModule, this, true);
	}

	internal IEnumerable<VarDefine> entityAspectFields()
	{
		TypeDefine? type = this;
		while (type != null && type.isEntity())
		{
			if (type.definition is CodeScope code && code.varDefines != null)
			{
				foreach (var field in code.varDefines)
				{
					if (field.isMember() && field.getTypeDefine()?.isAspect() == true)
					{
						yield return field;
					}
				}
			}

			type = type.getBaseDefine();
		}
	}

	// One aspect field of a host, in the root or in a node, with the array that stores it for every instance.
	internal sealed class AspectSlot
	{
		internal VarDefine field = null!;
		internal VarDefine[] path = []; // The node fields from the host down to the field's node.
		internal string arrayName = "";
	}

	// One place in a host's static structure: the root, or a node (`var me.body { ... }`) at some path.
	internal sealed class HostNode
	{
		internal VarDefine[] path = [];
		internal List<AspectSlot> slots = new();

		internal AspectSlot? find(TypeDefine? aspect)
		{
			foreach (var slot in this.slots)
			{
				if (slot.field.getTypeDefine() == aspect) return slot;
			}
			return null;
		}

		internal string describe()
		{
			var text = "me";
			foreach (var field in this.path) text += "." + field.nameToken.toText();
			return text;
		}
	}

	// An `object` or a named `piece` that holds aspects, in its root or in a node: like an entity, it has rows
	// of its own and an index into them.
	internal bool isAspectHost()
	{
		if ((!this.isObject() && !this.isPiece()) || this.nodeHost != null || this.isGeneric() || InitDefault.isHeaderType(this)) return false;
		return this.aspectSlots().Count != 0;
	}

	internal bool isStorageHost() { return this.isEntity() || this.isAspectHost(); }

	internal static readonly Token hostIndex_NameToken = Token.Name("_index");

	// The field that holds an instance's row: `index` of `EntityBase`, or the hidden one of an object with aspects.
	internal Token indexToken()
	{
		return this.isEntity() ? entityIndex_NameToken : hostIndex_NameToken;
	}

	private void injectAspectHostVars()
	{
		if (this.ownModule == null || this.definition is not CodeScope code) return;
		this.injectEntityVars();
		foreach (var name in new[] { entityArray_NameToken, entityCount_NameToken, entityCapacity_NameToken })
		{
			foreach (var variable in code.varDefines!)
			{
				if (variable.isCompilerGenerated && variable.nameToken.isText(name)) variable.resolveStructure(this.ownModule, code, null);
			}
		}

		// One index per instance; a derived type uses the one its base has.
		var baseType = this.getBaseDefine();
		while (baseType != null)
		{
			if (baseType.isAspectHost()) return;
			baseType = baseType.getBaseDefine();
		}
		var index = code.injectVarDefine(hostIndex_NameToken, Compiler.ezType_Int!.nameToken, null, this.ownModule, this, false);
		index.resolveStructure(this.ownModule, code, null);
	}

	// The nodes of this host: the root first, then each node in declaration order, parents before children.
	internal List<HostNode> hostNodes()
	{
		var nodes = new List<HostNode>();
		collectHostNodes(this, [], nodes);
		return nodes;
	}

	private static void collectHostNodes(TypeDefine type, VarDefine[] path, List<HostNode> nodes)
	{
		var node = new HostNode();
		node.path = path;
		nodes.Add(node);

		var nested = new List<VarDefine>();
		TypeDefine? current = type;
		while (current != null)
		{
			if (current.definition is CodeScope code && code.varDefines != null)
			{
				foreach (var field in code.varDefines)
				{
					if (!field.isMember()) continue;
					var fieldType = field.getTypeDefine();
					if (fieldType == null) continue;
					if (fieldType.isAspect())
					{
						var slot = new AspectSlot();
						slot.field = field;
						slot.path = path;
						var name = "";
						foreach (var step in path) name += "_" + step.nameToken.toText();
						slot.arrayName = $"{name}_{field.nameToken.toText()}Array";
						node.slots.Add(slot);
					}
					else if (fieldType.nodeHost != null)
					{
						nested.Add(field);
					}
				}
			}

			var inherits = current.isEntity() || current.isObject();
			current = inherits ? current.getBaseDefine() : null;
			if (current != null && InitDefault.isHeaderType(current)) current = null;
		}

		foreach (var field in nested)
		{
			var deeper = new VarDefine[path.Length + 1];
			System.Array.Copy(path, deeper, path.Length);
			deeper[path.Length] = field;
			collectHostNodes(field.getTypeDefine()!, deeper, nodes);
		}
	}

	internal List<AspectSlot> aspectSlots()
	{
		var slots = new List<AspectSlot>();
		foreach (var node in this.hostNodes()) slots.AddRange(node.slots);
		return slots;
	}

	// `<instance>.body.chest.place` for a slot.
	private static Node slotMember(Token instance, AspectSlot slot)
	{
		Node node = new Name(instance);
		foreach (var step in slot.path) node = new DotOperator(Token.DotOperator, node, new Name(step.nameToken));
		return new DotOperator(Token.DotOperator, node, new Name(slot.field.nameToken));
	}

	private void injectEntityAspectVars()
	{
		if (this.ownModule == null || this.definition is not CodeScope code) return;

		// An `all` loop matches a node by the types of its aspects, so a node holds one aspect of each type.
		foreach (var node in this.hostNodes())
		{
			var seenAspects = new List<VarDefine>();
			foreach (var slot in node.slots)
			{
				var field = slot.field;
				foreach (var earlier in seenAspects)
				{
					if (earlier.getTypeDefine() != field.getTypeDefine()) continue;
					var aspectName = field.getTypeDefine()!.nameToken.toText();
					var first = earlier.nameToken.toText();
					if (node.path.Length == 0 && earlier.ownDefine != this) first = $"{first}` of `{(earlier.ownDefine as TypeDefine)?.nameToken.toText()}";
					var place = node.path.Length == 0 ? "in one place" : $"in `{node.describe()}`";
					throw new Compiler.Error(
						$"`{this.nameToken.toText()}` has two `{aspectName}` aspects {place}, `{first}` and `{field.nameToken.toText()}`. " +
						$"An `all` loop over `{aspectName}` finds one per place, so the second would never be visited. Give the second a node of its own (`var me.name {{ ... }}`): {field.nameToken.toError()}");
				}
				seenAspects.Add(field);
			}
		}

		foreach (var slot in this.aspectSlots())
		{
			var fieldTypeDef = slot.field.getTypeDefine()!;

			// The aspect may be of another module, written with its module (`var me.mark Kit.Mark`): its name is bound here.
			var arrayType = new TypeName(fieldTypeDef.nameToken, null, [Token.ArrayPointer]) { define = fieldTypeDef, isPrebound = true };
			var array = code.injectVarDefine(Token.Name(slot.arrayName), arrayType, this.ownModule, this, true);
			array.resolveStructure(this.ownModule, code, null);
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
	// True as well for a type that implements the trait `ancestor`: its instances convert to a binding of the trait.
	public bool isSameOrDerivedFrom(TypeDefine? ancestor)
	{
		if (this.getBaseDepth(ancestor) >= 0) return true;
		var trait = ancestor?.getTypeDefine() ?? ancestor;
		if (trait == null || !trait.isTrait()) return false;
		var own = this.getTypeDefine() ?? this;
		return own.isStoreHeap() && !own.isTrait() && own.findTraitImpl(trait) != null;
	}
	
	// ---

	private static Bracket ecsSlot(Token array, Node index)
	{
		return new Bracket(
			new Name(array),
			Token.OpenBracket,
			Token.CloseBracket,
			[index]
		);
	}

	private void injectEntityRemoval(CodeScope scope, FuncDefine destructor)
	{
		Node index() => heapMember(Token.MeKeyword, this.indexToken().toText());

		this.injectModeRemoval(scope, destructor);
		scope.addNode(
			assign(
				new Name(entityCount_NameToken),
				new BinaryOperator(
					Token.MinusOperator,
					new Name(entityCount_NameToken),
					new IntegerLiteral(Token.OneLiteral)
				)
			)
		);
		
		var swap = new LocalScope();
		scope.addNode(
			new IfAction(
				this.ownModule,
				destructor, scope,
				Token.IfKeyword,
				new BinaryOperator(
					Token.NotEqualOperator,
					index(),
					new Name(entityCount_NameToken)
				),
				swap
			)
		);
		swap.addNode(
			new VarDefine(
				this.ownModule, destructor, swap, this.isPiece() ? Token.RefKeyword : Token.VarKeyword, null,
				entityMove_NameToken,
				new TypeName(this.nameToken, null, null) { define = this }, null,
				new Assignment(Token.EqualOperator, ecsSlot(entityArray_NameToken, new Name(entityCount_NameToken)))) { isCompilerGenerated = true }
		);
		swap.addNode(
			assign(
				ecsSlot(entityArray_NameToken, index()),
				ecsSlot(entityArray_NameToken, new Name(entityCount_NameToken))
			)
		);
		swap.addNode(assign(heapMember(entityMove_NameToken, this.indexToken().toText()), index()));
		foreach (var slot in this.aspectSlots())
		{
			var array = Token.Name(slot.arrayName);
			swap.addNode(assign(ecsSlot(array, index()), ecsSlot(array, new Name(entityCount_NameToken))));
			swap.addNode(assign(slotMember(entityMove_NameToken, slot), ecsSlot(array, index())));
		}
	}

	internal Node[] buildEntityRegistrationNodes(Token instanceNameToken, FuncDefine function, CodeScope scope)
	{
		var entityTypeName = this.makeSelfTypeName();
		var nodes = new Node[]
		{
			// Ez: `<instance>.entityIndex = entityCount`
			new BinaryOperator(
				Token.EqualOperator,
				new DotOperator(
					Token.DotOperator,
					new Name(instanceNameToken),
					new Name(this.indexToken())
				),
				new Name(entityCount_NameToken)
			),
			// Ez: `entityCount = entityCount + 1`
			new BinaryOperator(
				Token.EqualOperator,
				new Name(entityCount_NameToken),
				new BinaryOperator(
					Token.PlusOperator,
					new Name(entityCount_NameToken),
					new IntegerLiteral(Token.OneLiteral)
				)
			),
			// Ez: `entityArray = Ez.RAM.reallocFlex(C.Void*::EntityType.entityArray, entityCount * C.Lib.sizeof(EntityType))`
			new BinaryOperator(
				Token.EqualOperator,
				new Name(entityArray_NameToken),
				new Call(
					new DotOperator(
						Token.DotOperator,
						new DotOperator(Token.DotOperator, new TypeName(Token.Ez, null, null), new TypeName(Token.Ez_RAM, null, null)), new Name(Token.Ez_RAM_reallocFlex)
					),
					Token.OpenParameter,
					Token.CloseParameter,
					new Node[]
					{
						new BinaryOperator(
							Token.CastOperator,
							new DotOperator(
								Token.DotOperator,
								entityTypeName,
								new Name(entityArray_NameToken)
							),
							new DotOperator(
								Token.DotOperator,
								new TypeName(Token.C, null, null),
								new TypeName(Token.C_Void, null, [Token.MultiplyOperator])
							)
						),
						new BinaryOperator(
							Token.MultiplyOperator,
							new Name(entityCapacity_NameToken),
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
								new Node[] { entityTypeName }
							)
						)
					}
				)
			),
			// Ez: `entityArray[<instance>.entityIndex] = <instance>`
			new BinaryOperator(
				Token.EqualOperator,
				new Bracket(
					new Name(entityArray_NameToken),
					Token.OpenBracket,
					Token.CloseBracket,
					new Node[]
					{
						new DotOperator(
							Token.DotOperator,
							new Name(instanceNameToken),
							new Name(this.indexToken())
						)
					}
				),
				new Name(instanceNameToken)
			)
		};

		var growScope = new LocalScope();
		// Ez: `capacity = count * 2`. Doubling makes the cost of the copies the same for every entity, however many
		// are created; the count is over the capacity by one here, so this is the old capacity doubled, plus two.
		growScope.addNode(
			assign(
				new Name(entityCapacity_NameToken),
				new BinaryOperator(Token.MultiplyOperator, new Name(entityCount_NameToken), new IntegerLiteral(Token.TwoLiteral))
			)
		);
		growScope.addNode(nodes[2]);
		nodes = [
			nodes[0],
			nodes[1],
			new IfAction(
				this.ownModule, function, scope, Token.IfKeyword,
				// A host with a mode keeps one slot spare past the last row, where a row waits while it changes range.
				new BinaryOperator(
					this.modeField != null ? Token.GreaterThanOrEqualOperator : Token.GreaterThanOperator,
					new Name(entityCount_NameToken),
					new Name(entityCapacity_NameToken)
				),
				growScope
			),
			nodes[3],
			.. this.modeRegistrationNodes(instanceNameToken)
		];

		if (this.definition is CodeScope)
		{
			// Ez: `var repairIndex Int = 0`
			growScope.addNode(
				new VarDefine(
					this.ownModule, function, growScope,
					Token.VarKeyword, null,
					repairIndex_NameToken,
					new TypeName(Token.Ez_Int, null, null), null, // TODO: Use `Index` type instead of `Int` here!
					new Assignment(Token.EqualOperator, new IntegerLiteral(Token.ZeroLiteral))
				)
			);

			// Ez: `ref repairSlots Entity[]`
			growScope.addNode(
				new VarDefine(
					this.ownModule, function, growScope,
					Token.RefKeyword, null,
					repairSlots_NameToken,
					new TypeName(this.nameToken, null, this.isPiece() ? [Token.MultiplyOperator, Token.ArrayPointer] : [Token.ArrayPointer]), null,
					new Assignment(Token.EqualOperator, new Name(entityArray_NameToken))
				)
			);

			// Add realloc calls to grow scope.
			foreach (var slot in this.aspectSlots())
			{
				var varTypeDef = slot.field.getTypeDefine()!;

				var aspectArray_NameToken = Token.Name(slot.arrayName);
				var varTypeToken = varTypeDef.nameToken;

				// Ez: `aspectArray = Ez.RAM.reallocFlex(aspectArray, entityCapacity * C.Lib.sizeof(AspectType))`
				growScope.addNode(
					new BinaryOperator(
						Token.EqualOperator,
						new Name(aspectArray_NameToken),
						new Call(
							new DotOperator(
								Token.DotOperator,
								new DotOperator(Token.DotOperator, new TypeName(Token.Ez, null, null), new TypeName(Token.Ez_RAM, null, null)), new Name(Token.Ez_RAM_reallocFlex)
							),
							Token.OpenParameter,
							Token.CloseParameter,
							new Node[] {
								new Name(aspectArray_NameToken),
								new BinaryOperator(
									Token.MultiplyOperator,
									new Name(entityCapacity_NameToken),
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
										new Node[] { new TypeName(varTypeToken, null, null) { define = varTypeDef, isPrebound = true } }
									)
								)
							}
						)
					)
				);
			}

			var repairScope = new LocalScope();

			// Ez: `for repairIndex < clone.index { ... }`
			growScope.addNode(
				new ForAction(
					this.ownModule, function, growScope, Token.ForKeyword,
					new BinaryOperator(
						Token.LessThanOperator,
						new Name(repairIndex_NameToken),
						heapMember(instanceNameToken, this.indexToken().toText())
					),
					repairScope
				)
			);

			// Ez: `ref repairEntity = repairSlots[repairIndex]`
			repairScope.addNode(
				new VarDefine(
					this.ownModule, function, repairScope,
					Token.RefKeyword, null,
					repairEntity_NameToken,
					this.makeSelfTypeName(), null,
					new Assignment(Token.EqualOperator, ecsSlot(repairSlots_NameToken, new Name(repairIndex_NameToken)))
				)
			);

			foreach (var slot in this.aspectSlots())
			{
				var aspectArray_NameToken = Token.Name(slot.arrayName);

				// Ez: `repairEntity.aspect = aspectArray[repairIndex]`
				repairScope.addNode(
					assign(
						slotMember(repairEntity_NameToken, slot),
						ecsSlot(aspectArray_NameToken, new Name(repairIndex_NameToken))
					)
				);

				// Ez: `<instance>.aspect = aspectArray[<instance>.index]`
				nodes = nodes.Add(
					new BinaryOperator(
						Token.EqualOperator,
						slotMember(instanceNameToken, slot),
						new Bracket(
							new Name(aspectArray_NameToken),
							Token.OpenBracket,
							Token.CloseBracket,
							new Node[]
							{
								new DotOperator(
									Token.DotOperator,
									new Name(instanceNameToken),
									new Name(this.indexToken())
								)
							}
						)
					)
				);
			}

			// Ez: `repairIndex = repairIndex + 1`
			repairScope.addNode(
				assign(
					new Name(repairIndex_NameToken),
					new BinaryOperator(
						Token.PlusOperator,
						new Name(repairIndex_NameToken),
						new IntegerLiteral(Token.OneLiteral)
					)
				)
			);
		}

		return nodes;
	}


	public UsedGenerics? findOrAddGenerics(TypeName typeName)
	{
		var previous = this.usedGenerics;
		var usedGen = UsedGenerics.findOrAdd(ref this.usedGenerics, typeName);
		if (usedGen != null && previous != this.usedGenerics)
			Compiler.registerSpecialization(this, usedGen);
		return usedGen;
	}

	internal void validateSpecialization(UsedGenerics usedGen)
	{
		if (this.definition is not CodeScope codeScope) return;
		var typeName = this.makeInstantiatedTypeName(usedGen);

		// A generic type may keep its argument in raw storage, which would take a `tuple` off the stack.
		foreach (var argument in usedGen.arguments)
		{
			var argumentType = argument.typeName;
			if (argumentType == null || argumentType.hasPointerMarks()) continue;
			var argumentDefine = argumentType.getTypeDefine();
			argumentDefine = argumentDefine?.getTypeDefine() ?? argumentDefine;
			if (argumentDefine == null || argumentDefine is GenericDefine || !argumentDefine.isTuple()) continue;
			throw new Compiler.Error($"A `tuple` can only be on the stack, so `{argumentDefine.nameToken.toText()}` cannot be a type argument of `{this.nameToken.toText()}`: {argumentType.token.toError()}" + Compiler.guide("tuple"));
		}

		if (this.genericAssignments != null)
		{
			foreach (var assignment in this.genericAssignments)
			{
				var target = usedGen.bindType(this, assignment.target);
				var source = usedGen.bindType(this, assignment.source);
				var targetDefine = target.getTypeDefine();
				var sourceDefine = source.getTypeDefine();
				if (targetDefine == null || sourceDefine == null || targetDefine is GenericDefine || sourceDefine is GenericDefine) continue;
				if (sourceDefine == Compiler.cType_Void && source.hasPointerMarks() && target.hasPointerMarks()) continue;
				if (UsedGenerics.assignmentMatches(target, source)) continue;
				if (targetDefine.isNumeric && sourceDefine.isNumeric && BoolRules.sameKind(targetDefine, sourceDefine) && !target.hasDecorations() && !source.hasDecorations()) continue;
				throw new Compiler.Error($"Cannot assign `{source.token.toText()}` to `{target.token.toText()}` in generic specialization: {assignment.token.toError()}");
			}
		}

		this.validateBaseHierarchy();
		this.validateTypeRecursion();

		if (codeScope.varDefines != null)
		{
			foreach (var memberVar in codeScope.varDefines)
			{
				if (!memberVar.isMember()) continue;
				var memberType = memberVar.getTypeName();
				var subTypeName = memberType == null ? null : usedGen.bindType(this, memberType);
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
			var bodies = new SpecializationBody(this, usedGen);
			foreach (var funcDef in codeScope.funcDefines)
			{
				if (funcDef.parameters != null)
				{
					foreach (var param in funcDef.parameters)
					{
						var parameterType = param.getTypeName();
						var subParamTypeName = parameterType == null ? null : usedGen.bindType(this, parameterType);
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
					var returnType = funcDef.returnDefine.getTypeName();
					var subRetTypeName = returnType == null ? null : usedGen.bindType(this, returnType);
					var subRetTypeDef = subRetTypeName?.getTypeDefine();
					if (subRetTypeName != null && subRetTypeDef != null)
					{
						subRetTypeName.validateTypeMarks();
						funcDef.returnDefine.validateResolvedType(subRetTypeName, subRetTypeDef);
					}
				}

				foreach (var specialization in funcDef.valueSpecializations)
					if (specialization.owner == null) funcDef.prepareSpecialization(specialization, usedGen);
				bodies.bind(funcDef.definition);
				foreach (var node in funcDef.constructorSetup) bodies.bindNode(node);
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

		if (this.genericFreeActions != null)
		{
			foreach (var freeAction in this.genericFreeActions)
			{
				this.validateGenericFreeAction(freeAction, typeName);
			}
		}

		if (this.genericSendActions != null)
		{
			foreach (var sendAction in this.genericSendActions)
			{
				this.validateGenericSendAction(sendAction, typeName);
			}
		}
	}

	// The concrete name a generic base is used as by this type, itself used as `selfName` when it is generic.
	private TypeName? baseTypeNameOf(TypeDefine baseType, TypeName? selfName)
	{
		var define = this;
		var name = selfName;
		while (define != baseType)
		{
			var baseDefine = define.getBaseDefine();
			if (baseDefine == null) return null;

			TypeName? baseName = null;
			if (baseDefine.isGeneric())
			{
				baseName = define.getBaseTypeName();
				if (baseName == null) return null;
				if (name != null) baseName = baseName.substituteGenerics(name);
			}
			define = baseDefine;
			name = baseName;
		}
		return name;
	}

	internal void registerGenericFreeAction(FreeAction freeAction)
	{
		this.genericFreeActions = (this.genericFreeActions == null)
			? [freeAction]
			: this.genericFreeActions.Add(freeAction);

		if (this.usedGenerics != null)
		{
			foreach (var usedGen in this.usedGenerics)
			{
				var contextTypeName = this.makeInstantiatedTypeName(usedGen);
				this.validateGenericFreeAction(freeAction, contextTypeName);
			}
		}
	}

	// A `free` of a generic-typed value calls the destructor of whatever the specialization puts there.
	internal void validateGenericFreeAction(FreeAction freeAction, TypeName? contextTypeName)
	{
		var subTypeName = freeAction.node.getTypeName();
		if (freeAction.memberOwner != null && freeAction.memberOwner != this)
		{
			var baseName = this.baseTypeNameOf(freeAction.memberOwner, contextTypeName);
			if (baseName != null) subTypeName = subTypeName?.substituteGenerics(baseName);
		}
		else if (contextTypeName != null)
		{
			subTypeName = subTypeName?.substituteGenerics(contextTypeName);
		}
		var subTypeDef = subTypeName?.getTypeDefine();
		if (subTypeName == null || subTypeDef == null || subTypeName.isWeak() || subTypeName.hasPointerMarks()) return;

		var actualSubTypeDef = subTypeDef.getTypeDefine() ?? subTypeDef;
		var destructor = freeAction.usesKill ? actualSubTypeDef.killFuncDefine ?? actualSubTypeDef.freeFuncDefine : actualSubTypeDef.freeFuncDefine;
		if (destructor == null || !actualSubTypeDef.isOwningModifierAllowed() || actualSubTypeDef.hasAttribute<CAttribute>()) return;

		this.ownModule?.addUsedTypeDefine(actualSubTypeDef);
		this.ownModule?.addUsedFuncDefine(destructor);
		if (destructor.ownModule != this.ownModule) destructor.isUsedByOtherModules = true;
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
		return new TypeName(this.nameToken, usedGen.arguments, null)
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
			if (copyAction.hasValidatedBindingKind)
			{
				CopyAction.validateOwningTargetForType(copyAction, subTypeName, subTypeDef, copyAction.validatedBindingKind);
			}

			var actualSubTypeDef = subTypeDef.getTypeDefine() ?? subTypeDef;
			if (!subTypeName.isWeak() &&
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
			case Token.Kind.TraitKeyword:
			case Token.Kind.ObjectKeyword:
			case Token.Kind.MemoryKeyword:
			case Token.Kind.EntityKeyword:
			case Token.Kind.ErrorKeyword:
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
		// Aspects use existing owner-provided storage when accessed through a binding.
		return this.isStoreHeap() || this.keyToken.kind == Token.Kind.AspectKeyword;
	}

	public bool isPointerWhenPassed()
	{
		return this.isPointerWhenMember() || this.keyToken.kind is Token.Kind.PieceKeyword or Token.Kind.TupleKeyword;
	}

	// `me` is a reference to the receiver's storage. Enums and C-defined types are scalars and stay by value.
	public bool isReceiverByReference()
	{
		if (this.isPointerWhenPassed()) return true;
		if (this.hasAttribute<CAttribute>()) return false;
		return this.isStruct() || this.isUnion();
	}
}
