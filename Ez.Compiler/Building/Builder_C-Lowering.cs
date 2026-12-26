namespace Ez;

using System;
using System.IO;
using System.Text;

public partial class Builder_C : IrNames
{
	private Lowering? lowering;
	private readonly IrPrinter_C irPrinter = new IrPrinter_C();

	// Writes the function body through the IR.
	private void writeLoweredBody(StreamWriter writer, FuncDefine funcDef, LoweringMode mode = LoweringMode.Body)
	{
		if (this.lowering == null) this.lowering = new Lowering(this);
		var function = this.lowering.lower(funcDef, mode);
		this.irPrinter.writeBody(writer, function);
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
		var symbol = Encoding.UTF8.GetString(stream.ToArray());
		// A shader is written whole, so the functions its stages reach are found again by the names they are called by.
		if (this.shaderCallees != null) this.shaderCallees[symbol] = function;
		return symbol;
	}

	IrContext IrNames.typeContext(TypeDefine type, TypeName? name)
	{
		return new IrContext(type, type.isGeneric() ? this.getEmissionBindings(name) : null);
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

	string IrNames.storageSymbol(TypeName type)
	{
		using var stream = new MemoryStream();
		using (var writer = new StreamWriter(stream, leaveOpen: true))
		{
			this.writeTypeName(writer, type, DefineContext.Member);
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
