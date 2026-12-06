namespace Ez;

using System.IO;
using System.Collections.Generic;

public partial class Builder_C
{
	public override void writeFreeAction(StreamWriter writer, FreeAction freeAction, int tabCount)
	{
		if (freeAction.node == null) throw new Compiler.Error("FreeAction's node is null");
		if (freeAction.call == null) throw new Compiler.Error("FreeAction's call is null");

		var nodeTypeName = freeAction.node.getTypeName();
		if (nodeTypeName == null) throw new Compiler.Error("FreeAction's node has no TypeName");

		if (nodeTypeName.isOptional())
		{
			writer.Write("if (");
			this.writeNode(writer, freeAction.node, DefineContext.Function);
			writer.Write(" != 0) ");
		}

		if (freeAction.clearsBinding) writer.Write("{ ");
		this.writeCall(writer, freeAction.call, DefineContext.Function);
		if (freeAction.clearsBinding)
		{
			writer.Write("; ");
			this.writeNode(writer, freeAction.node, DefineContext.Function);
			writer.Write(" = 0; }");
		}
	}

	public override void writeFreeScope(StreamWriter writer, FreeScope scope, int tabCount)
	{
		this.writeComment(writer, "free", 0);
		this.writeScope(writer, scope.definition, DefineContext.Function, tabCount);
	}

	// ---

	private void writeFreeScopeExit(StreamWriter writer, FreeScope scope, int tabCount)
	{
		writer.WriteLine();
		writeTabs(writer, tabCount);

		writer.Write("if (--"); // HACK: Decrement `free_depth` index here!
		this.writePath(writer, Compiler.ezVar_freeDepth!);
		writer.Write(" == 0) {");

		var lostTypes =
			this.activeGenerics != null &&
			scope.specializedLostTypes.TryGetValue(this.activeGenerics, out var specialized)
			? specialized : scope.lostTypes;

		foreach (var candidate in lostTypes)
		{
			var type = candidate is TypeName unboundType ? this.getBoundTypeName(unboundType) : null;
			var definition = type?.getTypeDefine();
			var owner = definition?.getTypeDefine() ?? definition;

			if (owner?.killFuncDefine is not { } killFunc ||
				owner.lostRoot is not { } root)
				continue;

			var previousType = this.activeGenericTypeDefine;
			var previousGenerics = this.activeGenerics;
			this.activeGenericTypeDefine = owner;
			this.activeGenerics = type!.usedGenerics;

			writer.WriteLine();
			writeTabs(writer, tabCount + 1);
			writer.Write("extern void *");
			this.writePath(writer, root);
			writer.WriteLine(';');

			writeTabs(writer, tabCount + 1);
			writer.Write("while (");
			this.writePath(writer, root);
			writer.Write(") { void *ez_lost = ");
			this.writePath(writer, root);
			writer.Write("; ");

			this.writePath(writer, root);
			writer.Write(" = ((");
			this.writeTypeStart(writer, owner.getHeapHeaderDefine()!);
			writer.Write(" *)ez_lost)->_next; ");
			this.writeFuncName(writer, killFunc);
			writer.Write("(ez_lost); }");

			this.activeGenericTypeDefine = previousType;
			this.activeGenerics = previousGenerics;
		}

		writer.WriteLine();
		writeTabs(writer, tabCount);
		writer.Write('}');
	}

	private void writeScopeExitFrees(StreamWriter writer, VarDefine[]? frees, int tabCount, List<(int, FreeScope)>? exits = null)
	{
		var exitIndex = 0;
		for (var i = 0; i <= (frees?.Length ?? 0); ++i)
		{
			while (exits != null && exitIndex < exits.Count && exits[exitIndex].Item1 == i)
			{
				this.writeFreeScopeExit(writer, exits[exitIndex++].Item2, tabCount);
			}

			if (frees == null || i == frees.Length) break;
			
			var local = frees[i];
			var type = this.getBoundTypeName(local.getTypeName()!);
			var typeDef = type.getTypeDefine()!;
			var actualType = typeDef.getTypeDefine() ?? typeDef;
			var inline = actualType.isOwningInlineType();
			
			if (!actualType.isOwningModifierAllowed() ||
				actualType.hasAttribute<ExternAttribute>() ||
				actualType.freeFuncDefine is not FuncDefine freeFunc)
				continue;
			
			writer.WriteLine();
			writeTabs(writer, tabCount);
			if (local.needsAssignmentFlag)
			{
				writer.Write("if (");
				this.writeAssignmentFlag(writer, local);
				writer.Write(") ");
			}
			if (!inline && type.isOptional())
			{
				writer.Write("if (");
				this.writeLocalName(writer, local);
				writer.Write(" != 0) ");
			}
			this.writeSpecializedFuncName(writer, freeFunc, type);
			writer.Write('(');
			if (inline) writer.Write('&');
			this.writeLocalName(writer, local);
			writer.Write(");");
		}
	}
}
