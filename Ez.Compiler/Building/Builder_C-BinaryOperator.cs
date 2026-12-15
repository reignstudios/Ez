namespace Ez;

using System.IO;

public partial class Builder_C
{
	private bool writeAsConversion(StreamWriter writer, Node node, TypeName? target, DefineContext context, bool explicitCast = false)
	{
		var source = node.getTypeName();
		if (source != null) source = this.getBoundTypeName(source);
		
		var allowed = AsAttribute.allows(source, target);
		if (!explicitCast && target != null &&
			!target.hasDecorations() &&
			target.getTypeDefine()?.getTypeDefine() is TypeDefine numericTarget &&
			numericTarget == Compiler.ezType_Num32?.getTypeDefine())
		{
			var negative = false;
			var operand = TakeAction.unwrapParentheses(node);
			if (operand is UnaryOperator unary && unary.token.kind == Token.Kind.MinusOperator)
			{
				negative = true;
				operand = TakeAction.unwrapParentheses(unary.node);
			}
			
			if (operand is DecimalLiteral number)
			{
				if (!number.fitsNum())
					throw new Compiler.Error($"Decimal literal rounds outside the finite range of `Num`: {number.token.toError()}");
				
				if (negative) writer.Write("(-");
				this.writeToken(writer, number.token);
				writer.Write('f');
				if (negative) writer.Write(')');
				
				return true;
			}
		}
		
		if (target == null || (!explicitCast && !allowed)) return false;

		var sourceDefine = source?.getTypeDefine();
		var targetDefine = target.getTypeDefine();
		var aggregate = allowed && sourceDefine?.isStruct() == true && targetDefine?.isStruct() == true &&
			!sourceDefine.hasAttribute<ExternAttribute>() && !targetDefine.hasAttribute<ExternAttribute>() &&
			!target.hasPointerMarks();
		
		if (aggregate)
		{
			var sourceLayout = MemoryLayout.resolve(source!);
			var targetLayout = MemoryLayout.resolve(target);
			if (sourceLayout.size != targetLayout.size ||
				sourceLayout.alignment != targetLayout.alignment)
				throw new Compiler.Error($"Aggregate `@as` requires equal size and alignment: {target.token.toError()}");
			
			writer.Write("((union { ");
			this.writeTypeName(writer, source!, DefineContext.Generic);
			writer.Write(" source; ");
			this.writeTypeName(writer, target, DefineContext.Generic);
			writer.Write(" target; }){ .source = ");
			this.writeNode(writer, node, context);
			writer.Write(" }).target");
			
			return true;
		}

		writer.Write("((");
		this.writeTypeName(writer, target, DefineContext.Function);
		writer.Write(")(");
		this.writeNode(writer, node, context);
		writer.Write("))");
		
		return true;
	}

	public override void writeBinaryOperator(StreamWriter writer, BinaryOperator oper, DefineContext context)
	{
		if (oper.token.kind == Token.Kind.AsKeyword)
		{
			this.writeAsConversion(writer, oper.nodeA, this.getBoundTypeName(oper.nodeB.getTypeName()!), context, true);
			return;
		}
		
		var leftType = oper.nodeA.getTypeName() is TypeName unboundLeftType ? this.getBoundTypeName(unboundLeftType) : null;
		var rightType = oper.nodeB.getTypeName() is TypeName unboundRightType ? this.getBoundTypeName(unboundRightType) : null;
		if (oper.token.kind == Token.Kind.EqualOperator && (leftType?.isWeak() == true || rightType?.isWeak() == true))
		{
			this.writeNode(writer, oper.nodeA, context);
			writer.Write(" = ");
			this.writeWeakConversion(writer, oper.nodeB, leftType, context);
			return;
		}
		
		if (oper.token.kind is Token.Kind.IsEqualOperator or Token.Kind.NotEqualOperator &&
			(leftType?.isWeak() == true || rightType?.isWeak() == true))
		{
			var leftNil = isNil(oper.nodeA);
			var rightNil = isNil(oper.nodeB);
			var nilComparison = leftNil || rightNil;
			writer.Write('(');
			if ((oper.token.kind == Token.Kind.IsEqualOperator) == nilComparison) writer.Write('!');
			if (nilComparison)
			{
				writer.Write(EzWeak_isValidCall);
				writer.Write('(');
				this.writeNode(writer, leftNil ? oper.nodeB : oper.nodeA, context);
			}
			else
			{
				writer.Write(EzWeak_isEqualCall);
				writer.Write('(');
				var weakType = leftType?.isWeak() == true ? leftType : rightType;
				this.writeWeakConversion(writer, oper.nodeA, weakType, context);
				writer.Write(", ");
				this.writeWeakConversion(writer, oper.nodeB, weakType, context);
			}
			writer.Write("))");
			return;
		}
		
		if (oper.funcDefine != null)
		{
			if (oper.token.kind is Token.Kind.PlusEqualOperator or Token.Kind.MinusEqualOperator or
				Token.Kind.MultiplyEqualOperator or Token.Kind.DivideEqualOperator)
			{
				this.writeNode(writer, oper.nodeA, context);
				writer.Write(" = ");
			}
			this.writeBinaryOperatorCall(writer, oper, context);
		}
		else
		{
			var isEqualOp = oper.token.kind == Token.Kind.EqualOperator;
			var isCompareOp = oper.token.kind == Token.Kind.IsEqualOperator || oper.token.kind == Token.Kind.NotEqualOperator;
			var isNilComparison = isCompareOp &&
				((oper.nodeA is Literal litA && litA.token.kind == Token.Kind.NoneLiteral) ||
				 (oper.nodeB is Literal litB && litB.token.kind == Token.Kind.NoneLiteral));

			var nodeAIsIndirectRef = !isNilComparison && (oper.nodeA is Name nameA && nameA.define is DataDefine dataA && dataA.isIndirectRef());
			var nodeBIsIndirectRef = !isNilComparison && (oper.nodeB is Name nameB && nameB.define is DataDefine dataB && dataB.isIndirectRef());

			var nodeATypeName = leftType;
			var nodeBTypeName = rightType;
			var nodeATypeDef = nodeATypeName?.getTypeDefine();
			var nodeBTypeDef = nodeBTypeName?.getTypeDefine();
			var nodeAPointerDepth = this.getResolvedPointerDepth(oper.nodeA, context) - (nodeAIsIndirectRef ? 1 : 0);
			var nodeBPointerDepth = this.getResolvedPointerDepth(oper.nodeB, context) - (nodeBIsIndirectRef ? 1 : 0);
			var isRawPointerComparison = isCompareOp &&
				((nodeATypeName?.hasPointerMarks() == true && (nodeBTypeName?.hasPointerMarks() == true || isNil(oper.nodeB))) ||
				 (nodeBTypeName?.hasPointerMarks() == true && isNil(oper.nodeA))) &&
				TakeAction.unwrapParentheses(oper.nodeA) is not Bracket && TakeAction.unwrapParentheses(oper.nodeB) is not Bracket;

			if (isRawPointerComparison || !isCompareOp || nodeBTypeDef == null || context == DefineContext.Generic || !this.writeUpcastNode(writer, oper.nodeA, nodeBTypeDef, nodeBPointerDepth))
			{
				if (!isRawPointerComparison && nodeATypeName != null && oper.nodeA.hasMemoryAddress())
				{
					this.writePointerMarks(writer, nodeATypeName!, nodeAPointerDepth, nodeBTypeName!, nodeBPointerDepth, !isEqualOp);
				}
				if (nodeAIsIndirectRef) writer.Write('*');
				this.writeOperand(writer, oper.nodeA, context);
			}

			writer.Write(' ');
			switch (oper.token.kind)
			{
				case Token.Kind.AndKeyword: writer.Write("&&"); break;
				case Token.Kind.OrKeyword: writer.Write("||"); break;

				default:
					this.writeToken(writer, oper.token);
					break;
			}
			writer.Write(' ');

			if (isEqualOp && this.writeAsConversion(writer, oper.nodeB, leftType, context)) return;
			if (isRawPointerComparison || (!isEqualOp && !isCompareOp) || nodeATypeDef == null || context == DefineContext.Generic || !this.writeUpcastNode(writer, oper.nodeB, nodeATypeDef, nodeAPointerDepth))
			{
				if (!isRawPointerComparison && nodeBTypeName != null && oper.nodeB.hasMemoryAddress() && context != DefineContext.Generic)
				{
					this.writePointerMarks(writer, nodeBTypeName, nodeBPointerDepth, nodeATypeName!, nodeAPointerDepth, !isEqualOp);
				}
				if (nodeBIsIndirectRef) writer.Write('*');
				this.writeOperand(writer, oper.nodeB, context);
			}

		}
	}

	// Ez and C rank some operators differently, so nested built-in operators keep their Ez grouping explicitly.
	private void writeOperand(StreamWriter writer, Node operand, DefineContext context)
	{
		var nested = operand is BinaryOperator binary && binary.funcDefine == null && binary.token.kind != Token.Kind.AsKeyword;
		if (nested) writer.Write('(');
		this.writeNode(writer, operand, context);
		if (nested) writer.Write(')');
	}

	private void writeBinaryOperatorCall(StreamWriter writer, BinaryOperator oper, DefineContext context)
	{
		if (oper.funcDefine == null) throw new Compiler.Error($"Call operator has no function definition: {oper.token.toError()}");
		if (oper.funcDefine.parameters == null) throw new Compiler.Error($"Call operator function has not parameters: {oper.token.toError()}");
		if (oper.funcDefine.parameters.Length != 1) throw new Compiler.Error($"Call operator function incorrect parameters: {oper.token.toError()}");

		var meNode = oper.nodeA;

		var receiverType = meNode.getTypeName() is TypeName unboundReceiverType ? this.getBoundTypeName(unboundReceiverType) : null;
		this.writeSpecializedFuncName(writer, oper.funcDefine, receiverType);
		writer.Write('(');

		// Me argument (operator NodeA).
		this.writeMeArgument(writer, meNode, oper.funcDefine);

		writer.Write(", ");

		// Func argument (operator NodeB).
		var argument = oper.nodeB;
		var parameter = oper.funcDefine.parameters[0];
		var paramTypeName = parameter.getTypeName() is TypeName parameterType ? this.getCalleeType(parameterType, receiverType) : null;
		var paramTypeDef = paramTypeName?.getTypeDefine();
		var paramContext = parameter.isIndirectRef(paramTypeName) ? DefineContext.Parameter : DefineContext.Member;
		var paramBracketDepth = parameter.getPointerDepth(paramContext, 0);

		if (context != DefineContext.Generic &&
			paramTypeDef != null &&
			this.writeUpcastNode(writer, argument, paramTypeDef, paramBracketDepth))
		{
			writer.Write(')');
			return;
		}

		var argTypeName = argument.getTypeName() is TypeName unboundArgTypeName ? this.getBoundTypeName(unboundArgTypeName) : null;
		if (argTypeName != null && argument.hasMemoryAddress() && context != DefineContext.Generic)
		{
			var argBracketDepth = this.getResolvedPointerDepth(argument, context);
			this.writePointerMarks(writer, argTypeName, argBracketDepth, paramTypeName!, paramBracketDepth);
		}
		this.writeNode(writer, argument, DefineContext.Function);

		writer.Write(')');
	}
}
