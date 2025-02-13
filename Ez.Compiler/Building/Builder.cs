namespace Ez;

using System;

public struct Builder
{
	public void printPackage(Package package, int tabCount = 0)
	{
		Console.Write(package.name);
		Console.WriteLine(" {");

		if (package.modules != null)
		{
			tabCount++;
			foreach (var module in package.modules)
			{
				Compiler.printTabs(tabCount);
				this.printModule(module, tabCount);
				Console.WriteLine();
			}
		}

		Console.WriteLine('}');
	}

	// ---

	public void printDefinition(Definition definition, int tabCount)
	{
		if (definition is Assignment assignment)
		{
			this.printAssignment(assignment);
		}
		else if (definition is LocalScope localScope)
		{
			this.printLocalScope(localScope, tabCount);
		}
		else if (definition is SourceScope sourceScope)
		{
			this.printSourceScope(sourceScope, tabCount);
		}
		else if (definition is Scope scope)
		{
			Console.WriteLine(" {");

			this.printScope(scope, tabCount);

			Compiler.printTabs(tabCount);
			Console.Write('}');
		}
	}

	public void printAssignment(Assignment assignment)
	{
		Console.Write(" = ");
		this.printNode(assignment.node);
	}

	public void printScope(Scope scope, int tabCount)
	{
		tabCount++;
		foreach (var line in scope.lines)
		{
			Compiler.printTabs(tabCount);
			this.printNode(line.node, tabCount);
			Console.WriteLine();
		}
	}

	public void printLocalScope(LocalScope scope, int tabCount)
	{
		if (scope.lines.Count > 0)
		{
			Console.WriteLine(" {");

			this.printScope(scope, tabCount);

			Compiler.printTabs(tabCount);
			Console.Write('}');
		}
		else
		{
			Console.Write(" {}");
		}
	}

	private void printSources(SourceScope scope, int tabCount)
	{
		if (scope.sourceFiles.Count > 0)
		{
			tabCount++;
			foreach (var source in scope.sourceFiles)
			{
				Compiler.printTabs(tabCount);
				Console.Write("# ");
				Console.WriteLine(source.name);
			}
		}
	}

	public void printSourceScope(SourceScope scope, int tabCount)
	{
		if (scope.lines.Count > 0 || scope.sourceFiles.Count > 0)
		{
			Console.WriteLine(" {");

			this.printSources(scope, tabCount);
			this.printScope(scope, tabCount);

			Compiler.printTabs(tabCount);
			Console.Write('}');
		}
		else
		{
			Console.Write(" {}");
		}
	}

	// ---

	public void printModule(Module module, int tabCount)
	{
		Console.Write("the ");
		if (module.meToken != null) Console.Write("me.");
		module.nameToken.write();

		if (module.definition != null)
		{
			this.printDefinition(module.definition, tabCount);
		}
	}

	public void printTypeDef(TypeDefine typeDef, int tabCount)
	{
		Console.Write("type ");
		if (typeDef.meToken != null) Console.Write("me.");
		typeDef.nameToken.write();
		if (typeDef.typeName != null)
		{
			Console.Write(' ');
			//Console.Write(": ");
			this.printTypeName(typeDef.typeName);
		}

		if (typeDef.definition != null)
		{
			this.printDefinition(typeDef.definition, tabCount);
		}
	}

	public void printFuncDef(FuncDefine funcDef, int tabCount)
	{
		Console.Write("func ");
		if (funcDef.meToken != null) Console.Write("me.");
		funcDef.nameToken.write();
		Console.Write('(');
		if (funcDef.parameters != null)
		{
			for (int i = 0; i < funcDef.parameters.Count; ++i)
			{
				if (i != 0) Console.Write(", ");
				this.printFuncDefParameter(funcDef.parameters[i]);
			}
		}
		Console.Write(')');
		if (funcDef.typeName != null)
		{
			Console.Write(' ');
			//Console.Write(": ");
			this.printTypeName(funcDef.typeName);
		}
		//Console.WriteLine(" {");

		if (funcDef.definition != null)
		{
			this.printDefinition(funcDef.definition, tabCount);
		}

		//Compiler.printTabs(tabCount);
		//Console.Write('}');
	}

	public void printVarDef(VarDefine varDef, int tabCount)
	{
		Console.Write("var ");

		if (varDef.meToken != null) Console.Write("me.");
		varDef.nameToken.write();

		if (varDef.typeName != null)
		{
			Console.Write(' ');
			//Console.Write(": ");
			this.printTypeName(varDef.typeName);
		}

		if (varDef.definition != null)
		{
			this.printDefinition(varDef.definition, tabCount);
		}
	}

	public void printName(Name name)
	{
		name.token.write();
	}

	public void printTypeName(TypeName typeName)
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
				case Token.Kind.QuestionMark: Console.Write("?"); break;
				case Token.Kind.ExclamationMark: Console.Write("!"); break;
			}
		}
	}

	public void printFuncDefParameter(FuncDefine.Parammeter parameter)
	{
		parameter.nameToken.write();

		if (parameter.typeName != null)
		{
			Console.Write(' ');
			//Console.Write(": ");
			this.printTypeName(parameter.typeName);
		}
	}

	public void printCall(Call call)
	{
		this.printName(call);
		Console.Write('(');
		if (call.parameters != null)
		{
			for (int i = 0; i < call.parameters.Count; ++i)
			{
				if (i != 0) Console.Write(", ");
				this.printNode(call.parameters[i]);
			}
		}
		Console.Write(')');
	}

	public void printOperator(Operator oper)
	{
		this.printNode(oper.nodeA);
		Console.Write(' ');
		oper.token.write();
		Console.Write(' ');
		this.printNode(oper.nodeB);
	}

	public void printLiteral(Literal literal)
	{
		literal.token.write();
	}

	public void printSequence(Sequence sequence)
	{
		//Console.Write('`');
		foreach (var item in sequence.items)
		{
			if (item.token != null)
			{
				switch (item.token?.kind)
				{
					case Token.Kind.DotOperator: Console.Write('.'); break;
					case Token.Kind.CommaOperator: Console.Write(','); break;
				}
			}
			this.printNode(item.node);
		}
		//Console.Write('`');
	}

	public void printIfAction(IfAction ifAction, int tabCount)
	{
		Console.Write("if ");
		if (ifAction.condition != null)
		{
			this.printNode(ifAction.condition);
			Console.Write(' ');
		}
		
		this.printLocalScope(ifAction.scope, tabCount);
	}

	public void printElseAction(ElseAction elseAction, int tabCount)
	{
		Console.Write("else ");
		if (elseAction.condition != null)
		{
			this.printNode(elseAction.condition);
			Console.Write(' ');
		}

		this.printLocalScope(elseAction.scope, tabCount);
	}

	public void printNode(Node node, int tabCount = 0)
	{
		if (node is Module module) this.printModule(module, tabCount);
		else if (node is VarDefine varDef) this.printVarDef(varDef, tabCount);
		else if (node is TypeDefine typeDef) this.printTypeDef(typeDef, tabCount);
		else if (node is FuncDefine funcDef) this.printFuncDef(funcDef, tabCount);
		else if (node is FuncDefine.Parammeter param) this.printFuncDefParameter(param);

		else if (node is Call call) this.printCall(call);
		else if (node is TypeName typeName) this.printTypeName(typeName);
		else if (node is Name name) this.printName(name);

		else if (node is Operator oper) this.printOperator(oper);

		else if (node is Literal literal) this.printLiteral(literal);

		else if (node is Sequence sequence) this.printSequence(sequence);

		else if (node is IfAction ifAction) this.printIfAction(ifAction, tabCount);
		else if (node is ElseAction elseAction) this.printElseAction(elseAction, tabCount);
	}
}
