namespace Ez;

using System.IO;

public partial class Builder_C
{
	public override void writeReturnAction(StreamWriter writer, ReturnAction returnAction, int tabCount)
	{
		if (this.iteratorExpansion is { } expansion && returnAction.ownDefine == expansion.function)
		{
			if (returnAction.isYield)
			{
				this.writeIteratorYield(writer, expansion, returnAction, tabCount);
			}
			else
			{
				for (var current = this.activeYield;
					current != null && current.expansion.caller == expansion;
					current = current.parent)
				{
					this.writeYieldCleanup(writer, current, tabCount);
				}

				this.writeScopeExitFrees(writer, returnAction.scopeExitFrees, tabCount, returnAction.freeScopeExits);
				writer.Write($"goto ez_iter_{expansion.id}_end");
			}
			
			return;
		}
		
		var returnsValue =
			returnAction.result != null && (
				returnAction.ownDefine?.keyToken.kind != Token.Kind.InitKeyword ||
				returnAction.ownDefine is FuncDefine { isAlias: true } ||
				returnAction.ownDefine.ownDefine is TypeDefine owner &&
					owner.isMemory() &&
					owner != Compiler.ezType_Memory
			);
		
		if (returnAction.scopeExitFrees is { Length: > 0 } || returnAction.freeScopeExits.Count > 0 || this.activeYield != null)
		{
			writer.Write('{');
			
			if (returnsValue && returnAction.ownDefine is FuncDefine funcDef)
			{
				writer.WriteLine();
				writeTabs(writer, tabCount + 1);
				
				var type = this.getBoundTypeName(funcDef.getTypeName()!);
				this.writeTypeName(writer, type, DefineContext.Member);
				if (funcDef.returnDefine?.isIndirectRef(type) == true) writer.Write('*');
				
				writer.Write(" ez_return_value = ");
				this.writeReturnResult(writer, returnAction);
				writer.Write(';');
			}

			for (var current = this.activeYield; current != null; current = current.parent)
			{
				this.writeYieldCleanup(writer, current, tabCount + 1);
			}

			this.writeScopeExitFrees(writer, returnAction.scopeExitFrees, tabCount + 1, returnAction.freeScopeExits);
			writer.WriteLine();

			writeTabs(writer, tabCount + 1);
			writer.WriteLine(returnsValue ? "return ez_return_value;" : "return;");
			
			writeTabs(writer, tabCount);
			writer.Write('}');

			return;
		}
		
		writer.Write("return");

		if (returnsValue)
		{
			writer.Write(' ');
			this.writeReturnResult(writer, returnAction);
		}
	}

	private void writeReturnResult(StreamWriter writer, ReturnAction returnAction)
	{
		if (returnAction.result == null) return;

		if (returnAction.ownDefine is FuncDefine retFuncDef)
		{
			var retTypeName = retFuncDef.getTypeName() is TypeName unboundRetTypeName ? this.getBoundTypeName(unboundRetTypeName) : null;
			var retTypeDef = retTypeName?.getTypeDefine();
			if (retTypeDef != null)
			{
				var retPtrDepth = retTypeName!.getPointerDepth(DefineContext.Member, 0) +
					((retFuncDef.returnDefine != null && retFuncDef.returnDefine.isIndirectRef(retTypeName)) ? 1 : 0);
				if (this.writeUpcastNode(writer, returnAction.result, retTypeDef, retPtrDepth))
				{
					return;
				}

				var resultTypeName = returnAction.result.getTypeName() is TypeName unboundResultTypeName ? this.getBoundTypeName(unboundResultTypeName) : null;
				if (resultTypeName != null && returnAction.result.hasMemoryAddress())
				{
					var resultPtrDepth = this.getResolvedPointerDepth(returnAction.result, DefineContext.Function);
					this.writePointerMarks(writer, resultTypeName, resultPtrDepth, retTypeName, retPtrDepth);
				}
			}
		}

		var targetType = returnAction.ownDefine?.getTypeName() is TypeName unboundType ? this.getBoundTypeName(unboundType) : null;
		if (!this.writeWeakConversion(writer, returnAction.result, targetType, DefineContext.Function) &&
			!this.writeAsConversion(writer, returnAction.result, targetType, DefineContext.Function))
		{
			this.writeNode(writer, returnAction.result, DefineContext.Function);
		}
	}
}
