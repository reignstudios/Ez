namespace Ez;

using System;
using System.IO;

public class Builder_C : Builder
{
	public Builder_C(string cachePath, Package package, Module module) : base(cachePath, package, module)
	{ }

	protected override void writeFile(string cachePath, Package package, Module module)
	{
		var outputFileName = package.name + '_' + module.textPath('_') + ".c";
		var outputFilePath = Path.Combine(cachePath, outputFileName);

		//Console.WriteLine(outputFileName);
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

	protected override void buildFile(string cachePath, Package package, Module module)
	{
		// TODO: Use the `External_GCC` type to process generated language file into
	}

	// ---

	public override void writeSequence(Sequence sequence)
	{
		foreach (var item in sequence.items)
		{
			if (item.token != null)
			{
				var isItemStatic = (
					item.node is Name name &&
					name.define is KeyDefine keyDefine &&
					keyDefine.meToken == null
				);

				this.writer.Write(isItemStatic ? '_' : '.');
			}

			this.writeNode(item.node);
		}
	}

	// ---

	public override void writeEndLine(Node node)
	{
		if (node is not Module &&
			node is not TypeDefine &&
			node is not FuncDefine &&
			node is not KeyAction) // TODO: Only KeyAction's which have scope.
		{
			this.writer.Write(';');
		}
	}

	public override void writeComment(string comment, int tabCount)
	{
		this.writer.WriteLine();
		this.writeTabs(tabCount);
		this.writer.Write("/* ");
		this.writer.Write(comment);
		this.writer.Write(" */");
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
		if (scope.owner is Module)
		{
			this.writeScopeNodes(scope, -1);
		}
		else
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
	}

	public override void writeModule(Module module, int tabCount)
	{
		if (module.definition is SourceScope scope && scope.sourceFiles.Count > 0)
		{
			//this.printSources(scope, tabCount);
			foreach (var source in scope.sourceFiles)
			{
				this.writeComment(source.name, tabCount);
			}
		}

		this.writer.WriteLine();
		this.writeTabs(tabCount);
		this.writer.Write("/* the ");
		//if (module.meToken != null) this.writer.Write("me.");
		this.writePath(module, '_');
		this.writer.Write(" */");

		if (module.definition != null)
		{
			this.writeDefinition(module.definition, -1);
		}
	}

	public override void writeTypeDefine(TypeDefine typeDef, int tabCount)
	{
		this.writer.Write("struct ");

		//if (typeDef.meToken != null) this.writer.Write("me.");
		this.writePath(typeDef, '_');

		if (typeDef.typeName != null)
		{
			this.writer.Write(' ');
			this.writeTypeName(typeDef.typeName);
		}

		if (typeDef.definition != null && typeDef.definition is Scope scope)
		{
			this.writeTypeDefineVars(scope, tabCount);
			this.writeTypeDefineGlobalVars(scope, tabCount);
			this.writeScopeFuncDefines(scope, tabCount);
		}
	}

	private void writeTypeDefineVars(Scope scope, int tabCount)
	{
		this.writer.Write(" {");
		
		if (scope.varDefines != null)
		{
			tabCount++;
			foreach (var varDefine in scope.varDefines)
			{
				if (varDefine.meToken == null) continue;

				this.writer.WriteLine();
				this.writeTabs(tabCount);
				this.writeNode(varDefine, tabCount);
				this.writer.Write(';');
			}

			this.writer.WriteLine();
			this.writeTabs(tabCount - 1);
		}

		this.writer.Write("};");
	}

	private void writeTypeDefineGlobalVars(Scope scope, int tabCount)
	{
		if (scope.varDefines == null) return;

		foreach (var varDefine in scope.varDefines)
		{
			if (varDefine.meToken != null) continue;

			this.writer.WriteLine();
			this.writeTabs(tabCount);
			this.writeNode(varDefine, tabCount);
			this.writer.Write(';');
		}
	}

	public override void writeFuncDefine(FuncDefine funcDef, int tabCount)
	{
		if (funcDef.typeName != null)
		{
			this.writeTypeName(funcDef.typeName);
			this.writer.Write(' ');
		}
		else this.writer.Write("void ");

		this.writePath(funcDef, '_');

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

		if (funcDef.definition != null)
		{
			this.writeDefinition(funcDef.definition, tabCount);
		}
	}

	public override void writeVarDefine(VarDefine varDef, int tabCount)
	{
		if (varDef.typeName != null)
		{
			this.writeTypeName(varDef.typeName);
			this.writer.Write(' ');
		}
		else this.writer.Write("ERROR ");

		if (varDef.meToken != null)
		{
			this.writeToken(varDef.nameToken);
		}
		else
		{
			if (varDef.parentDefine is FuncDefine)
			{
				this.writeToken(varDef.nameToken);
			}
			else
			{
				this.writePath(varDef, '_');
			}

			if (varDef.definition != null)
			{
				this.writeDefinition(varDef.definition, tabCount);
			}
		}

		//this.writer.Write(';');
	}

	public override void writeParameter(Parameter parameter)
	{
		if (parameter.typeName != null)
		{
			this.writeTypeName(parameter.typeName);
			this.writer.Write(' ');
		}

		this.writeToken(parameter.nameToken);
	}

	public override void writeName(Name name)
	{
		if (name.token.kind == Token.Kind.MeKeyword)
		{
			this.writer.Write("me");
			return;
		}

		if (name.define != null)
		{
			if (name is TypeName)
			{
				this.writePath(name.define, '_');
			}
			else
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
			//this.writer.Write('[');
			this.writer.Write("__");
			for (int i = 0; i < typeName.generics.Count; ++i)
			{
				if (i != 0) this.writer.Write("__");
				this.writeTypeName(typeName.generics[i]);
			}
			//this.writer.Write(']');
		}

		if (typeName.typeMarkToken != null)
		{
			switch (typeName.typeMarkToken?.kind)
			{
				case Token.Kind.MultiplyOperator: this.writer.Write("*"); break;
				case Token.Kind.QuestionMark: this.writer.Write("*"); break;
				case Token.Kind.ExclamationMark: this.writer.Write("*"); break;
			}
		}
	}

	public override void writeCall(Call call)
	{
		this.writeName(call);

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
			this.writer.Write('(');
			this.writeNode(ifAction.condition);
			this.writer.Write(')');
		}

		this.writeScope(ifAction.definition, tabCount);
	}

	public override void writeElseAction(ElseAction elseAction, int tabCount)
	{
		this.writer.Write("else ");

		if (elseAction.condition != null)
		{
			this.writer.Write("if (");
			this.writeNode(elseAction.condition);
			this.writer.Write(')');
		}

		this.writeScope(elseAction.definition, tabCount);
	}
}
