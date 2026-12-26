namespace Ez;

using System;
using System.Collections.Generic;
using System.Globalization;

internal static class RamLayout
{
	// The sizes come from the profile of the target (`Target.layout`), not from the machine the compiler runs on.
	internal static int addressSize => Target.layout("Address", "Size");
	internal static int addressAlignment => Target.layout("Address", "Alignment");
	internal static int intSize => Target.layout("Int", "Size");
	internal static int intAlignment => Target.layout("Int", "Alignment");
	
	internal static void inject(Module module)
	{
		var scope = (CodeScope)module.definition!;
		
		void add(string name, int value)
		{
			var litStr = value.ToString(CultureInfo.InvariantCulture);
			var literal = new IntegerLiteral(Token.IntegerLiteral(litStr));
			scope.addNode(
				new VarDefine(
					module, module, scope,
					Token.DefKeyword, null,
					Token.Name(name), null, null,
					new Assignment(Token.EqualOperator, literal)
				)
			);
		}
		
		void addLayout(string name, int size, int alignment)
		{
			add(name + "Size", size);
			add(name + "Alignment", alignment);
		}
		
		addLayout("addr", addressSize, addressAlignment);
		addLayout("unit", 1, 1);
		addLayout("byte", 1, 1);
		addLayout("short", Target.layout("Short", "Size"), Target.layout("Short", "Alignment"));
		addLayout("int", intSize, intAlignment);
		addLayout("long", Target.layout("Long", "Size"), Target.layout("Long", "Alignment"));
		addLayout("longLong", Target.layout("LongLong", "Size"), Target.layout("LongLong", "Alignment"));
		addLayout("float", Target.layout("Float", "Size"), Target.layout("Float", "Alignment"));
		addLayout("double", Target.layout("Double", "Size"), Target.layout("Double", "Alignment"));
		addLayout("longDouble", Target.layout("LongDouble", "Size"), Target.layout("LongDouble", "Alignment"));
		addLayout("wideChar", Target.layout("WideChar", "Size"), Target.layout("WideChar", "Alignment"));
	}

	internal static int evaluate(Node node, TypeDefine owner)
	{
		try
		{
			node.resolveStatements(owner.ownModule, owner.ownScope, null, null);
			return checked((int)evaluate(node, new HashSet<VarDefine>()));
		}
		catch (Exception error) when (error is OverflowException or DivideByZeroException or FormatException)
		{
			throw new Compiler.Error($"Invalid extern layout expression: {owner.nameToken.toError()}");
		}
	}

	private static long evaluate(Node node, HashSet<VarDefine> active)
	{
		node = TakeAction.unwrapParentheses(node);
		if (node is DotOperator { memoryLayoutValue: int layout }) return layout;
		if (node is DotOperator dot) node = dot.nodeB;
		if (node is IntegerLiteral literal) return (long)literal.value;
		if (node is Name { define: VarDefine variable } && variable.isDef() && variable.assignment != null)
		{
			if (!active.Add(variable))
				throw new Compiler.Error($"Cyclic extern layout constant: {variable.nameToken.toError()}");
			
			try
			{
				variable.assignment.resolveStatements(variable.ownModule, variable.ownScope);
				return evaluate(variable.assignment.node, active);
			}
			finally
			{
				active.Remove(variable);
			}
		}
		
		if (node is UnaryOperator unary && unary.token.kind == Token.Kind.MinusOperator)
			return checked(-evaluate(unary.node, active));
		
		if (node is BinaryOperator binary && binary.funcDefine == null)
		{
			var left = evaluate(binary.nodeA, active);
			var right = evaluate(binary.nodeB, active);
			
			checked
			{
				switch (binary.token.kind)
				{
					case Token.Kind.PlusOperator: return left + right;
					case Token.Kind.MinusOperator: return left - right;
					case Token.Kind.MultiplyOperator: return left * right;
					case Token.Kind.DivideOperator: return left / right;
					case Token.Kind.ModuloOperator: return left % right;
				}
			}
		}
		
		throw new Compiler.Error("Extern layout requires an integer constant expression.");
	}
}
