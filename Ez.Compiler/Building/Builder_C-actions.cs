namespace Ez;

using System.IO;

public partial class Builder_C
{
	// Function bodies are written through the IR (see `Lowering`), so statements never reach this writer.
	private static Compiler.Error statementOutsideBody(string kind)
	{
		return new Compiler.Error($"Statement '{kind}' reached the C writer outside a lowered function body.");
	}

	public override void writeIfAction(StreamWriter writer, IfAction ifAction, int tabCount)
	{
		throw statementOutsideBody("if");
	}

	public override void writeElseAction(StreamWriter writer, ElseAction elseAction, int tabCount)
	{
		throw statementOutsideBody("else");
	}

	public override void writeForAction(StreamWriter writer, ForAction forAction, int tabCount)
	{
		throw statementOutsideBody("for");
	}

	public override void writeAllAction(StreamWriter writer, AllAction allAction, int tabCount)
	{
		throw statementOutsideBody("all");
	}

	public override void writeBreakAction(StreamWriter writer, BreakAction breakAction, int tabCount)
	{
		throw statementOutsideBody("break");
	}

	public override void writeReturnAction(StreamWriter writer, ReturnAction returnAction, int tabCount)
	{
		throw statementOutsideBody("return");
	}

	public override void writeFreeAction(StreamWriter writer, FreeAction freeAction, int tabCount)
	{
		throw statementOutsideBody("free");
	}

	public override void writeFreeScope(StreamWriter writer, FreeScope scope, int tabCount)
	{
		throw statementOutsideBody("free scope");
	}
}
