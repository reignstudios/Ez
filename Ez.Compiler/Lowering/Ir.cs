namespace Ez;

using System.Collections.Generic;
using System.Numerics;

// The IR is plain data: a kind tag plus fields, walked with `switch` statements.
// It has no generics, overloads, implicit conversions or ownership rules.

internal sealed class IrTarget
{
	internal bool hasPointers;
	internal bool hasLabelledBreak;
	internal bool hasRecursion;
	internal bool hasFailure;

	internal static readonly IrTarget c = new IrTarget
	{
		hasPointers = true,
		hasLabelledBreak = true,
		hasRecursion = true,
		hasFailure = true
	};
}

// ---

// Trait: a reference to an instance of any type that implements a trait, as the instance and its function table.
// Table: the function table of one implementing type; it is only named, never stored.
internal enum IrTypeKind { Void, Primitive, Struct, Union, Enum, Pointer, Weak, Trait, Table }
internal enum IrNumeric { None, Signed, Unsigned, Decimal }

internal sealed class IrType
{
	internal IrTypeKind kind;
	internal string? name; // Primitive: target spelling. Struct, Union, Enum: symbol.
	internal IrType? target; // Pointer, Weak.
	internal IrNumeric numeric; // Primitive.
	internal int size; // Primitive, in bytes.
	internal bool isConst;

	internal static readonly IrType voidType = new IrType { kind = IrTypeKind.Void };

	internal static IrType primitive(string name, IrNumeric numeric, int size)
	{
		return new IrType { kind = IrTypeKind.Primitive, name = name, numeric = numeric, size = size };
	}

	internal static IrType named(IrTypeKind kind, string name)
	{
		return new IrType { kind = kind, name = name };
	}

	internal static IrType pointer(IrType target)
	{
		return new IrType { kind = IrTypeKind.Pointer, target = target };
	}

	internal static IrType weak(IrType target)
	{
		return new IrType { kind = IrTypeKind.Weak, target = target };
	}

	internal static IrType trait(string name)
	{
		return new IrType { kind = IrTypeKind.Trait, name = name };
	}

	internal static readonly IrType tableType = new IrType { kind = IrTypeKind.Table };

	// Structural equality. `const` is ignored: it does not change the representation.
	internal static bool same(IrType a, IrType b)
	{
		if (a == b) return true;
		if (a.kind != b.kind) return false;
		switch (a.kind)
		{
			case IrTypeKind.Void: return true;
			case IrTypeKind.Table: return true;
			case IrTypeKind.Pointer:
			case IrTypeKind.Weak:
				return same(a.target!, b.target!);
			default: return a.name == b.name;
		}
	}
}

// ---

internal sealed class IrLocal
{
	internal string name;
	internal IrType type;
	internal bool isThreadLocal; // An extern the runtime keeps for each thread.

	internal IrLocal(string name, IrType type)
	{
		this.name = name;
		this.type = type;
	}
}

// ---

internal enum IrPlaceKind
{
	Local, // local
	Global, // symbol
	Field, // parent.symbol
	Element, // value[index], where value is a pointer
	Target // the storage that pointer `value` refers to
}

internal sealed class IrPlace
{
	internal IrPlaceKind kind;
	internal IrType type;
	internal IrLocal? local;
	internal string? symbol;
	internal IrPlace? parent;
	internal IrValue? value;
	internal IrValue? index;

	private IrPlace(IrPlaceKind kind, IrType type)
	{
		this.kind = kind;
		this.type = type;
	}

	internal static IrPlace ofLocal(IrLocal local)
	{
		return new IrPlace(IrPlaceKind.Local, local.type) { local = local };
	}

	internal static IrPlace ofGlobal(string symbol, IrType type)
	{
		return new IrPlace(IrPlaceKind.Global, type) { symbol = symbol };
	}

	internal static IrPlace ofField(IrPlace parent, string symbol, IrType type)
	{
		return new IrPlace(IrPlaceKind.Field, type) { parent = parent, symbol = symbol };
	}

	internal static IrPlace ofElement(IrValue pointer, IrValue index, IrType type)
	{
		return new IrPlace(IrPlaceKind.Element, type) { value = pointer, index = index };
	}

	internal static IrPlace ofTarget(IrValue pointer)
	{
		return new IrPlace(IrPlaceKind.Target, pointer.type.target!) { value = pointer };
	}
}

// ---

internal enum IrValueKind { Integer, Decimal, Bool, Nil, Text, Symbol, Read, AddressOf, Unary, Binary, Cast, Reinterpret }
// TraitFrom: the trait reference of an instance pointer, with the table named by `text`.
// TraitPointer: the instance a trait reference refers to.
// HostOf: the host a node is inline in, from the node's address; `text` is the node's path of fields.
internal enum IrUnaryOp { Negate, Not, BitNot, WeakIsValid, WeakFrom, WeakPointer, TraitFrom, TraitPointer, HostOf }

internal enum IrBinaryOp
{
	Add, Subtract, Multiply, Divide, Modulo,
	BitAnd, BitOr, BitXor,
	Equal, NotEqual, Less, LessEqual, Greater, GreaterEqual,
	And, Or, // Only where the right side needs no statements.
	WeakEqual
}

// Values have no side effects and contain no calls.
internal sealed class IrValue
{
	internal IrValueKind kind;
	internal IrType type;
	internal BigInteger integer; // Integer, Bool.
	internal string? text; // Decimal and Text: source spelling. Symbol: name.
	internal IrPlace? place; // Read, AddressOf.
	internal IrValue? a; // Unary, Binary, Cast.
	internal IrValue? b; // Binary.
	internal IrUnaryOp unaryOp;
	internal IrBinaryOp binaryOp;

	private IrValue(IrValueKind kind, IrType type)
	{
		this.kind = kind;
		this.type = type;
	}

	internal IrValue shallowCopy()
	{
		return (IrValue)this.MemberwiseClone();
	}

	internal static IrValue ofInteger(BigInteger value, IrType type)
	{
		return new IrValue(IrValueKind.Integer, type) { integer = value };
	}

	internal static IrValue ofDecimal(string spelling, IrType type)
	{
		return new IrValue(IrValueKind.Decimal, type) { text = spelling };
	}

	internal static IrValue ofBool(bool value, IrType type)
	{
		return new IrValue(IrValueKind.Bool, type) { integer = value ? 1 : 0 };
	}

	internal static IrValue ofNil(IrType type)
	{
		return new IrValue(IrValueKind.Nil, type);
	}

	internal static IrValue ofText(string spelling, IrType type)
	{
		return new IrValue(IrValueKind.Text, type) { text = spelling };
	}

	internal static IrValue ofSymbol(string name, IrType type)
	{
		return new IrValue(IrValueKind.Symbol, type) { text = name };
	}

	internal static IrValue read(IrPlace place)
	{
		return new IrValue(IrValueKind.Read, place.type) { place = place };
	}

	internal static IrValue addressOf(IrPlace place)
	{
		return new IrValue(IrValueKind.AddressOf, IrType.pointer(place.type)) { place = place };
	}

	internal static IrValue unary(IrUnaryOp op, IrValue a, IrType type)
	{
		return new IrValue(IrValueKind.Unary, type) { unaryOp = op, a = a };
	}

	internal static IrValue hostOf(IrValue node, string path, IrType type)
	{
		return new IrValue(IrValueKind.Unary, type) { unaryOp = IrUnaryOp.HostOf, a = node, text = path };
	}

	// A trait reference whose table is a value: the row of an `all` loop holds the table of its entity type.
	internal static IrValue traitFromTable(IrValue instance, IrValue table, IrType type)
	{
		return new IrValue(IrValueKind.Unary, type) { unaryOp = IrUnaryOp.TraitFrom, a = instance, b = table };
	}

	internal static IrValue traitFrom(IrValue instance, string table, IrType type)
	{
		return new IrValue(IrValueKind.Unary, type) { unaryOp = IrUnaryOp.TraitFrom, a = instance, text = table };
	}

	internal static IrValue binary(IrBinaryOp op, IrValue a, IrValue b, IrType type)
	{
		return new IrValue(IrValueKind.Binary, type) { binaryOp = op, a = a, b = b };
	}

	internal static IrValue cast(IrValue a, IrType type)
	{
		return new IrValue(IrValueKind.Cast, type) { a = a };
	}

	// Reads the bytes of an aggregate as another aggregate of the same size and alignment.
	internal static IrValue reinterpret(IrValue a, IrType type)
	{
		return new IrValue(IrValueKind.Reinterpret, type) { a = a };
	}
}

// ---

// One branch of a Switch. The values are constants of the switched type; there is no fall-through.
internal sealed class IrSwitchCase
{
	internal IrValue[] values;
	internal List<IrStatement> body;

	internal IrSwitchCase(IrValue[] values, List<IrStatement> body)
	{
		this.values = values;
		this.body = body;
	}
}

internal enum IrStatementKind { Assign, Call, CallTable, If, Switch, Loop, Block, Break, Continue, Return, Drop, FreeScope, Abort }

internal sealed class IrStatement
{
	internal IrStatementKind kind;
	internal Token? token; // Source position, for diagnostics.
	internal IrPlace? place; // Assign: destination. Call, CallTable: result, or null.
	internal IrValue? value; // Assign, If: condition, Switch: integer or enum operand, Return, Drop: argument. CallTable: the trait reference.
	internal IrType? type; // CallTable: the type of the result.
	internal List<IrSwitchCase>? cases; // Switch.
	internal string? symbol; // Call and Drop: function.
	internal IrValue[]? arguments; // Call.
	internal List<IrStatement>? body; // If, Loop, Block, FreeScope.
	internal List<IrStatement>? elseBody; // If. Switch: when no case matches. FreeScope: drains what was lost in the scope and leaves it.
	internal int label; // Loop, Block, Break. CallTable: the index of the function in the table.
	internal string? text; // Abort: message literal.

	private IrStatement(IrStatementKind kind)
	{
		this.kind = kind;
	}

	internal static IrStatement assign(IrPlace place, IrValue value)
	{
		return new IrStatement(IrStatementKind.Assign) { place = place, value = value };
	}

	internal static IrStatement call(string symbol, IrValue[] arguments, IrPlace? result)
	{
		return new IrStatement(IrStatementKind.Call) { symbol = symbol, arguments = arguments, place = result };
	}

	// Calls entry `slot` of the table a trait reference carries. The first argument is its instance.
	internal static IrStatement callTable(IrValue trait, int slot, IrValue[] arguments, IrPlace? result, IrType resultType)
	{
		return new IrStatement(IrStatementKind.CallTable) { value = trait, label = slot, arguments = arguments, place = result, type = resultType };
	}

	internal static IrStatement branch(IrValue condition, List<IrStatement> body, List<IrStatement>? elseBody)
	{
		return new IrStatement(IrStatementKind.If) { value = condition, body = body, elseBody = elseBody };
	}

	// Runs the case holding the operand's value, or nothing.
	internal static IrStatement switchOn(IrValue value, List<IrSwitchCase> cases)
	{
		return new IrStatement(IrStatementKind.Switch) { value = value, cases = cases };
	}

	internal static IrStatement loop(int label, List<IrStatement> body)
	{
		return new IrStatement(IrStatementKind.Loop) { label = label, body = body };
	}

	internal static IrStatement block(int label, List<IrStatement> body)
	{
		return new IrStatement(IrStatementKind.Block) { label = label, body = body };
	}

	// Leaves the enclosing Loop or Block that carries this label.
	internal static IrStatement leave(int label)
	{
		return new IrStatement(IrStatementKind.Break) { label = label };
	}

	// Starts the next round of the innermost Loop.
	internal static IrStatement next()
	{
		return new IrStatement(IrStatementKind.Continue);
	}

	internal static IrStatement ret(IrValue? value)
	{
		return new IrStatement(IrStatementKind.Return) { value = value };
	}

	internal static IrStatement drop(string symbol, IrValue argument)
	{
		return new IrStatement(IrStatementKind.Drop) { symbol = symbol, value = argument };
	}

	internal static IrStatement freeScope(List<IrStatement> body, List<IrStatement> exit)
	{
		return new IrStatement(IrStatementKind.FreeScope) { body = body, elseBody = exit };
	}

	internal static IrStatement abort(string message)
	{
		return new IrStatement(IrStatementKind.Abort) { text = message };
	}
}

// ---

internal sealed class IrFunction
{
	internal string name;
	internal IrType returnType;
	internal bool isLocal; // Not visible to other modules.
	internal Token? token;
	internal List<IrLocal> parameters = new();
	internal List<IrLocal> locals = new(); // Names are unique within the function.
	internal List<IrLocal> externs = new(); // Globals the body uses that the module may not declare.
	internal List<IrStatement> body = new();
	internal List<IrFunction> outlined = new(); // The bodies of its `all ... by` loops, which the workers run.

	private int labelCount;
	private int temporaryCount;

	internal IrFunction(string name, IrType returnType)
	{
		this.name = name;
		this.returnType = returnType;
	}

	internal IrLocal addParameter(string name, IrType type)
	{
		var parameter = new IrLocal(name, type);
		this.parameters.Add(parameter);
		return parameter;
	}

	internal IrLocal addLocal(string name, IrType type)
	{
		var local = new IrLocal(name, type);
		this.locals.Add(local);
		return local;
	}

	internal void addExtern(string name, IrType type, bool isThreadLocal = false)
	{
		foreach (var known in this.externs)
		{
			if (known.name == name) return;
		}
		this.externs.Add(new IrLocal(name, type) { isThreadLocal = isThreadLocal });
	}

	internal IrLocal addTemporary(IrType type)
	{
		return this.addLocal($"ez_t{this.temporaryCount++}", type);
	}

	internal int addLabel()
	{
		return this.labelCount++;
	}
}

internal sealed class IrModule
{
	internal string name;
	internal List<IrFunction> functions = new();

	internal IrModule(string name)
	{
		this.name = name;
	}
}
