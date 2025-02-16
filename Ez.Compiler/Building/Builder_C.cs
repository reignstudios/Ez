namespace Ez;

using System;

public class Builder_C : Builder
{
	public override void printComment(string comment)
	{
		Console.Write("// ");
		Console.WriteLine(comment);
	}

	// ---

	public override void printEndLine()
	{
		Console.WriteLine(';');
	}

	public override void printDefinition(Definition definition, int tabCount)
	{
		if (definition is Assignment assignment) this.printAssignment(assignment);
		//else if (definition is LocalScope localScope) this.printLocalScope(localScope, tabCount);
		//else if (definition is SourceScope sourceScope) this.printSourceScope(sourceScope, tabCount);
		else if (definition is Scope scope) this.printScope(scope, tabCount);
	}

	public override void printAssignment(Assignment assignment)
	{
		Console.Write(" = ");
		this.printNode(assignment.node);
	}

	public override void printScope(Scope scope, int tabCount)
	{
		if (scope.nodes.Count > 0)
		{
			Console.WriteLine(" {");

			this.printScopeNodes(scope, tabCount);

			printTabs(tabCount);
			Console.Write('}');
		}
		else
		{
			Console.Write(" {}");
		}
	}

	public override void printModule(Module module, int tabCount)
	{
		if (module.definition is SourceScope scope && scope.sourceFiles.Count > 0)
		{
			//this.printSources(scope, tabCount);
			foreach (var source in scope.sourceFiles)
			{
				this.printComment(source.name);
				//printTabs(tabCount);
			}
		}

		//Console.Write("// the ");
		////if (module.meToken != null) Console.Write("me.");
		//module.writePath('_');

		if (module.definition != null)
		{
			Console.WriteLine();
			this.printDefinition(module.definition, 0);
		}
	}

	public override void printTypeDefine(TypeDefine typeDef, int tabCount)
	{
		Console.Write("struct ");

		//if (typeDef.meToken != null) Console.Write("me.");
		typeDef.writePath('_');

		if (typeDef.typeName != null)
		{
			Console.Write(' ');
			this.printTypeName(typeDef.typeName);
		}

		if (typeDef.definition != null && typeDef.definition is Scope scope)
		{
			Console.WriteLine(" {");
			this.printTypeDefineVars(scope, tabCount);
			printTabs(tabCount);
			Console.WriteLine('}');

			this.printTypeDefineGlobalVars(scope, tabCount);
			this.printScopeFuncDefines(scope, tabCount);
		}
	}

	private void printTypeDefineVars(Scope scope, int tabCount)
	{
		if (scope.varDefines == null)
		{
			// TODO: Error
			return;
		}

		tabCount++;
		foreach (var varDefine in scope.varDefines)
		{
			if (varDefine.meToken == null) continue;

			printTabs(tabCount);
			this.printNode(varDefine, tabCount);
			this.printEndLine();
		}
	}

	private void printTypeDefineGlobalVars(Scope scope, int tabCount)
	{
		if (scope.varDefines == null)
		{
			// TODO: Error
			return;
		}

		foreach (var varDefine in scope.varDefines)
		{
			if (varDefine.meToken != null) continue;

			printTabs(tabCount);
			this.printNode(varDefine, tabCount);
			this.printEndLine();
		}
	}

	public override void printFuncDefine(FuncDefine funcDef, int tabCount)
	{
		if (funcDef.typeName != null)
		{
			this.printTypeName(funcDef.typeName);
			Console.Write(' ');
		}
		else Console.Write("void ");

		funcDef.writePath('_');

		Console.Write('(');
		if (funcDef.parameters != null)
		{
			for (int i = 0; i < funcDef.parameters.Count; ++i)
			{
				if (i != 0) Console.Write(", ");
				this.printParameter(funcDef.parameters[i]);
			}
		}
		Console.Write(')');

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
			Console.Write(' ');
		}
		else Console.Write("ERROR ");

		if (varDef.meToken != null) varDef.nameToken.write();
		else varDef.writePath('_');

		if (varDef.definition != null)
		{
			this.printDefinition(varDef.definition, tabCount);
		}
	}

	public override void printParameter(Parameter parameter)
	{
		if (parameter.typeName != null)
		{
			this.printTypeName(parameter.typeName);
			Console.Write(' ');
		}

		parameter.nameToken.write();
	}

	public override void printName(Name name)
	{
		if (name.token.kind == Token.Kind.MeKeyword)
		{
			Console.Write("me");
			return;
		}

		if (name.define != null)
		{
			if (name is TypeName)
			{
				name.define.writePath('_');
			}
			else
			{
				name.define.nameToken.write();
			}
		}
		else
		{
			Console.Write('`');
			name.token.write();
			Console.Write('`');
		}
	}

	public override void printTypeName(TypeName typeName)
	{
		this.printName(typeName);

		if (typeName.generics != null)
		{
			Console.Write('[');
			for (int i = 0; i < typeName.generics.Count; ++i)
			{
				if (i != 0) Console.Write(", ");
				this.printTypeName(typeName.generics[i]);
			}
			Console.Write(']');
		}

		if (typeName.typeMarkToken != null)
		{
			switch (typeName.typeMarkToken?.kind)
			{
				case Token.Kind.MultiplyOperator: Console.Write("*"); break;
				case Token.Kind.QuestionMark: Console.Write("*"); break;
				case Token.Kind.ExclamationMark: Console.Write("*"); break;
			}
		}
	}

	public override void printCall(Call call)
	{
		this.printName(call);

		Console.Write('(');
		if (call.arguments != null)
		{
			for (int i = 0; i < call.arguments.Count; ++i)
			{
				if (i != 0) Console.Write(", ");
				this.printNode(call.arguments[i]);
			}
		}
		Console.Write(')');
	}

	public override void printOperator(Operator oper)
	{
		this.printNode(oper.nodeA);

		Console.Write(' ');
		oper.token.write();
		Console.Write(' ');

		this.printNode(oper.nodeB);
	}

	public override void printLiteral(Literal literal)
	{
		literal.token.write();
	}

	public override void printIfAction(IfAction ifAction, int tabCount)
	{
		Console.Write("if ");

		if (ifAction.condition != null)
		{
			Console.Write("(");
			this.printNode(ifAction.condition);
			Console.Write(") ");
		}

		//this.printLocalScope(ifAction.definition, tabCount);
		this.printScope(ifAction.definition, tabCount);
	}

	public override void printElseAction(ElseAction elseAction, int tabCount)
	{
		Console.Write("else ");

		if (elseAction.condition != null)
		{
			Console.Write("if (");
			this.printNode(elseAction.condition);
			Console.Write(") ");
		}

		//this.printLocalScope(elseAction.definition, tabCount);
		this.printScope(elseAction.definition, tabCount);
	}
}
