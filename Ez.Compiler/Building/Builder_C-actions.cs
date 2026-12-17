namespace Ez;

using System.IO;

public partial class Builder_C
{
	// Function bodies and global initializers are written through the IR (see `Lowering`), so statements and expressions never reach this writer.
	private static Compiler.Error nodeOutsideIr(string kind)
	{
		return new Compiler.Error($"Node '{kind}' reached the C writer instead of the IR.");
	}

	public override void writeCall(StreamWriter writer, Call call, DefineContext context)
	{
		throw nodeOutsideIr("call");
	}

	public override void writeParentheses(StreamWriter writer, Parentheses parentheses, DefineContext context)
	{
		throw nodeOutsideIr("parentheses");
	}

	public override void writeBracket(StreamWriter writer, Bracket bracket)
	{
		throw nodeOutsideIr("bracket");
	}

	public override void writeDotOperator(StreamWriter writer, DotOperator dotOper, DefineContext context)
	{
		throw nodeOutsideIr("dot operator");
	}

	public override void writeUnaryOperator(StreamWriter writer, UnaryOperator uniOper, DefineContext context)
	{
		throw nodeOutsideIr("unary operator");
	}

	public override void writeBinaryOperator(StreamWriter writer, BinaryOperator biOper, DefineContext context)
	{
		throw nodeOutsideIr("binary operator");
	}

	public override void writeCopyAction(StreamWriter writer, CopyAction copyAction, DefineContext context)
	{
		throw nodeOutsideIr("copy");
	}

	public override void writeTakeAction(StreamWriter writer, TakeAction takeAction, DefineContext context)
	{
		throw nodeOutsideIr("take");
	}

	public override void writeIfAction(StreamWriter writer, IfAction ifAction, int tabCount)
	{
		throw nodeOutsideIr("if");
	}

	public override void writeElseAction(StreamWriter writer, ElseAction elseAction, int tabCount)
	{
		throw nodeOutsideIr("else");
	}

	public override void writeMatchAction(StreamWriter writer, MatchAction matchAction, int tabCount)
	{
		throw nodeOutsideIr("match");
	}

	public override void writeForAction(StreamWriter writer, ForAction forAction, int tabCount)
	{
		throw nodeOutsideIr("for");
	}

	public override void writeAllAction(StreamWriter writer, AllAction allAction, int tabCount)
	{
		throw nodeOutsideIr("all");
	}

	public override void writeBreakAction(StreamWriter writer, BreakAction breakAction, int tabCount)
	{
		throw nodeOutsideIr("break");
	}

	public override void writeReturnAction(StreamWriter writer, ReturnAction returnAction, int tabCount)
	{
		throw nodeOutsideIr("return");
	}

	public override void writeFatalAction(StreamWriter writer, FatalAction fatalAction, int tabCount)
	{
		throw nodeOutsideIr("fatal");
	}

	public override void writeFailAction(StreamWriter writer, FailAction failAction, int tabCount)
	{
		throw nodeOutsideIr("fail");
	}

	public override void writeFailHandler(StreamWriter writer, FailHandler failHandler, int tabCount)
	{
		throw nodeOutsideIr("fail handler");
	}

	public override void writeFaultAction(StreamWriter writer, FaultAction faultAction, int tabCount)
	{
		throw nodeOutsideIr("fault");
	}

	public override void writeFaultHandler(StreamWriter writer, FaultHandler faultHandler, int tabCount)
	{
		throw nodeOutsideIr("fault handler");
	}

	public override void writeFreeAction(StreamWriter writer, FreeAction freeAction, int tabCount)
	{
		throw nodeOutsideIr("free");
	}

	public override void writeFreeScope(StreamWriter writer, FreeScope scope, int tabCount)
	{
		throw nodeOutsideIr("free scope");
	}
}
