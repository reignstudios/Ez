namespace Ez;

using System;
using System.IO;

public class Builder_Ez : Builder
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
				this.writer = writer;
				this.writeModule(module, 0);
			}
		}
	}

	// ---

	public override void writeComment(string comment, int tabCount)
	{
		this.writer.WriteLine();
		this.writeTabs(tabCount);
		this.writer.Write("# ");
		this.writer.Write(comment);
	}

	public override void writeStatement(Node node, Context context, int tabCount)
	{
		this.writeNode(node, context, tabCount);
	}

	// ---

	public override void writeDefinition(Definition definition, Context context, int tabCount)
	{
		if (definition is Assignment assignment) this.writeAssignment(assignment);
		else if (definition is Scope scope) this.writeScope(scope, context, tabCount);
	}

	public override void writeAssignment(Assignment assignment)
	{
		this.writer.Write(" = ");
		this.writeNode(assignment.node, Context.Definition);
	}

	public override void writeScope(Scope scope, Context context, int tabCount)
	{
		if (scope.nodes.Count > 0)
		{
			this.writer.Write(" {");
			this.writeScopeNodes(scope, context, tabCount);
			this.writer.WriteLine();
			this.writeTabs(tabCount);
			this.writer.Write('}');
		}
		else
		{
			this.writer.Write(" {}");
		}
	}

	// ---

	public override void writeModule(Module module, int tabCount)
	{
		if (module.definition is SourceScope scope && scope.sourceFiles.Count > 0)
		{
			//this.writeSources(scope, tabCount);
			foreach (var source in scope.sourceFiles)
			{
				this.writeComment(source.name, tabCount);
			}
		}

		this.writer.WriteLine();
		this.writeTabs(tabCount);
		this.writer.Write("module ");
		//if (module.meToken != null) this.writer.Write("me.");
		this.writeToken(module.nameToken);

		if (module.definition != null)
		{
			this.writeDefinition(module.definition, Context.Definition, tabCount);
		}
	}

	public override void writeTypeDefine(TypeDefine typeDef, int tabCount)
	{
		this.writer.Write("type "); // TODO - Handle different tokens.

		if (typeDef.meToken != null) this.writer.Write("me.");
		this.writeToken(typeDef.nameToken);

		//if (typeDef.typeNode != null)
		//{
		//	this.writer.Write(' ');
		//	//this.writer.Write(": ");
		//	this.writeTypeNode(typeDef.typeNode);
		//}

		if (typeDef.definition != null)
		{
			this.writeDefinition(typeDef.definition, Context.Definition, tabCount);
		}
	}

	public override void writeFuncDefine(FuncDefine funcDef, int tabCount)
	{
		this.writer.Write("func "); // TODO - Handle different tokens.

		if (funcDef.meToken != null) this.writer.Write("me.");
		this.writeToken(funcDef.nameToken);

		this.writer.Write('(');
		if (funcDef.parameters != null)
		{
			for (int i = 0; i < funcDef.parameters.Count; ++i)
			{
				if (i != 0) this.writer.Write(", ");
				this.writeParameter(funcDef.parameters[i]);
			}
		}
		this.writer.Write(')');

		if (funcDef.typeName != null)
		{
			this.writer.Write(' ');
			//this.writer.Write(": ");
			this.writeTypeName(funcDef.typeName, Context.Function);
		}

		if (funcDef.definition != null)
		{
			this.writeDefinition(funcDef.definition, Context.Function, tabCount);
		}
	}

	public override void writeUseDefine(UseDefine useDef, int tabCount)
	{
		this.writer.Write("use ");
		if (useDef.definition != null) this.writeNode(useDef.definition, Context.Definition);
	}

	public override void writeVarDefine(VarDefine varDef, Context context, int tabCount)
	{
		this.writer.Write("var ");

		if (varDef.meToken != null) this.writer.Write("me.");
		this.writeToken(varDef.nameToken);

		if (varDef.typeName != null)
		{
			this.writer.Write(' ');
			//this.writer.Write(": ");
			this.writeTypeName(varDef.typeName, context);
		}

		if (varDef.assignment != null)
		{
			this.writeAssignment(varDef.assignment);
		}
	}

	public override void writeParameter(Parameter parameter)
	{
		this.writeToken(parameter.nameToken);

		if (parameter.typeName != null)
		{
			this.writer.Write(' ');
			//this.writer.Write(": ");
			this.writeTypeName(parameter.typeName, Context.Parameter);
		}
	}

	public override void writeName(Name name)
	{
		if (name.isMe)
		{
			this.writer.Write("me");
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
				this.writeToken(name.define.nameToken);
			}
		}
		else
		{
			this.writer.Write('`');
			this.writeToken(name.token);
			this.writer.Write('`');
		}
	}

	public override void writeTypeName(TypeName typeName, Context context)
	{
		this.writeName(typeName);

		if (typeName.genericArgs != null)
		{
			this.writer.Write('[');
			for (int i = 0; i < typeName.genericArgs.Length; ++i)
			{
				if (i != 0) this.writer.Write(", ");
				var genericTypeName = typeName.genericArgs[i].typeName;
				if (genericTypeName != null) this.writeTypeName(genericTypeName, context);
			}
			this.writer.Write(']');
		}

		if (typeName.typeMarkToken != null)
		{
			switch (typeName.typeMarkToken?.kind)
			{
				case Token.Kind.MultiplyOperator: this.writer.Write("*"); break;
				case Token.Kind.QuestionMark: this.writer.Write("?"); break;
				case Token.Kind.ExclamationMark: this.writer.Write("!"); break;
			}
		}
	}

	public override void writeCall(Call call)
	{
		//this.writeName(call);
		this.writeNode(call.node, Context.Function);

		this.writer.Write('(');
		if (call.arguments != null)
		{
			for (int i = 0; i < call.arguments.Count; ++i)
			{
				if (i != 0) this.writer.Write(", ");
				this.writeNode(call.arguments[i], Context.Function);
			}
		}
		this.writer.Write(')');
	}

	public override void writeOperator(Operator oper, Context context)
	{
		this.writeNode(oper.nodeA, context);

		this.writer.Write(' ');
		this.writeToken(oper.token);
		this.writer.Write(' ');

		this.writeNode(oper.nodeB, context);
	}

	public override void writeLiteral(Literal literal)
	{
		this.writeToken(literal.token);
	}

	public override void writeIfAction(IfAction ifAction, int tabCount)
	{
		this.writer.Write("if ");

		if (ifAction.condition != null)
		{
			this.writeNode(ifAction.condition, Context.Function);
		}

		this.writeScope(ifAction.definition, Context.Function, tabCount);
	}

	public override void writeElseAction(ElseAction elseAction, int tabCount)
	{
		this.writer.Write("else ");

		if (elseAction.condition != null)
		{
			this.writeNode(elseAction.condition, Context.Function);
		}

		this.writeScope(elseAction.definition, Context.Function, tabCount);
	}

	public override void writeReturnAction(ReturnAction returnAction, int tabCount)
	{
		this.writer.Write("return");

		if (returnAction.result != null)
		{
			this.writer.Write(' ');
			this.writeNode(returnAction.result, Context.Function);
		}
	}
}
