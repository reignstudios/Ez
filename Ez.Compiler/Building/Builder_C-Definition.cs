namespace Ez;

using System.IO;

public partial class Builder_C
{
	public override void writeDefinition(StreamWriter writer, Definition definition, NamedDefine namedDefine, DefineContext context, int tabCount)
	{
		if (definition is Assignment assignment) this.writeAssignment(writer, assignment, namedDefine, context);
		else if (definition is EnumScope enumScope) this.writeScope(writer, enumScope, context, tabCount);
		else if (definition is CodeScope codeScope) this.writeScope(writer, codeScope, context, tabCount);
	}

	// ---

	public override void writeAssignment(StreamWriter writer, Assignment assignment, NamedDefine define, DefineContext context)
	{
		writer.Write(" = ");

		var assignNode = assignment.node;
		var defineTypeName = define.getTypeName() is TypeName unboundDefineTypeName ? this.getBoundTypeName(unboundDefineTypeName) : null;
		if (this.writeWeakConversion(writer, assignNode, defineTypeName, context, define is VarDefine variable && variable.isGlobal())) return;
		if (this.writeAsConversion(writer, assignNode, defineTypeName, context)) return;
		var defineTypeDef = defineTypeName?.getTypeDefine();
		var definePointerDepth = this.getResolvedPointerDepth(define, context);

		if (context != DefineContext.Generic &&
			defineTypeDef != null &&
			this.writeUpcastNode(writer, assignNode, defineTypeDef, definePointerDepth))
		{
			return;
		}

		var assignTypeName = assignNode.getTypeName() is TypeName unboundAssignTypeName ? this.getBoundTypeName(unboundAssignTypeName) : null;
		if (assignTypeName != null && assignNode.hasMemoryAddress() && context != DefineContext.Generic)
		{
			var assignPointerDepth = this.getResolvedPointerDepth(assignNode, context);
			this.writePointerMarks(writer, assignTypeName, assignPointerDepth, defineTypeName!, definePointerDepth);
		}

		this.writeNode(writer, assignNode, DefineContext.Function);
		//this.writeNode(writer, assignNode, Context.Definition);
	}

	// ---

	public override void writeScope(StreamWriter writer, Scope scope, DefineContext context, int tabCount)
	{
		if (scope.owner is Module)
		{
			this.writeScopeNodes(writer, scope, context, -1);
		}
		else
		{
			//if (scope.nodes.Count <= 0) writer.Write(" {}");

			writer.Write(" {");
			if (scope.owner is FreeScope)
			{
				writer.WriteLine();
				writeTabs(writer, tabCount + 1);
				writer.Write("++");
				this.writePath(writer, Compiler.ezVar_freeDepth!);
				writer.Write(';');
			}

			this.writeScopeNodes(writer, scope, context, tabCount);

			if (scope is CodeScope codeScope)
				this.writeScopeExitFrees(writer, codeScope.scopeExitFrees, tabCount + 1);
			if (scope.owner is FreeScope freeScope) this.writeFreeScopeExit(writer, freeScope, tabCount + 1);

			writer.WriteLine();
			writeTabs(writer, tabCount);
			writer.Write('}');
		}
	}

	// ---

	private void writeEnumDefineValues(StreamWriter writer, EnumScope enumScope, int tabCount)
	{
		if (enumScope.valueDefines == null) throw new Compiler.Error($"Failed to write EnumDefine values: No values");

		writer.Write(" {");

		tabCount++;
		foreach (var valueDefine in enumScope.valueDefines)
		{
			writer.WriteLine();
			writeTabs(writer, tabCount);
			this.writePath(writer, valueDefine);
			writer.Write(',');
		}

		writer.WriteLine();
		writer.WriteLine("};");
	}

	// ---

	//private void writeScopeTypeDefines(StreamWriter writer, CodeScope ownScope, int tabCount)
	//{
	//	if (ownScope.typeDefines == null) return;
	//	
	//	foreach (var typeDefine in ownScope.typeDefines)
	//	{
	//		writer.WriteLine();
	//		writeTabs(writer, tabCount);
	//		this.writeNode(writer, typeDefine, default, tabCount);
	//	}
	//}

	private void writeScopeFuncDefines(StreamWriter writer, CodeScope ownScope, int tabCount)
	{
		if (ownScope.funcDefines != null)
		{
			foreach (var funcDefine in ownScope.funcDefines)
			{
				if (funcDefine.extensionScope != null) continue;
				writer.WriteLine();
				writeTabs(writer, tabCount);
				this.writeNode(writer, funcDefine, default, tabCount);
			}
		}

		// Recursively write functions for nested types.
		if (ownScope.typeDefines != null)
		{
			foreach (var typeDefine in ownScope.typeDefines)
			{
				this.writeTypeDefine(writer, typeDefine, tabCount);
			}
		}
	}
}
