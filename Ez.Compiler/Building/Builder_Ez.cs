namespace Ez;

using System;
using System.IO;

public class Builder_Ez : Builder // TODO: Inherit from `StreamWriter` and `IBuilder` interface.
{
	public Builder_Ez(string cachePath, Module module) : base(cachePath, module)
	{ }

	// ---

	internal static string setupPaths(string workingCachePath)
	{
		var cachePath = Path.Combine(workingCachePath, "Ez");
		if (!Directory.Exists(cachePath))
		{
			Console.WriteLine($"Creating cache directory: '{cachePath}'");
			Directory.CreateDirectory(cachePath);
		}

		return cachePath;
	}

	internal static string pathToSource(string cachePath, Module module)
	{
		var fileName = module.textPath('_');
		var filePath = Path.Combine(cachePath, $"{fileName}.ez");
		return filePath;
	}

	// ---

	protected override void writeFile(string cachePath, Module module, Mode mode)
	{
		var sourcePath = pathToSource(cachePath, module);

		// Write module to output file.
		using (var fileStream = new FileStream(sourcePath, FileMode.Create, FileAccess.Write))
		{
			using (var writer = new StreamWriter(fileStream))
			{
				this.writeModule(writer, module, 0);
			}
		}
	}

	// ---

	public override void writeComment(StreamWriter writer, string comment, int tabCount)
	{
		writer.WriteLine();
		this.writeTabs(writer, tabCount);
		writer.Write("# ");
		writer.Write(comment);
	}

	public override void writeStatement(StreamWriter writer, Node node, Context context, int tabCount)
	{
		this.writeNode(writer, node, context, tabCount);
	}

	// ---

	public override void writeDefinition(StreamWriter writer, Definition definition, NamedDefine namedDefine, Context context, int tabCount)
	{
		if (definition is Assignment assignment) this.writeAssignment(writer, assignment, namedDefine);
		else if (definition is Scope scope) this.writeScope(writer, scope, context, tabCount);
	}

	public override void writeAssignment(StreamWriter writer, Assignment assignment, NamedDefine namedDefine)
	{
		writer.Write(" = ");
		this.writeNode(writer, assignment.node, Context.Definition);
	}

	public override void writeScope(StreamWriter writer, Scope scope, Context context, int tabCount)
	{
		if (scope.nodes.Count > 0)
		{
			writer.Write(" {");
			this.writeScopeNodes(writer, scope, context, tabCount);
			writer.WriteLine();
			this.writeTabs(writer, tabCount);
			writer.Write('}');
		}
		else
		{
			writer.Write(" {}");
		}
	}

	// ---

	public override void writeModule(StreamWriter writer, Module module, int tabCount)
	{
		if (module.definition is SourceScope scope && scope.sourceFiles.Count > 0)
		{
			//this.writeSources(scope, tabCount);
			foreach (var source in scope.sourceFiles)
			{
				this.writeComment(writer, source.name, tabCount);
			}
		}

		writer.WriteLine();
		this.writeTabs(writer, tabCount);
		writer.Write("module ");
		//if (module.meToken != null) writer.Write("me.");
		this.writeToken(writer, module.nameToken);

		if (module.definition != null)
		{
			this.writeDefinition(writer, module.definition, module, Context.Definition, tabCount);
		}
	}

	public override void writeTypeDefine(StreamWriter writer, TypeDefine typeDef, int tabCount)
	{
		writer.Write("type "); // TODO - Handle different tokens.

		if (typeDef.meToken != null) writer.Write("me.");
		this.writeToken(writer, typeDef.nameToken);

		//if (typeDef.typeNode != null)
		//{
		//	writer.Write(' ');
		//	//writer.Write(": ");
		//	this.writeTypeNode(typeDef.typeNode);
		//}

		if (typeDef.definition != null)
		{
			this.writeDefinition(writer, typeDef.definition, typeDef, Context.Definition, tabCount);
		}
	}

	public override void writeFuncDefine(StreamWriter writer, FuncDefine funcDef, int tabCount)
	{
		writer.Write("func "); // TODO - Handle different tokens.

		if (funcDef.meToken != null) writer.Write("me.");
		this.writeToken(writer, funcDef.nameToken);

		writer.Write('(');
		if (funcDef.parameters != null)
		{
			for (int i = 0; i < funcDef.parameters.Count; ++i)
			{
				if (i != 0) writer.Write(", ");
				this.writeParameter(writer, funcDef.parameters[i]);
			}
		}
		writer.Write(')');

		var funcTypeName = funcDef.typeDefine?.typeName;
		if (funcTypeName != null)
		{
			writer.Write(' ');
			//writer.Write(": ");
			this.writeTypeName(writer, funcTypeName, funcDef.typeMark, Context.Function);
		}

		if (funcDef.definition != null)
		{
			this.writeDefinition(writer, funcDef.definition, funcDef, Context.Function, tabCount);
		}
	}

	public override void writeUseDefine(StreamWriter writer, UseDefine useDef, int tabCount)
	{
		writer.Write("use ");
		if (useDef.definition != null) this.writeNode(writer, useDef.definition, Context.Definition);
	}

	public override void writeVarDefine(StreamWriter writer, VarDefine varDef, Context context, int tabCount)
	{
		writer.Write("var ");

		if (varDef.meToken != null) writer.Write("me.");
		this.writeToken(writer, varDef.nameToken);

		var varTypeName = varDef.typeDefine?.typeName;
		if (varTypeName == null) throw new Compiler.Error("Failed to write VarDefine: TypeName is null.");

		writer.Write(' ');
		//writer.Write(": ");
		this.writeTypeName(writer, varTypeName, varDef.typeMark, context);

		if (varDef.assignment != null)
		{
			this.writeAssignment(writer, varDef.assignment, varDef);
		}
	}

	public override void writeParameter(StreamWriter writer, Parameter parameter)
	{
		this.writeToken(writer, parameter.nameToken);

		var paramTypeName = parameter.typeDefine?.typeName;
		if (paramTypeName == null) throw new Compiler.Error("Failed to write Parameter: TypeName is null.");

		writer.Write(' ');
		//writer.Write(": ");
		this.writeTypeName(writer, paramTypeName, parameter.typeMark, Context.Parameter);
	}

	public override void writeParentheses(StreamWriter writer, Parentheses parentheses, Context context)
	{
		writer.Write('(');
		this.writeNode(writer, parentheses.node, context);
		writer.Write(')');
	}

	public override void writeName(StreamWriter writer, Name name)
	{
		if (name.isMe)
		{
			writer.Write("me");
			return;
		}

		if (name.define != null)
		{
			//if (name is TypeName)
			//{
			//	name.define.writePath('_');
			//}
			//else
			{
				this.writeToken(writer, name.define.nameToken);
			}
		}
		else
		{
			writer.Write('`');
			this.writeToken(writer, name.token);
			writer.Write('`');
		}
	}

	public override void writeTypeName(StreamWriter writer, TypeName typeName, TypeMark? typeMark, Context context)
	{
		this.writeName(writer, typeName);

		if (typeName.genericArgs != null)
		{
			writer.Write('[');
			for (int i = 0; i < typeName.genericArgs.Length; ++i)
			{
				if (i != 0) writer.Write(", ");
				var genericTypeName = typeName.genericArgs[i].typeName;
				if (genericTypeName != null) this.writeTypeName(writer, genericTypeName, null, context);
			}
			writer.Write(']');
		}

		if (typeMark != null)
		{
			this.writeTypeMark(writer, typeMark);
		}
		//if (typeName.typeMarkToken != null)
		//{
		//	switch (typeName.typeMarkToken?.kind)
		//	{
		//		case Token.Kind.MultiplyOperator: writer.Write("*"); break;
		//		case Token.Kind.QuestionMark: writer.Write("?"); break;
		//		case Token.Kind.ExclamationMark: writer.Write("!"); break;
		//	}
		//}
	}

	private void writeTypeMark(StreamWriter writer, TypeMark typeMark)
	{
		// Recurse to sub-marks first.
		if (typeMark.node is TypeMark subTypeMark)
		{
			this.writeTypeMark(writer, subTypeMark);
		}

		// Write explicit pointer marks.
		switch (typeMark.token.kind)
		{
			case Token.Kind.QuestionMark: writer.Write('?'); break;
			case Token.Kind.ExclamationMark: writer.Write('!'); break;
			case Token.Kind.MultiplyOperator: writer.Write('*'); break;
		}
	}

	public override void writeCall(StreamWriter writer, Call call)
	{
		//this.writeName(call);
		this.writeNode(writer, call.node, Context.Function);

		writer.Write('(');
		if (call.arguments != null)
		{
			for (int i = 0; i < call.arguments.Count; ++i)
			{
				if (i != 0) writer.Write(", ");
				this.writeNode(writer, call.arguments[i], Context.Function);
			}
		}
		writer.Write(')');
	}

	public override void writeUniaryOperator(StreamWriter writer, UniaryOperator uniOper, Context context)
	{
		this.writeToken(writer, uniOper.token);
		this.writeNode(writer, uniOper.node, context);
	}

	public override void writeOperator(StreamWriter writer, Operator oper, Context context)
	{
		this.writeNode(writer, oper.nodeA, context);

		writer.Write(' ');
		this.writeToken(writer, oper.token);
		writer.Write(' ');

		this.writeNode(writer, oper.nodeB, context);
	}

	public override void writeLiteral(StreamWriter writer, Literal literal)
	{
		this.writeToken(writer, literal.token);
	}

	public override void writeIfAction(StreamWriter writer, IfAction ifAction, int tabCount)
	{
		writer.Write("if ");

		if (ifAction.condition != null)
		{
			this.writeNode(writer, ifAction.condition, Context.Function);
		}

		this.writeScope(writer, ifAction.definition, Context.Function, tabCount);
	}

	public override void writeElseAction(StreamWriter writer, ElseAction elseAction, int tabCount)
	{
		writer.Write("else ");

		if (elseAction.condition != null)
		{
			this.writeNode(writer, elseAction.condition, Context.Function);
		}

		this.writeScope(writer, elseAction.definition, Context.Function, tabCount);
	}

	public override void writeForAction(StreamWriter writer, ForAction forAction, int tabCount)
	{
		writer.Write("for ");

		if (forAction.condition != null)
		{
			this.writeNode(writer, forAction.condition, Context.Function);
		}

		this.writeScope(writer, forAction.definition, Context.Function, tabCount);
	}

	public override void writeBreakAction(StreamWriter writer, BreakAction returnAction, int tabCount)
	{
		writer.Write("break");
	}

	public override void writeReturnAction(StreamWriter writer, ReturnAction returnAction, int tabCount)
	{
		writer.Write("return");

		if (returnAction.result != null)
		{
			writer.Write(' ');
			this.writeNode(writer, returnAction.result, Context.Function);
		}
	}
}
