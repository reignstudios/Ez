namespace Ez;

using System;
using System.IO;
using System.Text;

public partial class Builder_C : IrNames
{
	private Lowering? lowering;
	private readonly IrPrinter_C irPrinter = new IrPrinter_C();

	// Development switches: EZ_IR=0 disables the IR path; EZ_IR_LOG=1 reports each function's path.
	private static readonly bool irEnabled = Environment.GetEnvironmentVariable("EZ_IR") != "0";
	private static readonly bool irLogged = Environment.GetEnvironmentVariable("EZ_IR_LOG") == "1";

	// Writes the function body through the IR when the lowering pass covers it.
	private bool tryWriteLoweredBody(StreamWriter writer, FuncDefine funcDef, LoweringMode mode = LoweringMode.Body)
	{
		if (!irEnabled) return false;
		if (this.activeGenerics != null || this.activeValueFunction != null) return false;
		if (this.iteratorExpansion != null || this.activeYield != null) return false;

		if (this.lowering == null) this.lowering = new Lowering(this);
		var function = this.lowering.tryLowerFunction(funcDef, mode);

		if (irLogged)
		{
			var path = function != null ? "lowered" : $"fallback ({this.lowering.fallbackReason})";
			var suffix = mode == LoweringMode.Initializer ? "__init" : "";
			Console.WriteLine($"IR {((IrNames)this).functionSymbol(funcDef)}{suffix}: {path}");
		}

		if (function == null) return false;
		this.irPrinter.writeBody(writer, function);
		return true;
	}

	string IrNames.functionSymbol(FuncDefine function)
	{
		using var stream = new MemoryStream();
		using (var writer = new StreamWriter(stream, leaveOpen: true))
		{
			this.writeCallFuncName(writer, function);
		}
		return Encoding.UTF8.GetString(stream.ToArray());
	}

	string IrNames.typeSymbol(TypeName type)
	{
		using var stream = new MemoryStream();
		using (var writer = new StreamWriter(stream, leaveOpen: true))
		{
			this.writeTypeName(writer, type, DefineContext.Generic);
		}
		return Encoding.UTF8.GetString(stream.ToArray());
	}

	string IrNames.pathSymbol(NamedDefine define)
	{
		using var stream = new MemoryStream();
		using (var writer = new StreamWriter(stream, leaveOpen: true))
		{
			this.writePath(writer, define);
		}
		return Encoding.UTF8.GetString(stream.ToArray());
	}
}
