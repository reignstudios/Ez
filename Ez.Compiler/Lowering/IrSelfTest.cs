namespace Ez;

using System.Collections.Generic;
using System.IO;

// Hand-built IR used to check the dump and the C printer before the lowering pass exists.
// `ez selftest` prints the dump; `ez selftest -C` prints a C program that exits with 0 when the IR behaves.
public static class IrSelfTest
{
	public static void write(TextWriter writer, bool asC)
	{
		var module = build();
		if (!asC)
		{
			IrDump.writeModule(writer, module);
			return;
		}

		writer.WriteLine("#include <stdint.h>");
		writer.WriteLine("struct Pair { int32_t a; int32_t b; };");
		var printer = new IrPrinter_C();
		foreach (var function in module.functions) printer.writeFunction(writer, function, true);
		foreach (var function in module.functions)
		{
			writer.WriteLine();
			printer.writeFunction(writer, function, false);
		}
		writer.WriteLine();
		writer.WriteLine("int main(void) {");
		writer.WriteLine("\tif (ez_test_run() != 425) return 1;");
		writer.WriteLine("\tif (ez_test_nested() != 3) return 2;");
		writer.WriteLine("\tif (ez_test_negate(5) != 15) return 3;");
		writer.WriteLine("\treturn 0;");
		writer.WriteLine("}");
	}

	private static IrModule build()
	{
		var int32 = IrType.primitive("int32_t", IrNumeric.Signed, 4);
		var pair = IrType.named(IrTypeKind.Struct, "Pair");
		var module = new IrModule("SelfTest");

		// Sums the odd numbers below `n`: a loop, a labelled block, `%`, and comparisons.
		var sumOdd = new IrFunction("ez_test_sumOdd", int32) { isLocal = true };
		{
			var n = IrPlace.ofLocal(sumOdd.addParameter("_n", int32));
			var total = IrPlace.ofLocal(sumOdd.addLocal("_total", int32));
			var i = IrPlace.ofLocal(sumOdd.addLocal("_i", int32));
			var loop = sumOdd.addLabel();
			var skip = sumOdd.addLabel();

			var isEven = IrValue.binary(IrBinaryOp.Equal,
				IrValue.binary(IrBinaryOp.Modulo, IrValue.read(i), constant(2, int32), int32), constant(0, int32), int32);
			var loopBody = new List<IrStatement>
			{
				IrStatement.branch(
					IrValue.unary(IrUnaryOp.Not, IrValue.binary(IrBinaryOp.Less, IrValue.read(i), IrValue.read(n), int32), int32),
					new List<IrStatement> { IrStatement.leave(loop) }, null),
				IrStatement.block(skip, new List<IrStatement>
				{
					IrStatement.branch(isEven, new List<IrStatement> { IrStatement.leave(skip) }, null),
					IrStatement.assign(total, IrValue.binary(IrBinaryOp.Add, IrValue.read(total), IrValue.read(i), int32))
				}),
				IrStatement.assign(i, IrValue.binary(IrBinaryOp.Add, IrValue.read(i), constant(1, int32), int32))
			};

			sumOdd.body.Add(IrStatement.assign(total, constant(0, int32)));
			sumOdd.body.Add(IrStatement.assign(i, constant(0, int32)));
			sumOdd.body.Add(IrStatement.loop(loop, loopBody));
			sumOdd.body.Add(IrStatement.ret(IrValue.read(total)));
		}
		module.functions.Add(sumOdd);

		// Swaps the fields of a pair through a pointer.
		var swap = new IrFunction("ez_test_swap", IrType.voidType) { isLocal = true };
		{
			var p = IrPlace.ofLocal(swap.addParameter("_p", IrType.pointer(pair)));
			var held = IrPlace.ofLocal(swap.addTemporary(int32));
			var a = IrPlace.ofField(IrPlace.ofTarget(IrValue.read(p)), "a", int32);
			var b = IrPlace.ofField(IrPlace.ofTarget(IrValue.read(p)), "b", int32);
			swap.body.Add(IrStatement.assign(held, IrValue.read(a)));
			swap.body.Add(IrStatement.assign(a, IrValue.read(b)));
			swap.body.Add(IrStatement.assign(b, IrValue.read(held)));
		}
		module.functions.Add(swap);

		// Calls with temporaries, address-of, and element access.
		var run = new IrFunction("ez_test_run", int32);
		{
			var value = IrPlace.ofLocal(run.addLocal("_value", pair));
			var sum = IrPlace.ofLocal(run.addTemporary(int32));
			var first = IrPlace.ofField(IrPlace.ofElement(IrValue.addressOf(value), constant(0, int32), pair), "a", int32);
			run.body.Add(IrStatement.assign(IrPlace.ofField(value, "a", int32), constant(3, int32)));
			run.body.Add(IrStatement.assign(IrPlace.ofField(value, "b", int32), constant(4, int32)));
			run.body.Add(IrStatement.call(swap.name, new[] { IrValue.addressOf(value) }, null));
			run.body.Add(IrStatement.call(sumOdd.name, new[] { constant(10, int32) }, sum));
			run.body.Add(IrStatement.ret(IrValue.binary(IrBinaryOp.Add,
				IrValue.binary(IrBinaryOp.Multiply, IrValue.read(first), constant(100, int32), int32), IrValue.read(sum), int32)));
		}
		module.functions.Add(run);

		// Leaves an outer loop from an inner one.
		var nested = new IrFunction("ez_test_nested", int32);
		{
			var count = IrPlace.ofLocal(nested.addLocal("_count", int32));
			var outer = nested.addLabel();
			var inner = nested.addLabel();
			nested.body.Add(IrStatement.assign(count, constant(0, int32)));
			nested.body.Add(IrStatement.loop(outer, new List<IrStatement>
			{
				IrStatement.loop(inner, new List<IrStatement>
				{
					IrStatement.assign(count, IrValue.binary(IrBinaryOp.Add, IrValue.read(count), constant(1, int32), int32)),
					IrStatement.branch(IrValue.binary(IrBinaryOp.Equal, IrValue.read(count), constant(3, int32), int32),
						new List<IrStatement> { IrStatement.leave(outer) },
						new List<IrStatement> { IrStatement.next() })
				})
			}));
			nested.body.Add(IrStatement.ret(IrValue.read(count)));
		}
		module.functions.Add(nested);

		// Grouping: -(-10) - (n - 10) must not print as `--10` or regroup the subtraction.
		var negate = new IrFunction("ez_test_negate", int32);
		{
			var n = IrPlace.ofLocal(negate.addParameter("_n", int32));
			negate.body.Add(IrStatement.ret(IrValue.binary(IrBinaryOp.Subtract,
				IrValue.unary(IrUnaryOp.Negate, constant(-10, int32), int32),
				IrValue.binary(IrBinaryOp.Subtract, IrValue.read(n), constant(10, int32), int32), int32)));
		}
		module.functions.Add(negate);

		return module;
	}

	private static IrValue constant(int value, IrType type)
	{
		return IrValue.ofInteger(value, type);
	}
}
