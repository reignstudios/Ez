using Ez;
using System.Collections.Generic;

public enum MatchKind { None, Integer, Enum, Text }

// One branch of a `match`: the values that select it, and its body.
public class MatchCase
{
	public Node[] values;
	public LocalScope definition;
	public bool isElse; // `else { }`: taken when no other branch is. It has no values and is written last.

	public MatchCase(Node[] values, LocalScope definition)
	{
		this.values = values;
		this.definition = definition;
	}
}

public class MatchAction : KeyAction
{
	public Node value;
	public MatchCase[] cases;

	public MatchAction(
		Module? ownModule,
		KeyDefine? ownDefine,
		CodeScope? ownScope,
		Token keyToken,
		Node value,
		MatchCase[] cases
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		keyToken
	)
	{
		this.value = value;
		this.cases = cases;
		foreach (var matchCase in cases) matchCase.definition.owner = this;
	}

	public override void injectPreResolve(Module? ownModule, CodeScope? ownScope, Node? context)
	{
		foreach (var matchCase in this.cases) matchCase.definition.injectPreResolve(ownModule, ownScope);
	}

	public override void injectPostResolve(Module? ownModule, CodeScope? ownScope, Node? context)
	{
		foreach (var matchCase in this.cases) matchCase.definition.injectPostResolve(ownModule, ownScope);
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		this.value.resolveStructure(ownModule, ownScope, null);
		foreach (var matchCase in this.cases)
		{
			foreach (var caseValue in matchCase.values) caseValue.resolveStructure(ownModule, ownScope, null);
			matchCase.definition.resolveStructure(ownModule, ownScope);
		}
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		this.value.resolveStatements(ownModule, ownScope, null, caller);
		foreach (var matchCase in this.cases)
		{
			foreach (var caseValue in matchCase.values) caseValue.resolveStatements(ownModule, ownScope, null, caller);
		}

		this.validate();

		foreach (var matchCase in this.cases) matchCase.definition.resolveStatements(ownModule, ownScope);
	}

	// ---

	private static TypeDefine? actualTypeDefine(TypeName? typeName)
	{
		var typeDefine = typeName?.getTypeDefine();
		if (typeDefine == null) return null;
		return typeDefine.getTypeDefine() ?? typeDefine;
	}

	// How a value of this type is matched, or `None` when it cannot be.
	internal static MatchKind kindOf(TypeName? typeName)
	{
		if (typeName == null || typeName.hasPointerMarks() || typeName.isWeak() || typeName.hasQuestionMark()) return MatchKind.None;

		var typeDefine = actualTypeDefine(typeName);
		if (typeDefine == null) return MatchKind.None;
		if (typeDefine == Compiler.ezType_Text) return MatchKind.Text;
		if (typeDefine.isFlags()) return MatchKind.None; // A set of values, not one of them.
		if (typeDefine.isEnum()) return MatchKind.Enum;
		if (typeDefine.hasAttribute<IntegerAttribute>()) return MatchKind.Integer;
		return MatchKind.None;
	}

	private static EnumValueDefine? enumValueOf(Node node)
	{
		node = TakeAction.unwrapParentheses(node);
		if (node is TypeName) return null;
		if (node is Name name) return name.define as EnumValueDefine;
		if (node is DotOperator dot && dot.nodeA.isTypeName()) return enumValueOf(dot.nodeB);
		return null;
	}

	private static bool isCaseValue(Node node)
	{
		node = TakeAction.unwrapParentheses(node);
		if (enumValueOf(node) != null) return true;
		if (node is Name { define: VarDefine constant } and not TypeName && constant.isDef()) return true;
		return node.isCompileTimeValue();
	}

	// True when both cases are known to select the same value.
	private static bool isSameCase(Node a, Node b)
	{
		a = TakeAction.unwrapParentheses(a);
		b = TakeAction.unwrapParentheses(b);

		if (a is IntegerLiteral integerA && b is IntegerLiteral integerB) return integerA.value == integerB.value;
		if (a is TextLiteral textA && b is TextLiteral textB) return textA.token.toText() == textB.token.toText();

		var enumA = enumValueOf(a);
		return enumA != null && enumA == enumValueOf(b);
	}

	// The `else` branch, which is taken when no other is.
	internal MatchCase? elseCase()
	{
		if (this.cases.Length == 0) return null;
		var last = this.cases[this.cases.Length - 1];
		return last.isElse ? last : null;
	}

	private void validate()
	{
		var typeName = this.value.getTypeName();
		var typeDefine = actualTypeDefine(typeName);
		if (typeDefine is GenericDefine) return; // Known only once specialized.

		var kind = kindOf(typeName);
		if (kind == MatchKind.None && Flags.typeOf(typeName) is TypeDefine flagsType)
			throw new Compiler.Error($"`match` takes one value, and a `{flagsType.nameToken.toText()}` is a set of them. Ask for each with `has`: {this.keyToken.toError()}" + Compiler.guide("flags"));
		if (kind == MatchKind.None)
			throw new Compiler.Error($"`match` requires an integer, `enum` or `Text` value: {this.keyToken.toError()}" + Compiler.guide("match"));

		var seen = new List<Node>();
		for (var index = 0; index < this.cases.Length; ++index)
		{
			if (this.cases[index].isElse && index + 1 != this.cases.Length)
				throw new Compiler.Error($"`else` is the last branch of a `match`, and one comes after it: {this.cases[index + 1].definition.openToken.toError()}" + Compiler.guide("match"));
		}
		foreach (var matchCase in this.cases)
		{
			foreach (var caseValue in matchCase.values)
			{
				var token = matchCase.definition.openToken;
				if (TakeAction.unwrapParentheses(caseValue) is BinaryOperator { isFormattedText: true } formatted)
					throw new Compiler.Error($"A `match` case must be a compile-time value, and a text literal with backticks around a value is built when it runs; write it as `r\"...\"` or `p\"...\"`: {formatted.token.toError()}" + Compiler.guide("match"));
				if (!isCaseValue(caseValue))
					throw new Compiler.Error($"A `match` case must be a compile-time value: {token.toError()}" + Compiler.guide("match"));

				var caseTypeName = caseValue.getTypeName();
				var isSameType = kindOf(caseTypeName) == kind;
				if (kind == MatchKind.Enum && actualTypeDefine(caseTypeName) != typeDefine) isSameType = false;
				if (kind == MatchKind.Text && TakeAction.unwrapParentheses(caseValue) is not TextLiteral) isSameType = false;
				if (!isSameType)
					throw new Compiler.Error($"A `match` case must have the type of the matched value, `{typeName!.token.toText()}`: {token.toError()}" + Compiler.guide("match"));

				if (kind == MatchKind.Integer && IntegerLiteral.overflowsInteger(caseValue, typeName))
					throw new Compiler.Error($"A `match` case is outside the range of `{typeName!.token.toText()}`: {token.toError()}" + Compiler.guide("match"));

				foreach (var earlier in seen)
				{
					if (isSameCase(earlier, caseValue))
						throw new Compiler.Error($"Duplicate `match` case: {token.toError()}" + Compiler.guide("match"));
				}
				seen.Add(caseValue);
			}
		}
	}
}
