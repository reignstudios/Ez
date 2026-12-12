namespace Ez;

using System.IO;

public partial class Builder_C
{
	public override void writeCall(StreamWriter writer, Call call, DefineContext context)
	{
		if (call.funcDefine == null) throw new Compiler.Error($"Call has no function definition.");

		var callGenericContext = call.getGenericContextTypeName() is TypeName unboundCallGenericContext ? this.getBoundTypeName(unboundCallGenericContext) : null;
		var allocatesMemory = call.baseInitOwner?.isMemory() == true;
		if (allocatesMemory)
		{
			writer.Write("me = (");
			this.writeTypeStart(writer, call.baseInitOwner!);
			writer.Write("*)");
		}
		this.writeSpecializedFuncName(writer, call.funcDefine, callGenericContext);
		this.writeValueSuffix(writer, call.valueSpecialization);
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
			var calleeGenerics = this.getEmissionBindings(callGenericContext);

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

	private UsedGenerics? getEmissionBindings(TypeName? typeName)
	{
		if (typeName?.genericArgs is not Generic[] arguments) return null;
		if (typeName.usedGenerics != null) return typeName.usedGenerics;
		var owner = typeName.getTypeDefine();
		if (owner?.usedGenerics != null)
		{
			foreach (var specialization in owner.usedGenerics)
			{
				if (specialization.arguments.Length != arguments.Length) continue;
				int i = 0;
				for (; i < arguments.Length; ++i)
				{
					if (!UsedGenerics.argumentsMatch(arguments[i], specialization.arguments[i])) break;
				}
				if (i == arguments.Length) return specialization;
			}
		}

		throw new Compiler.Error($"Missing prepared generic specialization for {typeName.token.toError()}");
	}

	private TypeName getCalleeType(TypeName type, TypeName? context)
	{
		var owner = context?.getTypeDefine();
		if (owner != null && type.dependsOn(owner) && this.getEmissionBindings(context) is UsedGenerics bindings)
			type = bindings.getBoundType(owner, type);
		return this.getBoundTypeName(type);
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

			var wroteArgument = meNode != null || hasBaseReceiver;
			var functionBindings = call.valueSpecialization == null ? null : new UsedGenerics(call.valueSpecialization);
			for (int i = 0; i < call.arguments.Length; ++i)
			{
				if (funcDef.parameters[i].isSpecializationParameter) continue;
				if (wroteArgument) writer.Write(", ");
				wroteArgument = true;

				var argument = call.arguments[i];
				var parameter = funcDef.parameters[i];
				var parameterType = parameter.getTypeName()?.substituteGenerics(funcDef, functionBindings);
				var paramTypeName = parameterType == null ? null : this.getCalleeType(parameterType, callGenericContext);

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
					if (!parameter.isIndirectRef(paramTypeName) && this.writeAsConversion(writer, argument, paramTypeName, DefineContext.Function)) continue;
					var paramBracketDepth = paramTypeName.getPointerDepth(paramContext, 0) +
						((parameter.isIndirectRef(paramTypeName) && (paramTypeDef == null || !paramTypeDef.isPointer(paramContext))) ? 1 : 0);

					if (context != DefineContext.Generic &&
						paramTypeDef != null &&
						this.writeUpcastNode(writer, argument, paramTypeDef, paramBracketDepth))
					{
						continue;
					}

					// Otherwise, we write pointer marks, then node like normal.
					var argTypeName = argument.getTypeName() is TypeName unboundArgTypeName ? this.getBoundTypeName(unboundArgTypeName) : null;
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

			var meTypeName = meNode.getTypeName() is TypeName unboundMeTypeName ? this.getBoundTypeName(unboundMeTypeName) : null;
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
		var exprTypeName = expr.getTypeName() is TypeName unboundExprTypeName ? this.getBoundTypeName(unboundExprTypeName) : null;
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
