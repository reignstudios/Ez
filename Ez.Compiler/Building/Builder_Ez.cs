namespace Ez;

using System;
using System.IO;

public class Builder_Ez : Builder
{
	public Builder_Ez(string cachePath, Module module) : base(cachePath, module)
	{ }

	protected override void writeFile(string cachePath, Module module, Mode mode)
	{
		var outputFileName = $"{module.textPath()}.ez";
		var outputFilePath = Path.Combine(cachePath, outputFileName);

		Console.WriteLine(outputFileName);
		//Console.WriteLine(outputFilePath);

		// Write module to output file.
		using (var fileStream = new FileStream(outputFilePath, FileMode.Create, FileAccess.Write))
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

	public override void writeStatement(Node node, int tabCount)
	{
		this.writeNode(node, tabCount);
	}

	// ---

	public override void writeDefinition(Definition definition, int tabCount)
	{
		if (definition is Assignment assignment) this.writeAssignment(assignment);
		else if (definition is Scope scope) this.writeScope(scope, tabCount);
	}

	public override void writeAssignment(Assignment assignment)
	{
		this.writer.Write(" = ");
		this.writeNode(assignment.node);
	}

	public override void writeScope(Scope scope, int tabCount)
	{
		if (scope.nodes.Count > 0)
		{
			this.writer.Write(" {");
			this.writeScopeNodes(scope, tabCount);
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
		this.writer.Write("the ");
		//if (module.meToken != null) this.writer.Write("me.");
		this.writeToken(module.nameToken);

		if (module.definition != null)
		{
			this.writeDefinition(module.definition, tabCount);
		}
	}

	public override void writeTypeDefine(TypeDefine typeDef, int tabCount)
	{
		this.writer.Write("type ");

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
			this.writeDefinition(typeDef.definition, tabCount);
		}
	}

	public override void writeFuncDefine(FuncDefine funcDef, int tabCount)
	{
		this.writer.Write("func ");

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

		if (funcDef.typeNode != null)
		{
			this.writer.Write(' ');
			//this.writer.Write(": ");
			this.writeTypeNode(funcDef.typeNode);
		}

		if (funcDef.definition != null)
		{
			this.writeDefinition(funcDef.definition, tabCount);
		}
	}

	public override void writeUseDefine(UseDefine useDef, int tabCount)
	{
		this.writer.Write("use ");
		if (useDef.definition != null) this.writeNode(useDef.definition);
	}

	public override void writeVarDefine(VarDefine varDef, int tabCount)
	{
		this.writer.Write("var ");

		if (varDef.meToken != null) this.writer.Write("me.");
		this.writeToken(varDef.nameToken);

		if (varDef.typeNode != null)
		{
			this.writer.Write(' ');
			//this.writer.Write(": ");
			this.writeTypeNode(varDef.typeNode);
		}

		if (varDef.assignment != null)
		{
			this.writeAssignment(varDef.assignment);
		}
	}

	public override void writeParameter(Parameter parameter)
	{
		this.writeToken(parameter.nameToken);

		if (parameter.typeNode != null)
		{
			this.writer.Write(' ');
			//this.writer.Write(": ");
			this.writeTypeNode(parameter.typeNode);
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

	public override void writeTypeName(TypeName typeName)
	{
		this.writeName(typeName);

		if (typeName.generics != null)
		{
			this.writer.Write('[');
			for (int i = 0; i < typeName.generics.Count; ++i)
			{
				if (i != 0) this.writer.Write(", ");
				this.writeTypeNode(typeName.generics[i]);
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
		this.writeNode(call.node);

		this.writer.Write('(');
		if (call.arguments != null)
		{
			for (int i = 0; i < call.arguments.Count; ++i)
			{
				if (i != 0) this.writer.Write(", ");
				this.writeNode(call.arguments[i]);
			}
		}
		this.writer.Write(')');
	}

	public override void writeOperator(Operator oper)
	{
		this.writeNode(oper.nodeA);

		this.writer.Write(' ');
		this.writeToken(oper.token);
		this.writer.Write(' ');

		this.writeNode(oper.nodeB);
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
			this.writeNode(ifAction.condition);
		}

		this.writeScope(ifAction.definition, tabCount);
	}

	public override void writeElseAction(ElseAction elseAction, int tabCount)
	{
		this.writer.Write("else ");

		if (elseAction.condition != null)
		{
			this.writeNode(elseAction.condition);
		}

		this.writeScope(elseAction.definition, tabCount);
	}

	public override void writeReturnAction(ReturnAction returnAction, int tabCount)
	{
		this.writer.Write("return");

		if (returnAction.result != null)
		{
			this.writer.Write(' ');
			this.writeNode(returnAction.result);
		}
	}
}
