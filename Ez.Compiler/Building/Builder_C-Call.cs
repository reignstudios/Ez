namespace Ez;

using System.IO;

public partial class Builder_C
{
	public override void writeCall(StreamWriter writer, Call call, DefineContext context)
	{
		if (call.funcDefine == null) throw new Compiler.Error($"Call has no function definition.");

		var callGenericContext = this.resolveActiveTypeName(call.getGenericContextTypeName());
		var allocatesMemory = call.baseInitOwner?.isMemory() == true;
		if (allocatesMemory)
		{
			writer.Write("me = (");
			this.writeTypeStart(writer, call.baseInitOwner!);
			writer.Write("*)");
		}
		this.writeSpecializedFuncName(writer, call.funcDefine, callGenericContext);
		if (call.baseInitOwner != null && !allocatesMemory) writer.Write("__init");
		writer.Write('(');

		this.writeCallArguments(writer, call, call.funcDefine, callGenericContext, context);
	}

	// ---

	private void writeCallFuncName(StreamWriter writer, FuncDefine funcDefine)
	{
		var funcExtern = funcDefine.getAttribute<ExternAttribute>();
		if (funcExtern != null)
		{
			this.writeExtern(writer, funcExtern);
		}
		else
		{
			this.writeFuncName(writer, funcDefine);
		}
	}

	private void writeSpecializedFuncName(StreamWriter writer, FuncDefine funcDef, TypeName? callGenericContext)
	{
		if (funcDef.ownDefine is TypeDefine calleeOwnerTypeDef &&
			calleeOwnerTypeDef.isGeneric() &&
			callGenericContext != null &&
			callGenericContext.genericArgs != null)
		{
			var calleeGenerics = callGenericContext.usedGenerics;
			if (calleeGenerics == null)
			{
				var calleeTypeNames = new TypeName[callGenericContext.genericArgs.Length];
				var calleeTypeDefs = new TypeDefine[callGenericContext.genericArgs.Length];
				
				for (int i = 0; i < callGenericContext.genericArgs.Length; ++i)
				{
					var argName = this.resolveActiveTypeName(callGenericContext.genericArgs[i].typeName)!;
					calleeTypeNames[i] = argName;
					calleeTypeDefs[i] = argName.getTypeDefine()!;
				}
				
				calleeGenerics = new UsedGenerics(calleeTypeNames, calleeTypeDefs);
			}

			var prevTypeDef = this.activeGenericTypeDefine;
			var prevGenerics = this.activeGenerics;
			this.activeGenericTypeDefine = calleeOwnerTypeDef;
			this.activeGenerics = calleeGenerics;

			this.writeCallFuncName(writer, funcDef);

			this.activeGenericTypeDefine = prevTypeDef;
			this.activeGenerics = prevGenerics;
		}
		else
		{
			this.writeCallFuncName(writer, funcDef);
		}
	}

	// ---

	private void writeCallArguments(StreamWriter writer, Call call, FuncDefine funcDef, TypeName? callGenericContext, DefineContext context)
	{
		// Me argument.
		var meNode = call.node.findMeNode();
		var hasBaseReceiver = call.baseInitOwner is { } owner && !owner.isMemory();
		if (hasBaseReceiver)
		{
			writer.Write("&me->");
			writer.Write(baseName);
		}
		else if (meNode != null)
		{
			this.writeMeArgument(writer, meNode, funcDef);
		}

		// Func arguments.
		if (call.arguments != null)
		{
			if (funcDef.parameters == null) throw new Compiler.Error($"Call's arguments do not match Functions - {call.openToken.toError()}");
			if (funcDef.parameters.Length != call.arguments.Length) throw new Compiler.Error($"Call's arguments do not match Functions - {call.openToken.toError()}");

			for (int i = 0; i < call.arguments.Length; ++i)
			{
				if (i != 0 || meNode != null || hasBaseReceiver) writer.Write(", ");

				var argument = call.arguments[i];
				var parameter = funcDef.parameters[i];
				var paramTypeName = this.resolveActiveTypeName(parameter.getTypeName()?.substituteGenerics(callGenericContext));

				if (paramTypeName!.define == Compiler.cType_Void && !paramTypeName.hasPointerMarks())
				{
					// Special exception for C `Void` parameters WITHOUT `*` marks to map to C macros.
					if (argument.isTypeName())
					{
						this.writeTypeName(writer, argument.getTypeName()!, DefineContext.Generic);
					}
					else
					{
						this.writeNode(writer, argument, DefineContext.Generic);
					}
				}
				else
				{
					var paramTypeDef = paramTypeName.getTypeDefine();
					var paramContext = parameter.isIndirectRef(paramTypeName) ? DefineContext.Parameter : DefineContext.Member;
					if (this.writeWeakConversion(writer, argument, paramTypeName, DefineContext.Function)) continue;
					var paramBracketDepth = paramTypeName.getPointerDepth(paramContext, 0) +
						((parameter.isIndirectRef(paramTypeName) && (paramTypeDef == null || !paramTypeDef.isPointer(paramContext))) ? 1 : 0);

					if (context != DefineContext.Generic &&
						paramTypeDef != null &&
						this.writeUpcastNode(writer, argument, paramTypeDef, paramBracketDepth))
					{
						continue;
					}

					// Otherwise, we write pointer marks, then node like normal.
					var argTypeName = this.resolveActiveTypeName(argument.getTypeName());
					if (argTypeName != null && argument.hasMemoryAddress() && context != DefineContext.Generic)
					{
						var argBracketDepth = this.getResolvedPointerDepth(argument, context);
						this.writePointerMarks(writer, argTypeName, argBracketDepth, paramTypeName!, paramBracketDepth);
					}
					this.writeNode(writer, argument, DefineContext.Function);
				}
			}
		}

		writer.Write(')');
	}

	private void writeMeArgument(StreamWriter writer, Node meNode, FuncDefine funcDefine)
	{
		if (funcDefine.ownDefine is TypeDefine ownerTypeDef)
		{
			var expectedPtrDepth = ownerTypeDef.isPointerWhenPassed() ? 1 : 0;
			if (this.writeUpcastNode(writer, meNode, ownerTypeDef, expectedPtrDepth))
			{
				return;
			}
			if (this.writeWeakConversion(writer, meNode, null, DefineContext.Function)) return;

			var meTypeName = this.resolveActiveTypeName(meNode.getTypeName());
			if (meTypeName != null && meNode.hasMemoryAddress())
			{
				var mePtrDepth = this.getResolvedPointerDepth(meNode, DefineContext.Function);
				this.writePointerMarks(writer, meTypeName, mePtrDepth, meTypeName, expectedPtrDepth);
			}
		}

		this.writeNode(writer, meNode, DefineContext.Function);
	}

	private bool writeUpcastNode(StreamWriter writer, Node expr, TypeDefine targetTypeDef, int targetPointerDepth)
	{
		var exprTypeName = this.resolveActiveTypeName(expr.getTypeName());
		var exprTypeDef = exprTypeName?.getTypeDefine() ?? expr.getTypeDefine();
		if (exprTypeDef == null || exprTypeDef.isNumeric || targetTypeDef.isNumeric) return false;

		var baseDepth = exprTypeDef.getBaseDepth(targetTypeDef);
		if (baseDepth <= 0) return false;

		var isWeak = exprTypeName?.isWeak() == true;
		var exprPointerDepth = isWeak ? 1 : this.getResolvedPointerDepth(expr, DefineContext.Function);
		if (targetPointerDepth > 1) return false;

		if (targetPointerDepth == 1)
		{
			writer.Write('&');
		}

		if (isWeak)
		{
			this.writeWeakPointer(writer, expr, DefineContext.Function);
		}
		else if (exprPointerDepth > 1)
		{
			writer.Write('(');
			for (int i = 1; i < exprPointerDepth; ++i) writer.Write('*');
			this.writeNode(writer, expr, DefineContext.Function);
			writer.Write(')');
		}
		else if (expr is UnaryOperator || expr is BinaryOperator)
		{
			writer.Write('(');
			this.writeNode(writer, expr, DefineContext.Function);
			writer.Write(')');
		}
		else
		{
			this.writeNode(writer, expr, DefineContext.Function);
		}

		const string baseDot = "." + baseName;
		const string basePtr = "->" + baseName;
		writer.Write((exprPointerDepth >= 1) ? basePtr : baseDot);
		for (int d = 1; d < baseDepth; ++d)
		{
			writer.Write(baseDot);
		}

		return true;
	}
}
