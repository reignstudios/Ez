namespace Ez;

using System;
using System.Text;
using System.Globalization;
using System.Security.Cryptography;
using System.Collections.Concurrent;

// The canonical value is used for identity; the suffix is only for emission.
internal sealed record SpecializationValue(Token.Kind kind, string canonical)
{
	private static readonly ConcurrentDictionary<string, string> textSuffixes = new();

	internal static SpecializationValue? tryCreate(Node node)
	{
		node = TakeAction.unwrapParentheses(node);
		var negative = false;
		if (node is UnaryOperator unary && unary.token.kind == Token.Kind.MinusOperator)
		{
			negative = true;
			node = TakeAction.unwrapParentheses(unary.node);
		}
		
		if (node is not Literal literal) return null;
		
		var kind = literal.token.kind;
		var text = literal.token.toText();
		var culture = CultureInfo.InvariantCulture;
		
		switch (kind)
		{
			case Token.Kind.IntLiteral:
			case Token.Kind.IntegerLiteral:
				if (!long.TryParse(text, NumberStyles.None, culture, out var integer)) return null;
				return new SpecializationValue(kind, (negative ? -integer : integer).ToString(culture));
			
			case Token.Kind.NumLiteral:
			case Token.Kind.NumberLiteral:
				if (!double.TryParse(text, NumberStyles.AllowDecimalPoint, culture, out var number) || !double.IsFinite(number)) return null;
				if (negative) number = -number;
				return new SpecializationValue(kind, number.ToString("R", culture));
			
			case Token.Kind.TrueLiteral:
			case Token.Kind.FalseLiteral:
			case Token.Kind.TextLiteral:
			case Token.Kind.CharLiteral:
				return negative ? null : new SpecializationValue(kind, text);
			
			default:
				return null;
		}
	}

	internal string getSuffix()
	{
		switch (this.kind)
		{
			case Token.Kind.TextLiteral:
			case Token.Kind.CharLiteral:
				var prefix = this.kind == Token.Kind.TextLiteral ? "t" : "c";
				var contents = this.canonical[1..^1];
				var hash = SHA256.HashData(Encoding.UTF8.GetBytes(contents));
				var suffixKey = prefix + Convert.ToHexStringLower(hash.AsSpan(0, 8));
				if (textSuffixes.GetOrAdd(suffixKey, contents) != contents)
					throw new Compiler.Error($"Text specialization hash collision: {suffixKey}");
				return suffixKey;
			
			case Token.Kind.TrueLiteral: return "true";
			case Token.Kind.FalseLiteral: return "false";
			
			default:
				var suffix = this.canonical.Replace('.', 'p').Replace('-', 'm').Replace('+', 'p');
				if (this.kind is Token.Kind.NumLiteral or Token.Kind.NumberLiteral && !suffix.Contains('p') && !suffix.Contains('E')) suffix += "p0";
				return suffix;
		}
	}
}
