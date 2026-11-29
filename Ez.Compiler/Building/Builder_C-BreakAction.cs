namespace Ez;

using System.IO;

public partial class Builder_C
{
	public override void writeBreakAction(StreamWriter writer, BreakAction breakAction, int tabCount)
	{
		if (breakAction.scopeExitFrees is { Length: > 0 } || breakAction.freeScopeExits.Count > 0)
		{
			this.writeScopeExitFrees(writer, breakAction.scopeExitFrees, tabCount, breakAction.freeScopeExits);
			writer.WriteLine();
			writeTabs(writer, tabCount);
		}

		if (breakAction.iteratorTarget != null)
		{
			for (var current = this.activeYield; current != null; current = current.parent)
			{
				this.writeYieldCleanup(writer, current, tabCount);
				if (current.expansion.loop == breakAction.iteratorTarget)
				{
					writer.Write($"goto ez_iter_{current.expansion.id}_end");
					return;
				}
			}
			throw new Compiler.Error("Missing expansion for iterator break.");
		}

		writer.Write("break");
	}
}