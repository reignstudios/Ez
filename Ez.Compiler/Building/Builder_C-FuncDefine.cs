namespace Ez;

using System.IO;
using System.Linq;

public partial class Builder_C
{
	private bool inlineInitializer;

	// ---

	public override void writeFuncDefine(StreamWriter writer, FuncDefine funcDef, int tabCount)
	{
		if (funcDef.keyToken.kind == Token.Kind.IterKeyword) return;
		// Skip if function is extern.
		if (funcDef.hasAttribute<ExternAttribute>()) return;
		var outputTimer = this.isHeader ? null : System.Diagnostics.Stopwatch.StartNew(); // TEMP: OUTPUTTIMER
		var validationTicks = TypeDefine.outputValidationTicks; // TEMP: OUTPUTTIMER
		var validationCount = TypeDefine.outputValidationCount; // TEMP: OUTPUTTIMER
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
			wroteParams = funcDef.parameters.Length > 0;
			for (int i = 0; i < funcDef.parameters.Length; ++i)
			{
				if (i != 0 || wroteMe) writer.Write(", ");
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

			if (initOwner != null)
			{
				writer.Write(" {");
				foreach (var node in funcDef.constructorSetup)
					this.writeStatement(writer, node, DefineContext.Function, tabCount + 1);
				writer.WriteLine();
				writeTabs(writer, tabCount + 1);
				this.writeFuncName(writer, funcDef);
				writer.Write(initOwner.isHeapType() ? "__init(me" : "__init(&me");
				foreach (var parameter in funcDef.parameters ?? [])
				{
					writer.Write(", _");
					this.writeToken(writer, parameter.nameToken);
				}
				writer.WriteLine(");");
				writeTabs(writer, tabCount + 1);
				writer.WriteLine("return me;");
				writeTabs(writer, tabCount);
				writer.Write('}');
			}
			else this.writeDefinition(writer, funcDef.definition, funcDef, DefineContext.Function, tabCount);
		}
		// TEMP: OUTPUTTIMER — report slow definitions without flooding the build log.
		if (outputTimer != null && outputTimer.Elapsed.TotalMilliseconds >= 10)
		{
			var validationMs = System.Diagnostics.Stopwatch.GetElapsedTime(validationTicks, TypeDefine.outputValidationTicks).TotalMilliseconds;
			System.Console.WriteLine(System.FormattableString.Invariant($"- C output [{funcDef.ownModule?.textPath()}] {funcDef.ownDefine?.nameToken.toText()}.{(funcDef.keyToken.kind == Token.Kind.InitKeyword ? "init " : "")}{funcDef.nameToken.toText()}: {outputTimer.Elapsed.TotalMilliseconds:F2} ms ({validationMs:F2} ms in {TypeDefine.outputValidationCount - validationCount} generic validations)"));
		} // TEMP: OUTPUTTIMER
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
				var paramTypeName = funcDef.parameters[i].getTypeName() is TypeName unboundParamTypeName ? this.getBoundTypeName(unboundParamTypeName) : null;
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
		writer.Write("__init(");
		this.writeTypeName(writer, this.getBoundTypeName(function.getTypeName()!), DefineContext.Member);
		writer.Write(owner.isHeapType() ? " me" : "* me");
		foreach (var parameter in function.parameters ?? [])
		{
			writer.Write(", ");
			this.writeParamDefine(writer, parameter);
		}
		if (this.isHeader)
		{
			writer.WriteLine(");");
			writeTabs(writer, tabCount);
			return;
		}
		writer.Write(") {");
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
