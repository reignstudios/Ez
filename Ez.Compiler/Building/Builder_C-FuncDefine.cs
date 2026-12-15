namespace Ez;

using System.IO;
using System.Linq;

public partial class Builder_C
{
	private bool inlineInitializer;

	// ---

	public override void writeFuncDefine(StreamWriter writer, FuncDefine funcDef, int tabCount)
	{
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
		if (funcDef.hasAttribute<ExternAttribute>()) return;
		var initOwner = funcDef.keyToken.kind == Token.Kind.InitKeyword && !funcDef.isAlias ? funcDef.ownDefine as TypeDefine : null;
		if (initOwner?.isMemory() == true && initOwner != Compiler.ezType_Memory) initOwner = null;
		if (initOwner != null && funcDef.definition is CodeScope initBody)
			this.writeInitializer(writer, funcDef, initOwner, initBody, tabCount);

		// Static (C term - file local)
		if (!funcDef.isUsedByOtherModules) writer.Write("static ");

		// Type
		var funcTypeName = funcDef.getTypeName() is TypeName unboundFuncTypeName ? this.getBoundTypeName(unboundFuncTypeName) : null;
		if (funcTypeName == null) writer.Write("void");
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
				var ownExternAttr = funcOwnTypeDef.getAttribute<ExternAttribute>();
				if (ownExternAttr != null)
				{
					this.writeExtern(writer, ownExternAttr);
				}
				else
				{
					this.writeTypeStart(writer, funcOwnTypeDef);
				}

				if (funcOwnTypeDef.isPointerWhenPassed()) writer.Write('*');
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

			if (initOwner != null && this.tryWriteLoweredBody(writer, funcDef, LoweringMode.Constructor))
			{
			}
			else if (initOwner != null)
			{
				writer.Write(" {");
				foreach (var node in funcDef.constructorSetup)
					this.writeStatement(writer, node, DefineContext.Function, tabCount + 1);
				writer.WriteLine();
				writeTabs(writer, tabCount + 1);
				this.writeFuncName(writer, funcDef);
				this.writeValueSuffix(writer, this.activeFunctionValues);
				writer.Write(initOwner.isHeapType() ? "__init(me" : "__init(&me");
				foreach (var parameter in funcDef.parameters ?? [])
				{
					if (parameter.isSpecializationParameter) continue;
					writer.Write(", _");
					this.writeToken(writer, parameter.nameToken);
				}
				writer.WriteLine(");");
				writeTabs(writer, tabCount + 1);
				writer.WriteLine("return me;");
				writeTabs(writer, tabCount);
				writer.Write('}');
			}
			else if (!this.tryWriteLoweredBody(writer, funcDef))
			{
				this.writeDefinition(writer, funcDef.definition, funcDef, DefineContext.Function, tabCount);
			}
		}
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

	private void writeInitializer(StreamWriter writer, FuncDefine function, TypeDefine owner, CodeScope body, int tabCount)
	{
		if (!function.isUsedByOtherModules) writer.Write("static ");
		writer.Write("void ");
		this.writeFuncName(writer, function);
		this.writeValueSuffix(writer, this.activeFunctionValues);
		writer.Write("__init(");
		this.writeTypeName(writer, this.getBoundTypeName(function.getTypeName()!), DefineContext.Member);
		writer.Write(owner.isHeapType() ? " me" : "* me");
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
		if (this.tryWriteLoweredBody(writer, function, LoweringMode.Initializer))
		{
			writer.WriteLine();
			writeTabs(writer, tabCount);
			return;
		}
		writer.Write(" {");
		this.inlineInitializer = !owner.isHeapType();
		try
		{
			foreach (var node in body.nodes)
				if (!function.constructorSetup.Contains(node)) this.writeStatement(writer, node, DefineContext.Function, tabCount + 1);
			this.writeScopeExitFrees(writer, body.scopeExitFrees, tabCount + 1);
		}
		finally { this.inlineInitializer = false; }
		writer.WriteLine();
		writeTabs(writer, tabCount);
		writer.WriteLine('}');
		writeTabs(writer, tabCount);
	}
}
