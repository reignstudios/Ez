namespace Ez;

using System.Globalization;
using System.Numerics;

public class Literal : Node
{
	public Token token;
	public int? memSize => this.getTypeDefine()?.externLayout?.size;
	public int? memAlignment => this.getTypeDefine()?.externLayout?.alignment;

	internal static Literal create(Token token)
	{
		switch (token.kind)
		{
			case Token.Kind.Int8:
			case Token.Kind.UInt8:
			case Token.Kind.Int16:
			case Token.Kind.UInt16:
			case Token.Kind.Int32:
			case Token.Kind.UInt32:
			case Token.Kind.Int64:
			case Token.Kind.UInt64: return new IntegerLiteral(token);
			case Token.Kind.Num32:
			case Token.Kind.Num64: return new DecimalLiteral(token);
			case Token.Kind.TrueLiteral:
			case Token.Kind.FalseLiteral: return new BooleanLiteral(token);
			case Token.Kind.TextLiteral: return new TextLiteral(token);
			default: return new Literal(token);
		}
	}

	public Literal(Token token) : base()
	{
		this.token = token;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context) { }
	public override bool isCompileTimeValue() { return true; }
	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller) { }

	public override TypeName? getTypeName()
	{
		return this.getTypeDefine()?.getTypeName();
	}

	internal TypeName? getDefaultTypeName()
	{
		if (this is IntegerLiteral integer)
		{
			if (integer.value >= int.MinValue && integer.value <= int.MaxValue) return Compiler.ezType_Int?.getTypeName();
			if (integer.value <= long.MaxValue) return Compiler.ezType_Integer?.getTypeName();
		}
		if (this is DecimalLiteral number && System.Math.Abs(number.value) <= float.MaxValue)
			return Compiler.ezType_Num?.getTypeName();
		return this.getTypeName();
	}

	public override TypeDefine? getTypeDefine()
	{
		switch (this.token.kind)
		{
			case Token.Kind.NoneLiteral: return Compiler.cType_Void;

			case Token.Kind.TrueLiteral:
			case Token.Kind.FalseLiteral: return Compiler.ezType_Bool;

			case Token.Kind.Int8: return Compiler.cModule?.findModule("Ints")?.findTypeDefine("Int8");
			case Token.Kind.UInt8: return Compiler.cModule?.findModule("Ints")?.findTypeDefine("UInt8");
			case Token.Kind.Int16: return Compiler.cModule?.findModule("Ints")?.findTypeDefine("Int16");
			case Token.Kind.UInt16: return Compiler.cModule?.findModule("Ints")?.findTypeDefine("UInt16");
			case Token.Kind.Int32: return Compiler.cModule?.findModule("Ints")?.findTypeDefine("Int32");
			case Token.Kind.UInt32: return Compiler.cModule?.findModule("Ints")?.findTypeDefine("UInt32");
			case Token.Kind.Int64: return Compiler.cModule?.findModule("Ints")?.findTypeDefine("Int64");
			case Token.Kind.UInt64: return Compiler.cModule?.findModule("Ints")?.findTypeDefine("UInt64");
			case Token.Kind.Num32: return Compiler.ezType_Num;
			case Token.Kind.Num64: return Compiler.ezType_Number;

			case Token.Kind.CharLiteral: return Compiler.ezType_Char;
			case Token.Kind.TextLiteral: return Compiler.ezType_Text;

			default: throw new Compiler.Error($"Failed to get Literal type: {this.token.toError()} - {this.token.kind.ToString()}");
		}
	}

	public override int getPointerDepth(DefineContext context, int depth)
	{
		switch (this.token.kind)
		{
			case Token.Kind.NoneLiteral:
				return depth + 1; // Increment as `nil` is a pointer.

			default:
				var typeDef = this.getTypeDefine();
				if (typeDef == null) return depth;
				return typeDef.isPointer(context) ? depth + 1 : depth;
		}
	}
}

public sealed class IntegerLiteral : Literal
{
	public readonly BigInteger value;

	internal static bool overflowsInteger(Node expression, TypeName? target)
	{
		if (target == null || target.hasDecorations()) return false;
		var integer = target.getTypeDefine()?.getTypeDefine()?.getAttribute<IntegerAttribute>();
		
		if (integer == null) return false;
		
		if (TakeAction.unwrapParentheses(expression) is not IntegerLiteral literal)
		{
			var source = expression.getTypeName();
			if (source == null || source.hasDecorations()) return false;
			
			var sourceInteger = source.getTypeDefine()?.getTypeDefine()?.getAttribute<IntegerAttribute>();
			if (sourceInteger == null || sourceInteger == integer) return false;
			if (sourceInteger.signed && !integer.signed) return true;
			
			var sourceSize = MemoryLayout.resolve(source).size;
			var targetSize = MemoryLayout.resolve(target).size;
			return sourceSize > targetSize || (sourceSize == targetSize && sourceInteger.signed != integer.signed);
		}
		
		var bits = checked(MemoryLayout.resolve(target).size * 8);
		var limit = BigInteger.One << (bits - (integer.signed ? 1 : 0));
		return
			literal.value >= limit ||
			literal.value < (integer.signed ? -limit : BigInteger.Zero);
	}

	public IntegerLiteral(Token token) : this(token, BigInteger.Parse(token.toText(), CultureInfo.InvariantCulture)) { }

	private IntegerLiteral(Token token, BigInteger value) : base(token)
	{
		this.value = value;
	}

	internal IntegerLiteral negate(Token sign)
	{
		var value = -this.value;
		if (value < long.MinValue) throw new Compiler.Error($"Integer literal is outside the supported range: {sign.toError()}");
		
		var token = this.token;
		token.index = sign.index;
		token.kind = classify(value);
		
		return new IntegerLiteral(token, value);
	}

	internal static Token.Kind classify(BigInteger value)
	{
		if (value >= sbyte.MinValue && value <= sbyte.MaxValue) return Token.Kind.Int8;
		if (value >= 0 && value <= byte.MaxValue) return Token.Kind.UInt8;
		if (value >= short.MinValue && value <= short.MaxValue) return Token.Kind.Int16;
		if (value >= 0 && value <= ushort.MaxValue) return Token.Kind.UInt16;
		if (value >= int.MinValue && value <= int.MaxValue) return Token.Kind.Int32;
		if (value >= 0 && value <= uint.MaxValue) return Token.Kind.UInt32;
		if (value <= long.MaxValue) return Token.Kind.Int64;
		return Token.Kind.UInt64;
	}
}

public sealed class DecimalLiteral(Token token) : Literal(token)
{
	public readonly double value = double.Parse(token.toText(), CultureInfo.InvariantCulture);

	internal bool fitsNum() => float.IsFinite(float.Parse(this.token.toText(), CultureInfo.InvariantCulture));

	internal static bool overflowsNum(Node expression, TypeName? target)
	{
		if (target == null || target.hasDecorations() ||
			target.getTypeDefine()?.getTypeDefine() is not TypeDefine type || type != Compiler.ezType_Num?.getTypeDefine()) return false;
		
		var operand = TakeAction.unwrapParentheses(expression);
		if (operand is UnaryOperator unary && unary.token.kind == Token.Kind.MinusOperator)
			operand = TakeAction.unwrapParentheses(unary.node);
		
		return operand is DecimalLiteral literal && !literal.fitsNum();
	}

	internal static void validateConversion(Node expression, TypeName? target, Token token)
	{
		if (IntegerLiteral.overflowsInteger(expression, target))
			throw new Compiler.Error($"Implicit integer conversion to `{target!.token.toText()}` can lose data; use `as` for an explicit conversion: {token.toError()}");
		
		if (overflowsNum(expression, target))
			throw new Compiler.Error($"Decimal literal rounds outside the finite range of `Num`: {token.toError()}");
		
		if (losesDecimalPrecision(expression, target))
			throw new Compiler.Error($"Implicit numeric conversion to `{target!.token.toText()}` can lose data; use `as` for an explicit conversion: {token.toError()}");
	}

	internal static bool losesDecimalPrecision(Node expression, TypeName? target)
	{
		var source = expression.getTypeName();
		if (source == null || target == null || source.hasDecorations() || target.hasDecorations()) return false;
		
		var from = source.getTypeDefine()?.getTypeDefine();
		var to = target.getTypeDefine()?.getTypeDefine();
		if (from == null || to == null || from == to) return false;
		
		var fromDecimal = from.hasAttribute<DecimalAttribute>();
		var toDecimal = to.hasAttribute<DecimalAttribute>();
		if (fromDecimal && !toDecimal) return to.hasAttribute<IntegerAttribute>();
		if (!toDecimal) return false;
		
		var operand = TakeAction.unwrapParentheses(expression);
		if (operand is UnaryOperator unary && unary.token.kind == Token.Kind.MinusOperator)
			operand = TakeAction.unwrapParentheses(unary.node);
		if (operand is DecimalLiteral) return false;
		
		var targetSize = MemoryLayout.resolve(target).size;
		if (fromDecimal) return MemoryLayout.resolve(source).size > targetSize;
		
		var integer = from.getAttribute<IntegerAttribute>();
		if (integer == null) return false;
		
		if (operand is IntegerLiteral literal)
		{
			var value = (double)literal.value;
			if (targetSize == 4) value = (float)value;
			return new BigInteger(value) != literal.value;
		}
		
		var integerPrecision = MemoryLayout.resolve(source).size * 8 - (integer.signed ? 1 : 0);
		return integerPrecision > (targetSize == 4 ? 24 : 53);
	}
}

public sealed class BooleanLiteral(Token token) : Literal(token)
{
	public readonly bool value = token.kind == Token.Kind.TrueLiteral;
}

public sealed class TextLiteral(Token token) : Literal(token) { }
