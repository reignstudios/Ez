namespace Ez;

using System;

public abstract class Builder
{
	internal static void printTabs(int tabCount)
	{
		for (int i = 0; i < tabCount; i++)
		{
			//Console.Write('\t');
			Console.Write("    ");
		}
	}

	// ---

	public void printPackage(Package package, int tabCount = 0)
	{
		Console.Write(package.name);
		Console.WriteLine(" {");

		if (package.modules != null)
		{
			tabCount++;
			foreach (var module in package.modules)
			{
				printTabs(tabCount);
				this.printModule(module, tabCount);
				Console.WriteLine();
			}
		}

		Console.WriteLine('}');
	}

	// ---

	public void printNode(Node node, int tabCount = 0)
	{
		if (node is Module module) this.printModule(module, tabCount);
		else if (node is VarDefine varDef) this.printVarDefine(varDef, tabCount);
		else if (node is TypeDefine typeDef) this.printTypeDefine(typeDef, tabCount);
		else if (node is FuncDefine funcDef) this.printFuncDefine(funcDef, tabCount);
		else if (node is Parameter param) this.printParameter(param);

		else if (node is Call call) this.printCall(call);
		else if (node is TypeName typeName) this.printTypeName(typeName);
		else if (node is Name name) this.printName(name);

		else if (node is Operator oper) this.printOperator(oper);

		else if (node is Literal literal) this.printLiteral(literal);

		else if (node is Sequence sequence) this.printSequence(sequence);

		else if (node is IfAction ifAction) this.printIfAction(ifAction, tabCount);
		else if (node is ElseAction elseAction) this.printElseAction(elseAction, tabCount);
	}

	public void printScopeNodes(Scope scope, int tabCount)
	{
		tabCount++;
		foreach (var node in scope.nodes)
		{
			printTabs(tabCount);
			this.printNode(node, tabCount);
			this.printEndLine();
		}
	}

	public void printScopeTypeDefines(Scope scope, int tabCount)
	{
		if (scope.typeDefines == null) return;

		//tabCount++;
		foreach (var typeDefine in scope.typeDefines)
		{
			printTabs(tabCount);
			this.printNode(typeDefine, tabCount);
			Console.WriteLine();
		}
	}

	public void printScopeFuncDefines(Scope scope, int tabCount)
	{
		if (scope.funcDefines == null) return;

		//tabCount++;
		foreach (var funcDefine in scope.funcDefines)
		{
			printTabs(tabCount);
			this.printNode(funcDefine, tabCount);
			Console.WriteLine();
		}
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

	// ---

	public virtual void printEndLine()
	{
		Console.WriteLine();
	}

	public abstract void printComment(string comment);

	public abstract void printDefinition(Definition definition, int tabCount);
	public abstract void printAssignment(Assignment assignment);
	public abstract void printScope(Scope scope, int tabCount);

	public abstract void printModule(Module module, int tabCount);
	public abstract void printTypeDefine(TypeDefine typeDef, int tabCount);
	public abstract void printFuncDefine(FuncDefine funcDef, int tabCount);
	public abstract void printVarDefine(VarDefine varDef, int tabCount);
	public abstract void printParameter(Parameter parameter);

	public abstract void printName(Name name);
	public abstract void printTypeName(TypeName typeName);
	public abstract void printCall(Call call);

	public abstract void printOperator(Operator oper);
	public abstract void printLiteral(Literal literal);

	public abstract void printIfAction(IfAction ifAction, int tabCount);
	public abstract void printElseAction(ElseAction elseAction, int tabCount);
}
