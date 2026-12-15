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
			if (function == this.activeValueFunction) this.writeValueSuffix(writer, this.activeFunctionValues);
		}
		return Encoding.UTF8.GetString(stream.ToArray());
	}

	string IrNames.calleeSymbol(FuncDefine function, TypeName? context, Generic[]? values)
	{
		using var stream = new MemoryStream();
		using (var writer = new StreamWriter(stream, leaveOpen: true))
		{
			this.writeSpecializedFuncName(writer, function, context);
			this.writeValueSuffix(writer, values);
		}
		return Encoding.UTF8.GetString(stream.ToArray());
	}

	string IrNames.pathSymbolIn(NamedDefine define, TypeName context)
	{
		var definition = context.getTypeDefine();
		var owner = definition?.getTypeDefine() ?? definition;
		var previousType = this.activeGenericTypeDefine;
		var previousGenerics = this.activeGenerics;
		this.activeGenericTypeDefine = owner;
		this.activeGenerics = context.usedGenerics;

		using var stream = new MemoryStream();
		using (var writer = new StreamWriter(stream, leaveOpen: true))
		{
			this.writePath(writer, define);
		}

		this.activeGenericTypeDefine = previousType;
		this.activeGenerics = previousGenerics;
		return Encoding.UTF8.GetString(stream.ToArray());
	}

	string IrNames.structSymbol(TypeName type)
	{
		using var stream = new MemoryStream();
		using (var writer = new StreamWriter(stream, leaveOpen: true))
		{
			this.writeMangledTypePath(writer, type, includeDecorations: false);
		}
		return Encoding.UTF8.GetString(stream.ToArray());
	}

	TypeName IrNames.bindType(TypeName type)
	{
		return this.getBoundTypeName(type);
	}

	TypeName IrNames.calleeType(TypeName type, FuncDefine callee, TypeName? context, Generic[]? values)
	{
		if (values != null) type = type.substituteGenerics(callee, new UsedGenerics(values));
		var owner = context?.getTypeDefine();
		if (owner != null && context!.genericArgs != null && type.dependsOn(owner))
		{
			var bindings = this.getEmissionBindings(context);
			if (bindings != null) type = bindings.bindType(owner, type);
		}
		return this.getBoundTypeName(type);
	}

	Node? IrNames.specializationNode(NamedDefine define)
	{
		if (define is ParamDefine parameter && parameter.isSpecializationParameter && !parameter.isTypeParameter &&
			this.activeValueFunction != null && this.activeValueFunction.parameters != null && this.activeFunctionValues != null)
		{
			int index = 0;
			foreach (var item in this.activeValueFunction.parameters)
			{
				if (!item.isSpecializationParameter) continue;
				if (item == parameter) return this.activeFunctionValues[index].typeNode;
				++index;
			}
		}

		if (define is GenericDefine generic && generic.valueType != null)
		{
			if (this.activeGenericTypeDefine != generic.ownDefine || this.activeGenerics == null)
				throw new Compiler.Error($"Missing prepared value parameter: {define.nameToken.toError()}");
			return this.activeGenerics.arguments[generic.index].typeNode;
		}
		return null;
	}

	bool IrNames.isActiveOwner(TypeDefine type)
	{
		return this.activeGenerics != null && this.activeGenericTypeDefine == type;
	}

	UsedGenerics? IrNames.activeBindings()
	{
		return this.activeGenerics;
	}

	IrContext IrNames.context()
	{
		return new IrContext(this.activeGenericTypeDefine, this.activeGenerics);
	}

	void IrNames.setContext(IrContext context)
	{
		this.activeGenericTypeDefine = context.type;
		this.activeGenerics = context.generics;
	}

	IrContext IrNames.iteratorContext(FuncDefine function, TypeName? receiverType)
	{
		var owner = function.ownDefine as TypeDefine;
		return new IrContext(owner, owner == null ? null : this.getEmissionBindings(receiverType));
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
