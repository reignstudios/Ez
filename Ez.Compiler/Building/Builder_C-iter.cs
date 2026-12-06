namespace Ez;

using System.IO;

public partial class Builder_C
{
	private sealed record IteratorExpansion(
		int id,
		FuncDefine function,
		ForAction loop,
		IteratorExpansion? caller,
		TypeDefine? callerType,
		UsedGenerics? callerGenerics,
		bool callerInitializer
	);

	private sealed record ActiveYield(
		IteratorExpansion expansion,
		ReturnAction action,
		UsedGenerics? generics,
		ActiveYield? parent
	);

	private IteratorExpansion? iteratorExpansion;
	private ActiveYield? activeYield;
	private int nextIteratorId;

	private void writeIteratorPrefix(StreamWriter writer, DataDefine binding)
	{
		if (this.iteratorExpansion is not { } expansion) { return; }

		if (binding.ownDefine == expansion.function ||
			binding is ParamDefine parameter &&
			expansion.function.hasParameter(parameter))
		{
			writer.Write($"ez_iter_{expansion.id}_");
		}
	}

	private void writeIteratorLoop(StreamWriter writer, ForAction loop, int tabs)
	{
		var call = loop.iteratorCall!;
		var function = call.funcDefine!;

		for (var parent = this.iteratorExpansion; parent != null; parent = parent.caller)
		{
			if (parent.function == function)
			{
				throw new Compiler.Error($"Recursive iterator expansion: {function.nameToken.toError()}");
			}
		}

		var expansion = new IteratorExpansion(
			++this.nextIteratorId,
			function,
			loop,
			this.iteratorExpansion,
			this.activeGenericTypeDefine,
			this.activeGenerics,
			this.inlineInitializer
		);

		var genericContext = call.getGenericContextTypeName() is TypeName unboundGenericContext ? this.getBoundTypeName(unboundGenericContext) : null;

		this.writeComment(writer, $"for .. = {function.nameToken.toText()}(", 0); // HINT: Start of `for` iter.
		writer.WriteLine(" {");

		// Write iter `me` parameter.
		if (function.meToken != null && function.ownDefine is TypeDefine owner)
		{
			var receiver = call.node.findMeNode() ?? (loop.condition as DotOperator)?.nodeA;
			if (receiver == null) throw new Compiler.Error($"Iterator requires a receiver: {function.nameToken.toError()}");

			writeTabs(writer, tabs + 1);

			var receiverType = genericContext ?? owner.makeSelfTypeName();
			this.writeTypeName(writer, receiverType, DefineContext.Member);
			if (owner.isPointerWhenPassed() && !owner.isPointer(DefineContext.Member)) writer.Write('*');

			writer.Write($" ez_iter_{expansion.id}_me = ");
			this.writeIteratorArgument(writer, receiver, receiverType, owner.isPointerWhenPassed() ? 1 : 0);

			writer.WriteLine(';');
		}

		// Write iter parameters.
		if (function.parameters != null)
		{
			for (var i = 0; i < function.parameters.Length; ++i)
			{
				var parameter = function.parameters[i];
				var type = this.getBoundTypeName(parameter.getTypeName()?.substituteGenerics(genericContext)!);
				var indirect = parameter.isIndirectRef(type);
				var context = indirect ? DefineContext.Parameter : DefineContext.Member;
				var extraPointer = indirect && type.getTypeDefine()?.isPointer(context) != true;

				writeTabs(writer, tabs + 1);

				this.writeTypeName(writer, type, context);
				if (extraPointer) writer.Write('*');

				writer.Write($" ez_iter_{expansion.id}__");
				this.writeToken(writer, parameter.nameToken);

				writer.Write(" = ");
				this.writeIteratorArgument(writer, call.arguments![i], type, type.getPointerDepth(context, 0) + (extraPointer ? 1 : 0));

				writer.WriteLine(';');
			}
		}

		this.iteratorExpansion = expansion;
		var iteratorBindings = this.getEmissionBindings(genericContext);
		this.activeGenericTypeDefine = function.ownDefine as TypeDefine;
		this.activeGenerics = this.activeGenericTypeDefine == null ? null : iteratorBindings;
		this.inlineInitializer = false;

		// Write iter code.
		writeTabs(writer, tabs + 1);
		this.writeComment(writer, ")", 0); // HINT: End of iter parameters.
		this.writeScope(writer, (CodeScope)function.definition!, DefineContext.Function, tabs + 1);

		this.iteratorExpansion = expansion.caller;
		this.activeGenericTypeDefine = expansion.callerType;
		this.activeGenerics = expansion.callerGenerics;
		this.inlineInitializer = expansion.callerInitializer;

		writer.WriteLine();

		writeTabs(writer, tabs + 1);
		writer.WriteLine($"ez_iter_{expansion.id}_end: ;");

		writeTabs(writer, tabs);
		writer.Write('}');
	}

	private void writeIteratorArgument(StreamWriter writer, Node argument, TypeName type, int depth)
	{
		if (this.writeWeakConversion(writer, argument, type, DefineContext.Function)) return;
		if (type.getTypeDefine() is TypeDefine define && this.writeUpcastNode(writer, argument, define, depth)) return;
		if (argument.hasMemoryAddress() && (argument.getTypeName() is TypeName unboundType ? this.getBoundTypeName(unboundType) : null) is TypeName argumentType)
			this.writePointerMarks(writer, argumentType, this.getResolvedPointerDepth(argument, DefineContext.Function), type, depth);
		this.writeNode(writer, argument, DefineContext.Function);
	}

	private void writeIteratorYield(StreamWriter writer, IteratorExpansion expansion, ReturnAction yield, int tabs)
	{
		writer.Write("{ ");

		var type = this.getBoundTypeName(expansion.function.getTypeName()!);
		this.writeTypeName(writer, type, DefineContext.Member);
		writer.Write($" ez_iter_{expansion.id}_value = ");
		this.writeReturnResult(writer, yield);
		writer.WriteLine(';');

		var iteratorType = this.activeGenericTypeDefine;
		var iteratorGenerics = this.activeGenerics;
		this.iteratorExpansion = expansion.caller;
		this.activeGenericTypeDefine = expansion.callerType;
		this.activeGenerics = expansion.callerGenerics;
		this.inlineInitializer = expansion.callerInitializer;

		writeTabs(writer, tabs + 1);
		this.writeTypeName(writer, type, DefineContext.Member);
		writer.Write(' ');
		this.writeLocalName(writer, expansion.loop.binding!);
		writer.Write($" = ez_iter_{expansion.id}_value;");

		var previousYield = this.activeYield;
		this.activeYield = new ActiveYield(expansion, yield, iteratorGenerics, previousYield);
		this.writeScope(writer, expansion.loop.definition, DefineContext.Function, tabs + 1);
		this.activeYield = previousYield;
		this.iteratorExpansion = expansion;
		this.activeGenericTypeDefine = iteratorType;
		this.activeGenerics = iteratorGenerics;
		this.inlineInitializer = false;

		writer.WriteLine();
		writeTabs(writer, tabs);
		writer.Write('}');
	}

	private void writeYieldCleanup(StreamWriter writer, ActiveYield current, int tabs)
	{
		var previous = this.iteratorExpansion;
		var previousType = this.activeGenericTypeDefine;
		var previousGenerics = this.activeGenerics;

		this.iteratorExpansion = current.expansion;
		this.activeGenericTypeDefine = current.expansion.function.ownDefine as TypeDefine;
		this.activeGenerics = current.generics;

		this.writeScopeExitFrees(writer, current.action.scopeExitFrees, tabs, current.action.freeScopeExits);

		this.iteratorExpansion = previous;
		this.activeGenericTypeDefine = previousType;
		this.activeGenerics = previousGenerics;

		writer.WriteLine();
		writeTabs(writer, tabs);
	}
}
