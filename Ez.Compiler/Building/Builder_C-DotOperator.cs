namespace Ez;

using System.IO;

public partial class Builder_C
{
	public override void writeDotOperator(StreamWriter writer, DotOperator oper, DefineContext context)
	{
		if (oper.memoryLayoutValue == null && oper.memoryLayoutType != null)
		{
			var layout = MemoryLayout.resolve(this.getBoundTypeName(oper.memoryLayoutType));
			writer.Write($"((size_t){(oper.queriesMemorySize() ? layout.size : layout.alignment)})");
			return;
		}
		if (oper.memoryLayoutValue is int value)
		{
			writer.Write($"((size_t){value})");
			return;
		}
		this.writeDotOperator(writer, oper, context, false);
	}

	private void writeDotOperator(StreamWriter writer, DotOperator oper, DefineContext context, bool writeDot)
	{
		if (oper.implicitInitializer != null)
		{
			this.writeCall(writer, oper.implicitInitializer, context);
			if (writeDot) this.writeDotSymbol(writer, oper, context);
			return;
		}

		if (!oper.nodeA.isTypeName())
		{
			if ((oper.nodeA.getTypeName() is TypeName unboundType ? this.getBoundTypeName(unboundType) : null)?.isWeak() == true)
			{
				this.writeWeakPointer(writer, oper.nodeA, context);
				writer.Write("->");
			}
			else if (oper.nodeA is Name nodeAName)
			{
				this.writeName(writer, nodeAName);
				this.writeDotSymbol(writer, nodeAName, context);
			}
			else if (oper.nodeA is Call nodeACall)
			{
				this.writeCall(writer, nodeACall, context);
				this.writeDotSymbol(writer, nodeACall, context);
			}
			else if (oper.nodeA is Bracket nodeABracket)
			{
				this.writeNode(writer, nodeABracket, context);
				this.writeDotSymbol(writer, nodeABracket, context);
			}
			else if (oper.nodeA is Parentheses nodeAParen)
			{
				this.writeParentheses(writer, nodeAParen, context);
				this.writeDotSymbol(writer, nodeAParen, context);
			}
			else if (oper.nodeA is DotOperator nodeADotOper)
			{
				this.writeDotOperator(writer, nodeADotOper, context, true);
			}
			else if (oper.nodeA is CopyAction nodeACopy)
			{
				this.writeCopyAction(writer, nodeACopy, context);
				this.writeDotSymbol(writer, nodeACopy, context);
			}
			else if (oper.nodeA is TakeAction nodeATake)
			{
				this.writeTakeAction(writer, nodeATake, context);
				this.writeDotSymbol(writer, nodeATake, context);
			}
			else
			{
				throw new Compiler.Error($"Failed to write DotOperator - {oper.token.toError()}");
			}
		}

		if (oper.nodeB is Name nodeBName && nodeBName is not TypeName)
		{
			if (!oper.nodeA.isTypeName() &&
				nodeBName.define is VarDefine memberVar &&
				memberVar.isMember() &&
				memberVar.ownDefine is TypeDefine memberOwnerTypeDef)
			{
				var nodeATypeDef = (oper.nodeA.getTypeName() is TypeName unboundType ? this.getBoundTypeName(unboundType) : null)?.getTypeDefine() ?? oper.nodeA.getTypeDefine();
				if (nodeATypeDef != null)
				{
					var baseDepth = nodeATypeDef.getBaseDepth(memberOwnerTypeDef);
					for (int d = 0; d < baseDepth; ++d)
					{
						writer.Write(baseName);
						writer.Write('.');
					}
				}
			}

			this.writeName(writer, nodeBName);
			if (writeDot) this.writeDotSymbol(writer, oper, context);
		}
	}

	private void writeDotSymbol(StreamWriter writer, Node nodeA, DefineContext context)
	{
		var nodeATypeName = nodeA.getTypeName() is TypeName unboundNodeATypeName ? this.getBoundTypeName(unboundNodeATypeName) : null;
		if (nodeATypeName == null) throw new Compiler.Error($"Node A has no TypeName.");

		var nodeAIsPointer = this.getResolvedPointerDepth(nodeA, context) > 0;
		writer.Write(nodeAIsPointer ? "->" : '.');
	}
}
