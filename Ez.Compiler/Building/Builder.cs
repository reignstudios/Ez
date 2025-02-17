namespace Ez;

using System;
using System.IO;

public abstract class Builder
{
	internal StreamWriter writer;

	public Builder(StreamWriter writer)
	{
		this.writer = writer;
	}

	// ---

	internal void printTabs(int tabCount)
	{
		for (int i = 0; i < tabCount; i++)
		{
			this.writer.Write('\t');
			//this.writer.Write("    ");
		}
	}

	// ---

	public void writePath(NamedNode named, char separator = '_')
	{
		void writeFrom(Scope scope)
		{
			var scopeOwnerScope = scope.owner?.scope;
			var scopeOwnerNamed = scope.ownerNamed();

			if (scopeOwnerScope != null)
			{
				writeFrom(scopeOwnerScope);
				this.writer.Write(separator);
			}

			if (scopeOwnerNamed != null)
			{
				this.printToken(scopeOwnerNamed.nameToken);
			}
		}

		if (named.scope != null)
		{
			writeFrom(named.scope);
			this.writer.Write(separator);
		}

		this.printToken(named.nameToken);
	}

	// ---

	protected void printToken(Token token)
	{
		var tokenSpan = token.source.text.AsSpan(token.index, token.length);
		foreach (var c in tokenSpan) this.writer.Write(c);
	}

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
			if (node is Module) continue; // Skip modules as they are recursively written to individual files.

			this.writer.WriteLine();
			this.printTabs(tabCount);
			
			this.printNode(node, tabCount);
			this.printEndLine(node);
		}
	}

	public void printScopeTypeDefines(Scope scope, int tabCount)
	{
		if (scope.typeDefines == null) return;

		foreach (var typeDefine in scope.typeDefines)
		{
			this.writer.WriteLine();
			this.printTabs(tabCount);
			this.printNode(typeDefine, tabCount);
		}
	}

	public void printScopeFuncDefines(Scope scope, int tabCount)
	{
		if (scope.funcDefines == null) return;

		foreach (var funcDefine in scope.funcDefines)
		{
			this.writer.WriteLine();
			this.printTabs(tabCount);
			this.printNode(funcDefine, tabCount);
		}
	}

	public void printSequence(Sequence sequence)
	{
		foreach (var item in sequence.items)
		{
			if (item.token != null) this.writer.Write('.');
			this.printNode(item.node);
		}
	}

	// ---

	public virtual void printEndLine(Node node) {} // Do nothing by default.

	public abstract void printComment(string comment, int tabCount);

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
