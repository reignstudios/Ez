namespace Ez;

using System.IO;
using System.Linq;

public partial class Builder_C
{
	public override void writeFuncDefine(StreamWriter writer, FuncDefine funcDef, int tabCount)
	{
		// A function of `impl List<Item Equal> { }` exists only for the specializations that fit.
		if (funcDef.requirements != null && funcDef.ownDefine == this.activeGenericTypeDefine && !funcDef.fitsSpecialization(this.activeGenerics)) return;

		if (funcDef.parameters?.Any(parameter => parameter.isSpecializationParameter) != true)
		{
			this.writeFunctionSpecialization(writer, funcDef, tabCount);
			return;
		}
		
		var previous = this.activeFunctionValues;
		var previousBindings = this.activeFunctionBindings;
		var previousFunction = this.activeValueFunction;

		this.activeValueFunction = funcDef;
		
		foreach (var specialization in funcDef.valueSpecializations)
		{
			if (specialization.owner != this.activeGenerics && specialization.owner != null) continue;
			
			this.activeFunctionValues = specialization.values;
			this.activeFunctionBindings = specialization.bindings;
			this.writeFunctionSpecialization(writer, funcDef, tabCount);
			
			writer.WriteLine();
			writeTabs(writer, tabCount);
		}
		
		this.activeFunctionValues = previous;
		this.activeFunctionBindings = previousBindings;
		this.activeValueFunction = previousFunction;
	}

	private Generic[]? activeFunctionValues;
	private UsedGenerics? activeFunctionBindings;
	private FuncDefine? activeValueFunction;

	private void writeValueSuffix(StreamWriter writer, Generic[]? values)
	{
		if (values == null) return;
		foreach (var argument in values)
		{
			writer.Write('_');
			if (argument.value != null) writer.Write(argument.value.getSuffix());
			else this.writeMangledTypePath(writer, argument.typeName!);
		}
	}

	private void writeFunctionSpecialization(StreamWriter writer, FuncDefine funcDef, int tabCount)
	{
		if (funcDef.keyToken.kind == Token.Kind.IterKeyword) return;
		// Skip if function is extern.
		if (funcDef.hasAttribute<CAttribute>()) return;
		var initOwner = funcDef.keyToken.kind == Token.Kind.InitKeyword && !funcDef.isAlias ? funcDef.ownDefine as TypeDefine : null;
		if (initOwner?.isMemory() == true && initOwner != Compiler.ezType_Memory) initOwner = null;
		if (initOwner != null && funcDef.definition is CodeScope initBody)
			this.writeInitializer(writer, funcDef, initOwner, initBody, tabCount);
		// An aspect is only built in its entity's slot, so it has no constructor of its own.
		if (initOwner != null && initOwner.isAspect()) return;

		var funcTypeName = funcDef.getTypeName() is TypeName unboundFuncTypeName ? this.getBoundTypeName(unboundFuncTypeName) : null;
		var viaDestination = funcTypeName != null && Lowering.returnsThroughDestination(funcDef, funcTypeName);
		var failureForm = Lowering.failureForm(funcDef, funcTypeName);
		if (failureForm == FailureForm.OutParam) viaDestination = true;
		if (failureForm == FailureForm.Result) this.writeResultStruct(writer, funcTypeName!, tabCount);

		this.writeLinkage(writer, funcDef);

		// Type
		if (failureForm == FailureForm.Direct || failureForm == FailureForm.OutParam) writer.Write("EzStatus");
		else if (failureForm == FailureForm.Result)
		{
			writer.Write("struct ");
			writer.Write(Lowering.resultPrefix);
			this.writeMangledTypePath(writer, funcTypeName!, includeDecorations: false);
		}
		else if (funcTypeName == null || viaDestination) writer.Write("void");
		else
		{
			this.writeTypeName(writer, funcTypeName, DefineContext.Member);
			if (funcDef.returnDefine != null && funcDef.returnDefine.isIndirectRef(funcTypeName)) writer.Write('*');
		}

		// Name
		writer.Write(' ');
		this.writeFuncName(writer, funcDef);
		this.writeValueSuffix(writer, this.activeFunctionValues);

		// Parameters
		writer.Write('(');

		var wroteMe = false;
		var wroteParams = false;

		if (funcDef.meToken != null && funcDef.ownDefine != null)
		{
			if (funcDef.ownDefine is TypeDefine funcOwnTypeDef)
			{
				var ownExternAttr = funcOwnTypeDef.getAttribute<CAttribute>();
				if (funcOwnTypeDef.isTrait())
				{
					writer.Write("struct EzTrait");
				}
				else if (ownExternAttr != null)
				{
					this.writeExtern(writer, ownExternAttr);
				}
				else
				{
					this.writeTypeStart(writer, funcOwnTypeDef);
				}

				if (funcOwnTypeDef.isReceiverByReference() && !funcOwnTypeDef.isTrait()) writer.Write('*');
			}
			else
			{
				writer.Write("struct ");
				this.writePath(writer, funcDef.ownDefine);
			}
			
			writer.Write(" me");
			wroteMe = true;
		}

		if (funcDef.parameters != null)
		{
			for (int i = 0; i < funcDef.parameters.Length; ++i)
			{
				if (funcDef.parameters[i].isSpecializationParameter) continue;
				
				if (wroteParams || wroteMe) writer.Write(", ");
				wroteParams = true;
				
				this.writeParamDefine(writer, funcDef.parameters[i]);
			}
		}

		if (viaDestination)
		{
			if (wroteParams || wroteMe) writer.Write(", ");
			wroteParams = true;
			this.writeTypeName(writer, funcTypeName!, DefineContext.Member);
			writer.Write("* ");
			writer.Write(Lowering.destinationName);
		}

		if (!wroteMe && !wroteParams)
		{
			writer.Write("void"); // Write `void` when empty parameters.
		}

		writer.Write(')');

		// Definition
		if (this.isHeader)
		{
			writer.Write(';'); // NOTE: Don't write definition in header.
		}
		else
		{
			if (funcDef.definition == null)
			{
				throw new Compiler.Error($"Function has no definition: {funcDef.nameToken.toError()}");
			}

			if (initOwner != null) this.writeLoweredBody(writer, funcDef, LoweringMode.Constructor);
			else this.writeLoweredBody(writer, funcDef);
		}
	}

	// The `{ item, status }` pair a `[Result]` function returns. Every declaration brings its own guarded definition.
	private void writeResultStruct(StreamWriter writer, TypeName typeName, int tabCount)
	{
		using var stream = new MemoryStream();
		using (var nameWriter = new StreamWriter(stream, leaveOpen: true))
		{
			nameWriter.Write(Lowering.resultPrefix);
			this.writeMangledTypePath(nameWriter, typeName, includeDecorations: false);
		}
		var name = System.Text.Encoding.UTF8.GetString(stream.ToArray());

		writer.WriteLine();
		writer.WriteLine($"#ifndef {name}_defined");
		writer.WriteLine($"#define {name}_defined");
		writer.Write($"struct {name} {{ ");
		this.writeTypeName(writer, typeName, DefineContext.Member);
		writer.WriteLine(" item; EzStatus status; };");
		writer.WriteLine("#endif");
		writeTabs(writer, tabCount);
	}

	// ---

	private void writeFuncName(StreamWriter writer, FuncDefine funcDef)
	{
		this.writePath(writer, funcDef);

		if (funcDef.parameters != null)
		{
			//writer.Write("__");

			for (int i = 0; i < funcDef.parameters.Length; ++i)
			{
				if (funcDef.parameters[i].isTypeParameter) continue;
				var paramTypeName = funcDef.parameters[i].getTypeName();
				if (paramTypeName?.dependsOn(funcDef) == true)
				{
					writer.Write("_generic");
					this.writeToken(writer, paramTypeName.token);
					continue;
				}
				if (paramTypeName != null) paramTypeName = this.getBoundTypeName(paramTypeName);
				if (paramTypeName != null)
				{
					writer.Write("_");
					this.writeMangledTypePath(writer, paramTypeName);
				}
			}
		}
	}

	// What stands before the result type. A function of this file alone is `static inline`: the C compiler inlines a
	// function declared `inline` up to a far larger size than one that is not. One other modules call stays as it is, and
	// `-flto` inlines it. `@inline` asks for every call to be replaced (the `EZ_INLINE` macros of `Ez.h`): the shared form
	// is written on the definition only, and keeps the symbol of the function.
	private void writeLinkage(StreamWriter writer, FuncDefine function)
	{
		var forced = function.hasAttribute<InlineAttribute>();
		if (!function.isUsedByOtherModules) writer.Write(forced ? "EZ_INLINE_LOCAL " : "static inline ");
		else if (forced && !this.isHeader) writer.Write("EZ_INLINE_SHARED ");
	}

	private void writeInitializer(StreamWriter writer, FuncDefine function, TypeDefine owner, CodeScope body, int tabCount)
	{
		this.writeLinkage(writer, function);
		writer.Write(Lowering.initReports(function) ? "EzStatus " : "void ");
		this.writeFuncName(writer, function);
		this.writeValueSuffix(writer, this.activeFunctionValues);
		writer.Write("__init(");
		this.writeTypeName(writer, this.getBoundTypeName(function.getTypeName()!), DefineContext.Member);
		writer.Write(owner.isPointerWhenMember() ? " me" : "* me");
		foreach (var parameter in function.parameters ?? [])
		{
			if (parameter.isSpecializationParameter) continue;
			writer.Write(", ");
			this.writeParamDefine(writer, parameter);
		}
		if (this.isHeader)
		{
			writer.WriteLine(");");
			writeTabs(writer, tabCount);
			return;
		}
		writer.Write(')');
		this.writeLoweredBody(writer, function, LoweringMode.Initializer);
		writer.WriteLine();
		writeTabs(writer, tabCount);
	}
}
