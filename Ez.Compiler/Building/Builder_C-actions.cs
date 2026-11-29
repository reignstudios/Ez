namespace Ez;

using System.IO;

public partial class Builder_C
{
	public override void writeIfAction(StreamWriter writer, IfAction ifAction, int tabCount)
	{
		writer.Write("if ");

		if (ifAction.condition != null)
		{
			writer.Write('(');
			this.writeNode(writer, ifAction.condition, DefineContext.Function);
			writer.Write(')');
		}

		this.writeScope(writer, ifAction.definition, DefineContext.Function, tabCount);
	}

	public override void writeElseAction(StreamWriter writer, ElseAction elseAction, int tabCount)
	{
		writer.Write("else ");

		if (elseAction.condition != null)
		{
			writer.Write("if (");
			this.writeNode(writer, elseAction.condition, DefineContext.Function);
			writer.Write(')');
		}

		this.writeScope(writer, elseAction.definition, DefineContext.Function, tabCount);
	}

	public override void writeForAction(StreamWriter writer, ForAction forAction, int tabCount)
	{
		if (forAction.iteratorCall != null)
		{
			this.writeIteratorLoop(writer, forAction, tabCount);
			return;
		}

		writer.Write("while (");
		if (forAction.condition == null) { writer.Write('1'); }
		else { this.writeNode(writer, forAction.condition, DefineContext.Function); }
		writer.Write(')');

		this.writeScope(writer, forAction.definition, DefineContext.Function, tabCount);
	}

	public override void writeAllAction(StreamWriter writer, AllAction allAction, int tabCount)
	{
		this.writeComment(writer, "all", 0);
		//writer.Write("while (0)"); // TODO

		//foreach (var param in allAction.parameters)
		//{
		//	this.writeParameter(writer, param);
		//}

		this.writeScope(writer, allAction.definition, DefineContext.Function, tabCount);
	}
}