namespace Ez;

using System.Collections.Generic;
using System.Globalization;
using System.IO;

// Writes IR as readable text for debugging. The format is not parsed anywhere.
internal static class IrDump
{
	internal static void writeModule(TextWriter writer, IrModule module)
	{
		writer.WriteLine($"module {module.name}");
		foreach (var function in module.functions)
		{
			writer.WriteLine();
			writeFunction(writer, function);
		}
	}

	internal static void writeFunction(TextWriter writer, IrFunction function)
	{
		writer.Write(function.isLocal ? "local func " : "func ");
		writer.Write(function.name);
		writer.Write('(');
		for (int i = 0; i < function.parameters.Count; ++i)
		{
			if (i != 0) writer.Write(", ");
			writer.Write(function.parameters[i].name);
			writer.Write(' ');
			writeType(writer, function.parameters[i].type);
		}
		writer.Write(')');
		if (function.returnType.kind != IrTypeKind.Void)
		{
			writer.Write(' ');
			writeType(writer, function.returnType);
		}
		writer.WriteLine();

		foreach (var local in function.locals)
		{
			writer.Write("\tvar ");
			writer.Write(local.name);
			writer.Write(' ');
			writeType(writer, local.type);
			writer.WriteLine();
		}
		writeBody(writer, function.body, 1);
	}

	private static void writeType(TextWriter writer, IrType type)
	{
		if (type.isConst) writer.Write("const ");
		switch (type.kind)
		{
			case IrTypeKind.Void: writer.Write("void"); break;
			case IrTypeKind.Pointer:
				writer.Write('*');
				writeType(writer, type.target!);
				break;
			case IrTypeKind.Weak:
				writer.Write('!');
				writeType(writer, type.target!);
				break;
			case IrTypeKind.Trait:
				writer.Write("trait ");
				writer.Write(type.name);
				break;
			case IrTypeKind.Table: writer.Write("table"); break;
			default: writer.Write(type.name); break;
		}
	}

	private static void writeBody(TextWriter writer, List<IrStatement> body, int tabCount)
	{
		foreach (var statement in body) writeStatement(writer, statement, tabCount);
	}

	private static void writeStatement(TextWriter writer, IrStatement statement, int tabCount)
	{
		for (int i = 0; i < tabCount; ++i) writer.Write('\t');
		switch (statement.kind)
		{
			case IrStatementKind.Assign:
				writePlace(writer, statement.place!);
				writer.Write(" = ");
				writeValue(writer, statement.value!);
				writer.WriteLine();
				break;

			case IrStatementKind.CallTable:
				if (statement.place != null)
				{
					writePlace(writer, statement.place);
					writer.Write(" = ");
				}
				writer.Write("callTable ");
				writeValue(writer, statement.value!);
				writer.Write('[');
				writer.Write(statement.label);
				writer.Write("](");
				for (int i = 0; i < statement.arguments!.Length; ++i)
				{
					if (i != 0) writer.Write(", ");
					writeValue(writer, statement.arguments[i]);
				}
				writer.WriteLine(')');
				break;

			case IrStatementKind.Call:
				if (statement.place != null)
				{
					writePlace(writer, statement.place);
					writer.Write(" = ");
				}
				writer.Write("call ");
				writer.Write(statement.symbol);
				writer.Write('(');
				for (int i = 0; i < statement.arguments!.Length; ++i)
				{
					if (i != 0) writer.Write(", ");
					writeValue(writer, statement.arguments[i]);
				}
				writer.WriteLine(')');
				break;

			case IrStatementKind.If:
				writer.Write("if ");
				writeValue(writer, statement.value!);
				writer.WriteLine();
				writeBody(writer, statement.body!, tabCount + 1);
				if (statement.elseBody != null)
				{
					for (int i = 0; i < tabCount; ++i) writer.Write('\t');
					writer.WriteLine("else");
					writeBody(writer, statement.elseBody, tabCount + 1);
				}
				break;

			case IrStatementKind.Switch:
				writer.Write("switch ");
				writeValue(writer, statement.value!);
				writer.WriteLine();
				foreach (var switchCase in statement.cases!)
				{
					for (int i = 0; i <= tabCount; ++i) writer.Write('\t');
					writer.Write("case");
					foreach (var caseValue in switchCase.values)
					{
						writer.Write(' ');
						writeValue(writer, caseValue);
					}
					writer.WriteLine();
					writeBody(writer, switchCase.body, tabCount + 2);
				}
				if (statement.elseBody != null)
				{
					for (int i = 0; i <= tabCount; ++i) writer.Write('\t');
					writer.WriteLine("else");
					writeBody(writer, statement.elseBody, tabCount + 2);
				}
				break;

			case IrStatementKind.Loop:
				writer.WriteLine($"loop L{statement.label}");
				writeBody(writer, statement.body!, tabCount + 1);
				break;

			case IrStatementKind.Block:
				writer.WriteLine($"block L{statement.label}");
				writeBody(writer, statement.body!, tabCount + 1);
				break;

			case IrStatementKind.Break:
				writer.WriteLine($"break L{statement.label}");
				break;

			case IrStatementKind.Continue:
				writer.WriteLine("continue");
				break;

			case IrStatementKind.Return:
				writer.Write("return");
				if (statement.value != null)
				{
					writer.Write(' ');
					writeValue(writer, statement.value);
				}
				writer.WriteLine();
				break;

			case IrStatementKind.Drop:
				writer.Write("drop ");
				writer.Write(statement.symbol);
				writer.Write('(');
				writeValue(writer, statement.value!);
				writer.WriteLine(')');
				break;

			case IrStatementKind.FreeScope:
				writer.WriteLine("free");
				writeBody(writer, statement.body!, tabCount + 1);
				for (int i = 0; i < tabCount; ++i) writer.Write('\t');
				writer.WriteLine("drain");
				writeBody(writer, statement.elseBody!, tabCount + 1);
				break;


			case IrStatementKind.Abort:
				writer.WriteLine($"abort {statement.text}");
				break;
		}
	}

	private static void writePlace(TextWriter writer, IrPlace place)
	{
		switch (place.kind)
		{
			case IrPlaceKind.Local: writer.Write(place.local!.name); break;
			case IrPlaceKind.Global: writer.Write(place.symbol); break;
			case IrPlaceKind.Field:
				writePlace(writer, place.parent!);
				writer.Write('.');
				writer.Write(place.symbol);
				break;
			case IrPlaceKind.Element:
				writeValue(writer, place.value!);
				writer.Write('[');
				writeValue(writer, place.index!);
				writer.Write(']');
				break;
			case IrPlaceKind.Target:
				writer.Write("target(");
				writeValue(writer, place.value!);
				writer.Write(')');
				break;
		}
	}

	private static void writeValue(TextWriter writer, IrValue value)
	{
		switch (value.kind)
		{
			case IrValueKind.Integer: writer.Write(value.integer.ToString(CultureInfo.InvariantCulture)); break;
			case IrValueKind.Bool: writer.Write(value.integer.IsZero ? "false" : "true"); break;
			case IrValueKind.Nil: writer.Write("nil"); break;
			case IrValueKind.Decimal:
			case IrValueKind.Text:
			case IrValueKind.Symbol: writer.Write(value.text); break;
			case IrValueKind.Read: writePlace(writer, value.place!); break;
			case IrValueKind.AddressOf:
				writer.Write("addressOf(");
				writePlace(writer, value.place!);
				writer.Write(')');
				break;
			case IrValueKind.Unary:
				writer.Write(unaryName(value.unaryOp));
				writer.Write('(');
				writeValue(writer, value.a!);
				writer.Write(')');
				break;
			case IrValueKind.Binary:
				writer.Write('(');
				writeValue(writer, value.a!);
				writer.Write(' ');
				writer.Write(binaryName(value.binaryOp));
				writer.Write(' ');
				writeValue(writer, value.b!);
				writer.Write(')');
				break;
			case IrValueKind.Cast:
				writer.Write("cast(");
				writeValue(writer, value.a!);
				writer.Write(", ");
				writeType(writer, value.type);
				writer.Write(')');
				break;
			case IrValueKind.Reinterpret:
				writer.Write("reinterpret(");
				writeValue(writer, value.a!);
				writer.Write(", ");
				writeType(writer, value.type);
				writer.Write(')');
				break;
		}
	}

	private static string unaryName(IrUnaryOp op)
	{
		switch (op)
		{
			case IrUnaryOp.Negate: return "negate";
			case IrUnaryOp.Not: return "not";
			case IrUnaryOp.BitNot: return "bitNot";
			case IrUnaryOp.WeakIsValid: return "weakIsValid";
			case IrUnaryOp.WeakFrom: return "weakFrom";
			case IrUnaryOp.TraitFrom: return "traitFrom";
			case IrUnaryOp.TraitPointer: return "traitPointer";
			default: return "weakPointer";
		}
	}

	internal static string binaryName(IrBinaryOp op)
	{
		switch (op)
		{
			case IrBinaryOp.Add: return "+";
			case IrBinaryOp.Subtract: return "-";
			case IrBinaryOp.Multiply: return "*";
			case IrBinaryOp.Divide: return "/";
			case IrBinaryOp.Modulo: return "%";
			case IrBinaryOp.BitAnd: return "&";
			case IrBinaryOp.BitOr: return "|";
			case IrBinaryOp.BitXor: return "^";
			case IrBinaryOp.Equal: return "==";
			case IrBinaryOp.NotEqual: return "!=";
			case IrBinaryOp.Less: return "<";
			case IrBinaryOp.LessEqual: return "<=";
			case IrBinaryOp.Greater: return ">";
			case IrBinaryOp.GreaterEqual: return ">=";
			case IrBinaryOp.And: return "and";
			case IrBinaryOp.Or: return "or";
			default: return "weakEqual";
		}
	}
}
