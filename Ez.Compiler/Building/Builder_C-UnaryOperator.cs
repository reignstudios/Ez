namespace Ez;

using System.IO;

public partial class Builder_C
{
	public override void writeUnaryOperator(StreamWriter writer, UnaryOperator uniOper, DefineContext context)
	{
		if (uniOper.funcDefine != null)
		{
			this.writeUnaryOperatorCall(writer, uniOper);
		}
		else
		{
			this.writeToken(writer, uniOper.token);
			if (uniOper.node is UnaryOperator)
			{
				writer.Write('(');
				this.writeNode(writer, uniOper.node, context);
				writer.Write(')');
			}
			else if (uniOper.node is Name uniName && uniName.define is DataDefine uniData && uniData.isIndirectRef())
			{
				writer.Write("(*");
				this.writeNode(writer, uniOper.node, context);
				writer.Write(')');
			}
			else
			{
				this.writeNode(writer, uniOper.node, context);
			}
		}
	}

	private void writeUnaryOperatorCall(StreamWriter writer, UnaryOperator oper)
	{
		if (oper.funcDefine == null) throw new Compiler.Error($"Call operator has no function definition: {oper.token.toError()}");
		//if (oper.funcDefine.parameters != null) throw new Compiler.Error($"Call operator function has parameters: {oper.token.toError()}");

		var meNode = oper.node;

		this.writeSpecializedFuncName(writer, oper.funcDefine, (meNode.getTypeName() is TypeName unboundType ? this.getBoundTypeName(unboundType) : null));
		writer.Write('(');

		// Me argument (operator NodeA).
		this.writeMeArgument(writer, meNode, oper.funcDefine);

		writer.Write(')');
	}
}
