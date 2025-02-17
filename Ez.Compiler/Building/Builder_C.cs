namespace Ez;

using System;
using System.IO;

public class Builder_C : Builder
{
	public Builder_C(StreamWriter writer) : base(writer)
	{ }

	// ---

	public override void printEndLine(Node node)
	{
		if (node is not Module &&
			node is not TypeDefine &&
			node is not FuncDefine &&
			node is not KeyAction) // TODO: Only KeyAction's which have scope.
		{
			this.writer.Write(';');
		}
	}

	public override void printComment(string comment, int tabCount)
	{
		this.writer.WriteLine();
		this.printTabs(tabCount);
		this.writer.Write("/* ");
		this.writer.Write(comment);
		this.writer.Write(" */");
	}

	// ---

	public override void printDefinition(Definition definition, int tabCount)
	{
		if (definition is Assignment assignment) this.printAssignment(assignment);
		//else if (definition is LocalScope localScope) this.printLocalScope(localScope, tabCount);
		//else if (definition is SourceScope sourceScope) this.printSourceScope(sourceScope, tabCount);
		else if (definition is Scope scope) this.printScope(scope, tabCount);
	}

	public override void printAssignment(Assignment assignment)
	{
		this.writer.Write(" = ");
		this.printNode(assignment.node);
	}

	public override void printScope(Scope scope, int tabCount)
	{
		if (scope.owner is Module)
		{
			this.printScopeNodes(scope, -1);
		}
		else
		{
			if (scope.nodes.Count > 0)
			{
				this.writer.Write(" {");
				this.printScopeNodes(scope, tabCount);
				this.writer.WriteLine();
				this.printTabs(tabCount);
				this.writer.Write('}');
			}
			else
			{
				this.writer.Write(" {}");
			}
		}
	}

	public override void printModule(Module module, int tabCount)
	{
		if (module.definition is SourceScope scope && scope.sourceFiles.Count > 0)
		{
			//this.printSources(scope, tabCount);
			foreach (var source in scope.sourceFiles)
			{
				this.printComment(source.name, tabCount);
			}
		}

		this.writer.WriteLine();
		this.printTabs(tabCount);
		this.writer.Write("/* the ");
		//if (module.meToken != null) this.writer.Write("me.");
		this.writePath(module);
		this.writer.Write(" */");

		if (module.definition != null)
		{
			this.printDefinition(module.definition, -1);
		}
	}

	public override void printTypeDefine(TypeDefine typeDef, int tabCount)
	{
		this.writer.Write("struct ");

		//if (typeDef.meToken != null) this.writer.Write("me.");
		this.writePath(typeDef);

		if (typeDef.typeName != null)
		{
			this.writer.Write(' ');
			this.printTypeName(typeDef.typeName);
		}

		if (typeDef.definition != null && typeDef.definition is Scope scope)
		{
			this.printTypeDefineVars(scope, tabCount);
			this.printTypeDefineGlobalVars(scope, tabCount);
			this.printScopeFuncDefines(scope, tabCount);
		}
	}

	private void printTypeDefineVars(Scope scope, int tabCount)
	{
		this.writer.Write(" {");
		
		if (scope.varDefines != null)
		{
			tabCount++;
			foreach (var varDefine in scope.varDefines)
			{
				if (varDefine.meToken == null) continue;

				this.writer.WriteLine();
				this.printTabs(tabCount);
				this.printNode(varDefine, tabCount);
				this.writer.Write(';');
			}

			this.writer.WriteLine();
			this.printTabs(tabCount - 1);
		}

		this.writer.Write("};");
	}

	private void printTypeDefineGlobalVars(Scope scope, int tabCount)
	{
		if (scope.varDefines == null) return;

		foreach (var varDefine in scope.varDefines)
		{
			if (varDefine.meToken != null) continue;

			this.writer.WriteLine();
			this.printTabs(tabCount);
			this.printNode(varDefine, tabCount);
			this.writer.Write(';');
		}
	}

	public override void printFuncDefine(FuncDefine funcDef, int tabCount)
	{
		if (funcDef.typeName != null)
		{
			this.printTypeName(funcDef.typeName);
			this.writer.Write(' ');
		}
		else this.writer.Write("void ");

		this.writePath(funcDef);

		this.writer.Write('(');
		if (funcDef.parameters != null)
		{
			for (int i = 0; i < funcDef.parameters.Count; ++i)
			{
				if (i != 0) this.writer.Write(", ");
				this.printParameter(funcDef.parameters[i]);
			}
		}
		this.writer.Write(')');

		if (funcDef.definition != null)
		{
			this.printDefinition(funcDef.definition, tabCount);
		}
	}

	public override void printVarDefine(VarDefine varDef, int tabCount)
	{
		if (varDef.typeName != null)
		{
			this.printTypeName(varDef.typeName);
			this.writer.Write(' ');
		}
		else this.writer.Write("ERROR ");

		if (varDef.meToken != null)
		{
			this.printToken(varDef.nameToken);
		}
		else
		{
			this.writePath(varDef);

			if (varDef.definition != null)
			{
				this.printDefinition(varDef.definition, tabCount);
			}
		}

		//this.writer.Write(';');
	}

	public override void printParameter(Parameter parameter)
	{
		if (parameter.typeName != null)
		{
			this.printTypeName(parameter.typeName);
			this.writer.Write(' ');
		}

		this.printToken(parameter.nameToken);
	}

	public override void printName(Name name)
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
				this.writePath(name.define);
			}
			else
			{
				this.printToken(name.define.nameToken);
			}
		}
		else
		{
			this.writer.Write('`');
			this.printToken(name.token);
			this.writer.Write('`');
		}
	}

	public override void printTypeName(TypeName typeName)
	{
		this.printName(typeName);

		if (typeName.generics != null)
		{
			//this.writer.Write('[');
			this.writer.Write("__");
			for (int i = 0; i < typeName.generics.Count; ++i)
			{
				if (i != 0) this.writer.Write("__");
				this.printTypeName(typeName.generics[i]);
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

	public override void printCall(Call call)
	{
		this.printName(call);

		this.writer.Write('(');
		if (call.arguments != null)
		{
			for (int i = 0; i < call.arguments.Count; ++i)
			{
				if (i != 0) this.writer.Write(", ");
				this.printNode(call.arguments[i]);
			}
		}
		this.writer.Write(')');
	}

	public override void printOperator(Operator oper)
	{
		this.printNode(oper.nodeA);

		this.writer.Write(' ');
		this.printToken(oper.token);
		this.writer.Write(' ');

		this.printNode(oper.nodeB);
	}

	public override void printLiteral(Literal literal)
	{
		this.printToken(literal.token);
	}

	public override void printIfAction(IfAction ifAction, int tabCount)
	{
		this.writer.Write("if ");

		if (ifAction.condition != null)
		{
			this.writer.Write('(');
			this.printNode(ifAction.condition);
			this.writer.Write(')');
		}

		//this.printLocalScope(ifAction.definition, tabCount);
		this.printScope(ifAction.definition, tabCount);
	}

	public override void printElseAction(ElseAction elseAction, int tabCount)
	{
		this.writer.Write("else ");

		if (elseAction.condition != null)
		{
			this.writer.Write("if (");
			this.printNode(elseAction.condition);
			this.writer.Write(')');
		}

		//this.printLocalScope(elseAction.definition, tabCount);
		this.printScope(elseAction.definition, tabCount);
	}
}
