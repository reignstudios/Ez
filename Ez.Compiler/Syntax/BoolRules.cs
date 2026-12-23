namespace Ez;

// A type marked `@boolean` (`Bool`) is stored like a small integer, but it is not a number:
// it does not convert to or from one, it takes no arithmetic, and a number is not a condition.
internal static class BoolRules
{
	// The type behind `typeName` when it is a plain numeric value (no pointer, optional or weak mark), or null.
	private static TypeDefine? plainScalar(TypeName? typeName)
	{
		if (typeName == null || typeName.hasPointerMarks() || typeName.isWeak() || typeName.hasQuestionMark()) return null;
		var define = typeName.getTypeDefine();
		define = define?.getTypeDefine() ?? define;
		if (define == null || define is GenericDefine || !define.isNumeric) return null;
		return define;
	}

	internal static bool isBoolean(TypeName? typeName)
	{
		return plainScalar(typeName)?.isBoolean == true;
	}

	// True for a plain number: an integer or a decimal, not a boolean.
	internal static bool isNumber(TypeName? typeName)
	{
		var define = plainScalar(typeName);
		return define != null && !define.isBoolean;
	}

	// Two numeric types match one another in a call only when both are numbers or both are booleans.
	internal static bool sameKind(TypeDefine a, TypeDefine b)
	{
		return a.isBoolean == b.isBoolean;
	}

	private static TypeName? typeOf(Node node)
	{
		node = TakeAction.unwrapParentheses(node);
		if (node is Literal literal) return literal.getInferredTypeName();
		return node.getTypeName();
	}

	// Null when `source` may be given to `target`; otherwise why not.
	internal static string? findConversionError(TypeName? target, Node source)
	{
		var sourceType = typeOf(source);
		if (isBoolean(target) && isNumber(sourceType))
			return $"Cannot convert `{sourceType!.token.toText()}` to `{target!.token.toText()}`: a number is not a `Bool`. Compare it, as in `value != 0`";
		if (isNumber(target) && isBoolean(sourceType))
		{
			// A `Bool` is handed to C as the type it is declared to cast to.
			if (AutoCastAttribute.allows(sourceType, target)) return null;
			return $"Cannot convert a `{sourceType!.token.toText()}` to `{target!.token.toText()}`: a `Bool` is not a number. Cast it with `{target.token.toText()}::value`";
		}
		return null;
	}

	internal static void validateConversion(TypeName? target, Node source, Token where)
	{
		if (where.isGenerated() || where.line < 0) return;
		var error = findConversionError(target, source);
		if (error != null) throw new Compiler.Error($"{error}: {where.toError()}");
	}

	// The condition of `if`, `else` and `for`, and an operand of `and`, `or` and `!`.
	internal static void validateCondition(Node? condition, Token where)
	{
		if (condition == null || where.isGenerated() || where.line < 0) return;
		var type = typeOf(condition);
		if (!isNumber(type)) return;
		throw new Compiler.Error($"`{where.toText()}` needs a `Bool`, and this is a number (`{type!.token.toText()}`). Compare it, as in `value != 0`: {where.toError()}");
	}

	internal static void validateOperands(Token token, Node left, Node right)
	{
		if (token.isGenerated() || token.line < 0) return;
		var leftType = typeOf(left);
		var rightType = typeOf(right);
		var leftBool = isBoolean(leftType);
		var rightBool = isBoolean(rightType);
		switch (token.kind)
		{
			case Token.Kind.AndKeyword:
			case Token.Kind.OrKeyword:
				validateCondition(left, token);
				validateCondition(right, token);
				return;

			case Token.Kind.IsEqualOperator:
			case Token.Kind.NotEqualOperator:
			case Token.Kind.BitAndOperator:
			case Token.Kind.BitOrOperator:
				if ((leftBool && isNumber(rightType)) || (rightBool && isNumber(leftType)))
					throw new Compiler.Error($"Cannot use `{token.toText()}` between a `Bool` and a number: {token.toError()}");
				return;

			case Token.Kind.LessThanOperator:
			case Token.Kind.LessThanOrEqualOperator:
			case Token.Kind.GreaterThanOperator:
			case Token.Kind.GreaterThanOrEqualOperator:
			case Token.Kind.PlusOperator:
			case Token.Kind.MinusOperator:
			case Token.Kind.MultiplyOperator:
			case Token.Kind.DivideOperator:
			case Token.Kind.ModuloOperator:
			case Token.Kind.PlusEqualOperator:
			case Token.Kind.MinusEqualOperator:
			case Token.Kind.MultiplyEqualOperator:
			case Token.Kind.DivideEqualOperator:
			case Token.Kind.ModuloEqualOperator:
				// A text chain converts its operands, a `Bool` included.
				if (BinaryOperator.isPlainText(leftType)) return;
				if (leftBool || rightBool)
					throw new Compiler.Error($"`{token.toText()}` is not defined for a `Bool`: {token.toError()}");
				return;
		}
	}
}
