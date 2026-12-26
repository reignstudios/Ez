namespace Ez;

internal static class ReturnFlow
{
	[System.Flags]
	internal enum Exit { None = 0, Next = 1, Break = 2 }

	internal static Exit analyze(CodeScope scope)
	{
		var exits = Exit.Next;
		for (int i = 0; i < scope.nodes.Length && (exits & Exit.Next) != 0; i++)
		{
			var next = Exit.Next;
			switch (scope.nodes[i])
			{
				case FatalAction:
				case FailAction:
				case FaultAction:
				case ReturnAction { isYield: false }:
					next = Exit.None;
					break;
				case BreakAction { isContinue: true }:
					next = Exit.None;
					break;
				case BreakAction:
					next = Exit.Break;
					break;
				case FreeScope free:
					next = analyze(free.definition);
					break;
				case IfAction branch:
					next = analyzeBranch(branch.condition, branch.definition);
					bool canSkip = !isAlwaysTrue(branch.condition);
					while (i + 1 < scope.nodes.Length && scope.nodes[i + 1] is ElseAction alternative)
					{
						i++;
						if (!canSkip) continue;
						next |= analyzeBranch(alternative.condition, alternative.definition);
						canSkip = alternative.condition != null && !isAlwaysTrue(alternative.condition);
					}
					if (canSkip) next |= Exit.Next;
					break;
				case MatchAction match:
					// No case may match, unless an `else` takes every other value.
					if (match.elseCase() != null) next = Exit.None;
					foreach (var matchCase in match.cases) next |= analyze(matchCase.definition);
					break;
				case ForAction { iteratorCall: null } loop when loop.condition == null || isAlwaysTrue(loop.condition):
					next = (analyze(loop.definition) & Exit.Break) != 0 ? Exit.Next : Exit.None;
					break;
			}
			exits = (exits & ~Exit.Next) | next;
		}
		return exits;
	}

	private static Exit analyzeBranch(Node? condition, CodeScope body) =>
		condition != null && TakeAction.unwrapParentheses(condition) is Literal { token.kind: Token.Kind.FalseLiteral }
			? Exit.None : analyze(body);

	private static bool isAlwaysTrue(Node? condition) =>
		condition != null && TakeAction.unwrapParentheses(condition) is Literal { token.kind: Token.Kind.TrueLiteral };
}
