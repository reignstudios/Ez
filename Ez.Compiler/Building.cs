namespace Ez.Compiler;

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

	public void printContext(Context context, int tabCount)
	{
		if (context.statements != null)
		{
			tabCount++;
			foreach (var statement in context.statements)
			{
				Compiler.printTabs(tabCount);
				this.printStatement(statement, tabCount);
				Console.WriteLine();
			}
		}
	}

	private void printSources(SourceDefine define, int tabCount)
	{
		if (define.sources.Count > 0)
		{
			tabCount++;
			foreach (var s in define.sources)
			{
				Compiler.printTabs(tabCount);
				Console.Write("# ");
				Console.WriteLine(s.name);
			}
		}
	}

	public void printSourceDefine(SourceDefine define, int tabCount)
	{
		if (define.sources.Count > 0 || define.statements?.Count > 0)
		{
			Console.WriteLine(" {");

			this.printSources(define, tabCount);
			this.printContext(define, tabCount);

			Compiler.printTabs(tabCount);
			Console.Write('}');
		}
		else
		{
			Console.Write(" {}");
		}
	}

	public void printModule(Module module, int tabCount)
	{
		Console.Write("the ");
		if (module.meToken != null) Console.Write("me.");
		module.nameToken.write();

		this.printSourceDefine(module, tabCount);
	}

	public void printTypeDef(TypeDef typeDef, int tabCount)
	{
		Console.Write("type ");
		if (typeDef.meToken != null) Console.Write("me.");
		typeDef.nameToken.write();
		if (typeDef.typeName != null)
		{
			//Console.Write(' ');
			Console.Write(": ");
			this.printTypeName(typeDef.typeName);
		}

		this.printSourceDefine(typeDef, tabCount);
	}

	public void printFuncDef(FuncDef funcDef, int tabCount)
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
				this.printParamDef(funcDef.parameters[i]);
			}
		}
		Console.Write(')');
		if (funcDef.typeName != null)
		{
			//Console.Write(' ');
			Console.Write(": ");
			this.printTypeName(funcDef.typeName);
		}
		Console.WriteLine(" {");

		this.printContext(funcDef, tabCount);

		Compiler.printTabs(tabCount);
		Console.Write('}');
	}

	public void printVarDef(VarDef varDef)
	{
		Console.Write("var ");

		if (varDef.meToken != null) Console.Write("me.");
		varDef.nameToken.write();

		if (varDef.typeName != null)
		{
			//Console.Write(' ');
			Console.Write(": ");
			this.printTypeName(varDef.typeName);
		}

		if (varDef.assignment != null)
		{
			Console.Write(" = ");
			this.printStatement(varDef.assignment);
		}
	}

	public void printName(Name name)
	{
		name.token.write();
	}

	public void printTypeName(TypeName typeName)
	{
		this.printName(typeName);

		if (typeName.parameters != null)
		{
			Console.Write('[');
			for (int i = 0; i < typeName.parameters.Count; ++i)
			{
				if (i != 0) Console.Write(", ");
				this.printTypeName(typeName.parameters[i]);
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

	public void printParamDef(ParamDef paramDef)
	{
		this.printName(paramDef);

		if (paramDef.typeName != null)
		{
			//Console.Write(' ');
			Console.Write(": ");
			this.printTypeName(paramDef.typeName);
		}
	}

	public void printFuncCall(FuncCall funcCall)
	{
		this.printName(funcCall);
		Console.Write('(');
		if (funcCall.parameters != null)
		{
			for (int i = 0; i < funcCall.parameters.Count; ++i)
			{
				if (i != 0) Console.Write(", ");
				this.printStatement(funcCall.parameters[i]);
			}
		}
		Console.Write(')');
	}

	public void printOperator(Operator oper)
	{
		this.printStatement(oper.statementA);
		Console.Write(' ');
		oper.token.write();
		Console.Write(' ');
		this.printStatement(oper.statementB);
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
					case Token.Kind.CommaOpeartor: Console.Write(','); break;
				}
			}
			this.printStatement(item.statement);
		}
		//Console.Write('`');
	}

	public void printIfAction(IfAction ifAction, int tabCount)
	{
		Console.Write("if ");
		if (ifAction.condition != null)
		{
			this.printStatement(ifAction.condition);
			Console.Write(' ');
		}
		Console.WriteLine('{');

		this.printContext(ifAction, tabCount);

		Compiler.printTabs(tabCount);
		Console.Write('}');
	}

	public void printElseAction(ElseAction elseAction, int tabCount)
	{
		Console.Write("else ");
		if (elseAction.condition != null)
		{
			this.printStatement(elseAction.condition);
			Console.Write(' ');
		}
		Console.WriteLine('{');

		this.printContext(elseAction, tabCount);

		Compiler.printTabs(tabCount);
		Console.Write('}');
	}

	public void printStatement(Statement statement, int tabCount = 0)
	{
		if (statement is Module module) this.printModule(module, tabCount);
		else if (statement is TypeDef typeDef) this.printTypeDef(typeDef, tabCount);
		else if (statement is FuncDef funcDef) this.printFuncDef(funcDef, tabCount);
		else if (statement is VarDef varDef) this.printVarDef(varDef);

		else if (statement is ParamDef paramDef) this.printParamDef(paramDef);
		else if (statement is FuncCall funcCall) this.printFuncCall(funcCall);
		else if (statement is TypeName typeName) this.printTypeName(typeName);
		else if (statement is Name name) this.printName(name);

		else if (statement is Operator oper) this.printOperator(oper);

		else if (statement is Literal literal) this.printLiteral(literal);

		else if (statement is Sequence sequence) this.printSequence(sequence);

		else if (statement is IfAction ifAction) this.printIfAction(ifAction, tabCount);
		else if (statement is ElseAction elseAction) this.printElseAction(elseAction, tabCount);
	}
}
