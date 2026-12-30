namespace Ez;

using System.Collections.Generic;
using System.Globalization;
using System.IO;

// Prints IR as C. It makes no semantic decisions.
internal sealed class IrPrinter_C
{
	private readonly List<int> loopLabels = new(); // Enclosing loops, innermost last.
	private readonly HashSet<int> jumpLabels = new(); // Labels reached with `goto`.

	internal void writeFunction(TextWriter writer, IrFunction function, bool declarationOnly)
	{
		if (function.isLocal) writer.Write("static inline ");
		this.writeType(writer, function.returnType);
		writer.Write(' ');
		writer.Write(function.name);
		writer.Write('(');
		if (function.parameters.Count == 0) writer.Write("void");
		for (int i = 0; i < function.parameters.Count; ++i)
		{
			if (i != 0) writer.Write(", ");
			this.writeType(writer, function.parameters[i].type);
			writer.Write(' ');
			writer.Write(function.parameters[i].name);
		}
		writer.Write(')');

		if (declarationOnly)
		{
			writer.WriteLine(';');
			return;
		}

		this.writeBody(writer, function);
		writer.WriteLine();
	}

	// One static record for each distinct text literal of the file.
	internal void writeTextLiterals(TextWriter writer, List<string> literals, IrType textType)
	{
		if (literals.Count == 0) return;
		writer.WriteLine();
		writer.WriteLine("/* Text Literals */");
		for (int i = 0; i < literals.Count; ++i)
		{
			writer.Write("EZTEXT(");
			this.writeType(writer, textType);
			writer.Write(", ");
			writer.Write(Lowering.textLiteralSymbol(i));
			writer.Write(", ");
			writer.Write(literals[i]);
			writer.WriteLine(");");
		}
	}

	// Writes the initializer of a global.
	internal void writeConstant(TextWriter writer, IrValue value)
	{
		// A compound literal is not a constant expression in C.
		if (value.kind == IrValueKind.Nil && (value.type.kind == IrTypeKind.Weak || value.type.kind == IrTypeKind.Trait)) writer.Write("{0}");
		else if (value.kind == IrValueKind.Read && value.text != null && value.place!.kind == IrPlaceKind.Global)
		{
			// A text literal: the contents of its static record.
			writer.Write("EZTEXT_INIT(");
			writer.Write(value.place.symbol);
			writer.Write(')');
		}
		else this.writeValue(writer, value, false);
	}

	// Writes ` { ... }` after a signature that is already written.
	internal void writeBody(TextWriter writer, IrFunction function)
	{
		writer.WriteLine(" {");
		foreach (var worker in function.outlined)
		{
			writer.Write('\t');
			this.writeFunction(writer, worker, true);
		}
		foreach (var global in function.externs)
		{
			if (global.type.kind == IrTypeKind.Table)
			{
				writer.Write("\textern EzTraitFunction* const ");
				writer.Write(global.name);
				writer.WriteLine("[];");
				continue;
			}
			writer.Write(global.isThreadLocal ? "\textern EZ_THREAD " : "\textern ");
			this.writeType(writer, global.type);
			writer.Write(' ');
			writer.Write(global.name);
			writer.WriteLine(';');
		}
		foreach (var local in function.locals)
		{
			writer.Write('\t');
			this.writeType(writer, local.type);
			writer.Write(' ');
			writer.Write(local.name);
			writer.WriteLine(';');
		}
		this.writeBody(writer, function.body, 1);
		writer.Write('}');

		// The body of an `all ... by` loop is a function of its own, written after the one that holds the loop.
		foreach (var worker in function.outlined)
		{
			writer.WriteLine();
			writer.WriteLine();
			this.writeFunction(writer, worker, false);
		}
	}

	// ---

	private void writeType(TextWriter writer, IrType type)
	{
		if (type.isConst && type.kind != IrTypeKind.Pointer) writer.Write("const ");
		switch (type.kind)
		{
			case IrTypeKind.Void: writer.Write("void"); break;
			case IrTypeKind.Primitive: writer.Write(type.name); break;
			case IrTypeKind.Struct:
				writer.Write("struct ");
				writer.Write(type.name);
				break;
			case IrTypeKind.Union:
				writer.Write("union ");
				writer.Write(type.name);
				break;
			case IrTypeKind.Enum:
				writer.Write("enum ");
				writer.Write(type.name);
				break;
			case IrTypeKind.Weak: writer.Write(weakName(type)); break;
			case IrTypeKind.Trait: writer.Write("struct EzTrait"); break;
			case IrTypeKind.Table: writer.Write("EzTraitFunction* const*"); break;
			case IrTypeKind.Pointer:
				this.writeType(writer, type.target!);
				writer.Write(type.isConst ? "* const" : "*");
				break;
		}
	}

	// ---

	private void writeBody(TextWriter writer, List<IrStatement> body, int tabCount)
	{
		foreach (var statement in body) this.writeStatement(writer, statement, tabCount);
	}

	private static void writeTabs(TextWriter writer, int tabCount)
	{
		for (int i = 0; i < tabCount; ++i) writer.Write('\t');
	}

	private void writeLabel(TextWriter writer, int label, int tabCount)
	{
		if (!this.jumpLabels.Remove(label)) return;
		writeTabs(writer, tabCount);
		writer.WriteLine($"ez_L{label}: ;");
	}

	private void writeStatement(TextWriter writer, IrStatement statement, int tabCount)
	{
		writeTabs(writer, tabCount);
		switch (statement.kind)
		{
			case IrStatementKind.Assign:
				this.writePlace(writer, statement.place!);
				writer.Write(" = ");
				this.writeValue(writer, statement.value!, false);
				writer.WriteLine(';');
				break;

			case IrStatementKind.CallTable:
				if (statement.place != null)
				{
					this.writePlace(writer, statement.place);
					writer.Write(" = ");
				}
				// The entry is called as the function it is: its result, and the types of the arguments.
				writer.Write("((");
				this.writeType(writer, statement.type!);
				writer.Write(" (*)(");
				for (int i = 0; i < statement.arguments!.Length; ++i)
				{
					if (i != 0) writer.Write(", ");
					this.writeType(writer, statement.arguments[i].type);
				}
				writer.Write("))");
				this.writeValue(writer, statement.value!, true);
				writer.Write(".table[");
				writer.Write(statement.label);
				writer.Write("])(");
				for (int i = 0; i < statement.arguments.Length; ++i)
				{
					if (i != 0) writer.Write(", ");
					this.writeValue(writer, statement.arguments[i], false);
				}
				writer.WriteLine(");");
				break;

			case IrStatementKind.Call:
				if (statement.place != null)
				{
					this.writePlace(writer, statement.place);
					writer.Write(" = ");
				}
				writer.Write(statement.symbol);
				writer.Write('(');
				for (int i = 0; i < statement.arguments!.Length; ++i)
				{
					if (i != 0) writer.Write(", ");
					this.writeValue(writer, statement.arguments[i], false);
				}
				writer.WriteLine(");");
				break;

			case IrStatementKind.If:
				writer.Write("if (");
				this.writeValue(writer, statement.value!, false);
				writer.WriteLine(") {");
				this.writeBody(writer, statement.body!, tabCount + 1);
				writeTabs(writer, tabCount);
				if (statement.elseBody != null)
				{
					writer.WriteLine("} else {");
					this.writeBody(writer, statement.elseBody, tabCount + 1);
					writeTabs(writer, tabCount);
				}
				writer.WriteLine('}');
				break;

			case IrStatementKind.Switch:
				writer.Write("switch (");
				this.writeValue(writer, statement.value!, false);
				writer.WriteLine(") {");
				// Inside a `switch`, C's `break` no longer reaches the enclosing loop.
				this.loopLabels.Add(-1);
				foreach (var switchCase in statement.cases!)
				{
					for (int i = 0; i < switchCase.values.Length; ++i)
					{
						writeTabs(writer, tabCount + 1);
						writer.Write("case ");
						this.writeValue(writer, switchCase.values[i], false);
						writer.WriteLine(i + 1 == switchCase.values.Length ? ": {" : ":");
					}
					this.writeBody(writer, switchCase.body, tabCount + 2);
					writeTabs(writer, tabCount + 2);
					writer.WriteLine("break;");
					writeTabs(writer, tabCount + 1);
					writer.WriteLine('}');
				}
				if (statement.elseBody != null)
				{
					writeTabs(writer, tabCount + 1);
					writer.WriteLine("default: {");
					this.writeBody(writer, statement.elseBody, tabCount + 2);
					writeTabs(writer, tabCount + 2);
					writer.WriteLine("break;");
					writeTabs(writer, tabCount + 1);
					writer.WriteLine('}');
				}
				else
				{
					writeTabs(writer, tabCount + 1);
					writer.WriteLine("default: break;");
				}
				this.loopLabels.RemoveAt(this.loopLabels.Count - 1);
				writeTabs(writer, tabCount);
				writer.WriteLine('}');
				break;

			case IrStatementKind.Loop:
				writer.WriteLine("while (1) {");
				this.loopLabels.Add(statement.label);
				this.writeBody(writer, statement.body!, tabCount + 1);
				this.loopLabels.RemoveAt(this.loopLabels.Count - 1);
				writeTabs(writer, tabCount);
				writer.WriteLine('}');
				this.writeLabel(writer, statement.label, tabCount);
				break;

			case IrStatementKind.Block:
				writer.WriteLine('{');
				this.writeBody(writer, statement.body!, tabCount + 1);
				writeTabs(writer, tabCount);
				writer.WriteLine('}');
				this.writeLabel(writer, statement.label, tabCount);
				break;

			case IrStatementKind.Break:
				// C can only `break` out of the innermost loop; anything else needs a jump.
				if (this.loopLabels.Count != 0 && this.loopLabels[this.loopLabels.Count - 1] == statement.label)
				{
					writer.WriteLine("break;");
				}
				else
				{
					this.jumpLabels.Add(statement.label);
					writer.WriteLine($"goto ez_L{statement.label};");
				}
				break;

			case IrStatementKind.Continue:
				writer.WriteLine("continue;");
				break;

			case IrStatementKind.Return:
				writer.Write("return");
				if (statement.value != null)
				{
					writer.Write(' ');
					this.writeValue(writer, statement.value, false);
				}
				writer.WriteLine(';');
				break;

			case IrStatementKind.Drop:
				writer.Write(statement.symbol);
				writer.Write('(');
				this.writeValue(writer, statement.value!, false);
				writer.WriteLine(");");
				break;

			case IrStatementKind.FreeScope:
				writer.WriteLine('{');
				this.writeBody(writer, statement.body!, tabCount + 1);
				this.writeBody(writer, statement.elseBody!, tabCount + 1);
				writeTabs(writer, tabCount);
				writer.WriteLine('}');
				break;

			case IrStatementKind.Abort:
				// What the program printed so far is written out first: `abort()` does not, so the lines before a
				// `fatal` were lost when the output was a file or another program.
				writer.WriteLine("fflush(stdout);");
				writeTabs(writer, tabCount);
				writer.WriteLine($"fputs({statement.text}, stderr);");
				writeTabs(writer, tabCount);
				writer.WriteLine("fputc('\\n', stderr);");
				writeTabs(writer, tabCount);
				writer.WriteLine("abort();");
				break;
		}
	}

	// ---

	private void writePlace(TextWriter writer, IrPlace place)
	{
		switch (place.kind)
		{
			case IrPlaceKind.Local: writer.Write(place.local!.name); break;
			case IrPlaceKind.Global: writer.Write(place.symbol); break;

			case IrPlaceKind.Field:
				var parent = place.parent!;
				if (parent.kind != IrPlaceKind.Target)
				{
					this.writePlace(writer, parent);
					writer.Write('.');
				}
				else if (parent.value!.kind == IrValueKind.AddressOf && parent.value.place!.kind != IrPlaceKind.Target)
				{
					this.writePlace(writer, parent.value.place);
					writer.Write('.');
				}
				else
				{
					this.writeValue(writer, parent.value, true);
					writer.Write("->");
				}
				writer.Write(place.symbol);
				break;

			case IrPlaceKind.Element:
				this.writeValue(writer, place.value!, true);
				writer.Write('[');
				this.writeValue(writer, place.index!, false);
				writer.Write(']');
				break;

			case IrPlaceKind.Target:
				writer.Write("(*");
				this.writeValue(writer, place.value!, true);
				writer.Write(')');
				break;
		}
	}

	// `nested` is true when the value is an operand of a larger expression and must group by itself.
	private void writeValue(TextWriter writer, IrValue value, bool nested)
	{
		switch (value.kind)
		{
			case IrValueKind.Integer:
				var negative = nested && value.integer.Sign < 0;
				if (negative) writer.Write('(');
				writeInteger(writer, value);
				if (negative) writer.Write(')');
				break;

			case IrValueKind.Decimal:
				writer.Write(value.text);
				if (value.type.size == 4) writer.Write('f');
				break;

			case IrValueKind.Bool: writer.Write(value.integer.IsZero ? '0' : '1'); break;
			case IrValueKind.Nil:
				if (value.type.kind == IrTypeKind.Weak)
				{
					writer.Write('(');
					writer.Write(weakName(value.type));
					writer.Write("){0}");
				}
				else if (value.type.kind == IrTypeKind.Trait) writer.Write("(struct EzTrait){0}");
				else if (value.type.kind == IrTypeKind.Struct)
				{
					writer.Write('(');
					this.writeType(writer, value.type);
					writer.Write("){0}");
				}
				else writer.Write('0');
				break;
			case IrValueKind.Text:
			case IrValueKind.Symbol: writer.Write(value.text); break;
			case IrValueKind.Read: this.writePlace(writer, value.place!); break;

			case IrValueKind.AddressOf:
				if (value.place!.kind == IrPlaceKind.Target)
				{
					this.writeValue(writer, value.place.value!, nested);
					break;
				}
				if (nested) writer.Write('(');
				writer.Write('&');
				this.writePlace(writer, value.place);
				if (nested) writer.Write(')');
				break;

			case IrValueKind.Unary: this.writeUnary(writer, value, nested); break;

			case IrValueKind.Binary:
				if (value.binaryOp == IrBinaryOp.WeakEqual)
				{
					writer.Write(isTraitWeak(value.a!.type) ? "EzTraitWeak_isEqual(" : "EzWeak_isEqual(");
					this.writeValue(writer, value.a!, false);
					writer.Write(", ");
					this.writeValue(writer, value.b!, false);
					writer.Write(')');
					break;
				}
				if (nested) writer.Write('(');
				this.writeValue(writer, value.a!, true);
				writer.Write(' ');
				writer.Write(binarySymbol(value.binaryOp));
				writer.Write(' ');
				this.writeValue(writer, value.b!, true);
				if (nested) writer.Write(')');
				break;

			case IrValueKind.Cast:
				writer.Write("((");
				this.writeType(writer, value.type);
				writer.Write(')');
				this.writeValue(writer, value.a!, true);
				writer.Write(')');
				break;

			case IrValueKind.Reinterpret:
				writer.Write("((union { ");
				this.writeType(writer, value.a!.type);
				writer.Write(" source; ");
				this.writeType(writer, value.type);
				writer.Write(" target; }){ .source = ");
				this.writeValue(writer, value.a, false);
				writer.Write(" }).target");
				break;
		}
	}

	private void writeUnary(TextWriter writer, IrValue value, bool nested)
	{
		switch (value.unaryOp)
		{
			case IrUnaryOp.Negate:
			case IrUnaryOp.Not:
				if (nested) writer.Write('(');
				writer.Write(value.unaryOp == IrUnaryOp.Negate ? '-' : '!');
				this.writeValue(writer, value.a!, true);
				if (nested) writer.Write(')');
				break;

			case IrUnaryOp.BitNot:
				// C widens a narrow operand first; the cast brings the result back to its own width.
				writer.Write("((");
				this.writeType(writer, value.type);
				writer.Write(")~");
				this.writeValue(writer, value.a!, true);
				writer.Write(')');
				break;

			case IrUnaryOp.WeakIsValid:
				writer.Write(isTraitWeak(value.a!.type) ? "EzTraitWeak_isValid(" : "EzWeak_isValid(");
				this.writeValue(writer, value.a!, false);
				writer.Write(')');
				break;

			case IrUnaryOp.WeakFrom:
				writer.Write(isTraitWeak(value.type) ? "EzTraitWeak(" : "EzWeak(");
				this.writeValue(writer, value.a!, false);
				writer.Write(')');
				break;

			case IrUnaryOp.TraitFrom:
				// From a weak reference of the implementing type: a weak trait reference.
				writer.Write(value.a!.type.kind == IrTypeKind.Weak ? "EzTraitWeak_from(" : "EzTrait(");
				this.writeValue(writer, value.a!, false);
				writer.Write(", ");
				if (value.b != null)
				{
					writer.Write("(EzTraitFunction* const*)");
					this.writeValue(writer, value.b, true);
				}
				else writer.Write(value.text);
				writer.Write(')');
				break;

			case IrUnaryOp.TraitPointer:
				this.writeValue(writer, value.a!, true);
				writer.Write(".ptr");
				break;

			case IrUnaryOp.HostOf:
				writer.Write("((");
				this.writeType(writer, value.type);
				writer.Write(")((char*)(");
				this.writeValue(writer, value.a!, false);
				writer.Write(") - offsetof(");
				this.writeType(writer, value.type.target!);
				writer.Write(", ");
				writer.Write(value.text);
				writer.Write(")))");
				break;

			case IrUnaryOp.WeakPointer:
				if (isTraitWeak(value.a!.type))
				{
					writer.Write("EzTraitWeak_get(");
					this.writeValue(writer, value.a!, false);
					writer.Write(')');
					break;
				}
				writer.Write("((");
				this.writeType(writer, value.type);
				writer.Write(')');
				this.writeValue(writer, value.a!, true);
				writer.Write(".ptr)");
				break;
		}
	}

	private static void writeInteger(TextWriter writer, IrValue value)
	{
		if (value.integer == long.MinValue)
		{
			writer.Write("(-9223372036854775807LL - 1LL)");
			return;
		}
		writer.Write(value.integer.ToString(CultureInfo.InvariantCulture));
		if (value.type.numeric == IrNumeric.Unsigned && value.type.size == 4) writer.Write('U');
		else if (value.integer > long.MaxValue) writer.Write("ULL");
		else if (value.integer < int.MinValue || value.integer > int.MaxValue) writer.Write("LL");
	}

	private static bool isTraitWeak(IrType type)
	{
		return type.kind == IrTypeKind.Weak && type.target!.kind == IrTypeKind.Trait;
	}

	private static string weakName(IrType type)
	{
		return isTraitWeak(type) ? "struct EzTraitWeak" : "struct EzWeak";
	}

	private static string binarySymbol(IrBinaryOp op)
	{
		switch (op)
		{
			case IrBinaryOp.And: return "&&";
			case IrBinaryOp.Or: return "||";
			default: return IrDump.binaryName(op);
		}
	}
}
