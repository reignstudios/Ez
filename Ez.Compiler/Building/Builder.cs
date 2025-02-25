namespace Ez;

using System;
using System.IO;

public abstract class Builder
{
	public enum Mode
	{
		Compile,
		Console
	}

	internal StreamWriter writer;

	public Builder(string cachePath/*, Package package*/, Module module, Mode mode = Mode.Compile)
	{
		this.writeFile(cachePath/*, package*/, module, mode);
		this.buildFile(cachePath/*, package*/, module, mode);
	}

	protected abstract void writeFile(string cachePath/*, Package package*/, Module module, Mode mode);
	protected abstract void buildFile(string cachePath/*, Package package*/, Module module, Mode mode);

	// ---

	internal void writeTabs(int tabCount)
	{
		for (int i = 0; i < tabCount; i++)
		{
			this.writer.Write('\t');
			//this.writer.Write("    ");
		}
	}

	// ---

	public void writePath(KeyDefine define, char separator = '.')
	{
		void writeMe()
		{
			this.writer.Write("me");
			this.writer.Write(separator);
		}

		void writeFrom(KeyDefine def)
		{
			if (def.ownDefine != null)
			{
				writeFrom(def.ownDefine);
				this.writer.Write(separator);
			}

			if (def.meToken != null) writeMe();
			this.writeToken(def.nameToken);
		}

		if (define.ownDefine != null)
		{
			writeFrom(define.ownDefine);
			this.writer.Write(separator);
		}

		if (define.meToken != null) writeMe();
		this.writeToken(define.nameToken);
	}

	//public void writePath(NamedNode named, char separator = '.')
	//{
	//	void writeFrom(Scope scope)
	//	{
	//		var scopeOwnerScope = scope.owner?.scope;
	//		var scopeOwnerNamed = scope.ownerNamed();

	//		if (scopeOwnerScope != null)
	//		{
	//			writeFrom(scopeOwnerScope);
	//			this.writer.Write(separator);
	//		}

	//		if (scopeOwnerNamed != null)
	//		{
	//			this.writeToken(scopeOwnerNamed.nameToken);
	//		}
	//	}

	//	if (named.scope != null)
	//	{
	//		writeFrom(named.scope);
	//		this.writer.Write(separator);
	//	}

	//	this.writeToken(named.nameToken);
	//}

	// ---

	protected void writeToken(Token token)
	{
		var tokenSpan = token.source.text.AsSpan(token.index, token.length);
		foreach (var c in tokenSpan) this.writer.Write(c);
	}

	protected void writeExportToken(Token token)
	{
		//if (token.kind != Token.Kind.TextLiteral) return;
		var insideToken = token;
		insideToken.index += 1;
		insideToken.last -= 1;
		this.writeToken(insideToken);
	}

	// ---

	public void writeNode(Node node, int tabCount = 0)
	{
		if (node is Module module) this.writeModule(module, tabCount);
		else if (node is VarDefine varDef) this.writeVarDefine(varDef, tabCount);
		else if (node is TypeDefine typeDef) this.writeTypeDefine(typeDef, tabCount);
		else if (node is FuncDefine funcDef) this.writeFuncDefine(funcDef, tabCount);
		else if (node is Parameter param) this.writeParameter(param);

		else if (node is Call call) this.writeCall(call);
		else if (node is TypeName typeName) this.writeTypeName(typeName);
		else if (node is Name name) this.writeName(name);

		else if (node is Operator oper) this.writeOperator(oper);

		else if (node is Literal literal) this.writeLiteral(literal);

		else if (node is Sequence sequence) this.writeSequence(sequence);

		else if (node is IfAction ifAction) this.writeIfAction(ifAction, tabCount);
		else if (node is ElseAction elseAction) this.writeElseAction(elseAction, tabCount);
		else if (node is ReturnAction returnAction) this.writeReturnAction(returnAction, tabCount);
	}

	public void writeScopeNodes(Scope scope, int tabCount)
	{
		tabCount++;
		foreach (var node in scope.nodes)
		{
			if (node is Module) continue; // Skip modules as they are recursively written to individual files.

			this.writer.WriteLine();
			this.writeTabs(tabCount);
			
			this.writeNode(node, tabCount);
			this.writeEndLine(node);
		}
	}

	public void writeScopeTypeDefines(Scope scope, int tabCount)
	{
		if (scope.typeDefines == null) return;

		foreach (var typeDefine in scope.typeDefines)
		{
			this.writer.WriteLine();
			this.writeTabs(tabCount);
			this.writeNode(typeDefine, tabCount);
		}
	}

	public void writeScopeFuncDefines(Scope scope, int tabCount)
	{
		if (scope.funcDefines == null) return;

		foreach (var funcDefine in scope.funcDefines)
		{
			this.writer.WriteLine();
			this.writeTabs(tabCount);
			this.writeNode(funcDefine, tabCount);
		}
	}

	// ---

	public virtual void writeSequence(Sequence sequence)
	{
		foreach (var item in sequence.items)
		{
			if (item.token != null) this.writer.Write('.');
			this.writeNode(item.node);
		}
	}

	// ---

	public virtual void writeEndLine(Node node) {} // Do nothing by default.

	public abstract void writeComment(string comment, int tabCount);

	public abstract void writeDefinition(Definition definition, int tabCount);
	public abstract void writeAssignment(Assignment assignment);
	public abstract void writeScope(Scope scope, int tabCount);

	public abstract void writeModule(Module module, int tabCount);
	public abstract void writeTypeDefine(TypeDefine typeDef, int tabCount);
	public abstract void writeFuncDefine(FuncDefine funcDef, int tabCount);
	public abstract void writeVarDefine(VarDefine varDef, int tabCount);
	public abstract void writeParameter(Parameter parameter);

	public abstract void writeName(Name name);
	public abstract void writeTypeName(TypeName typeName);
	public abstract void writeCall(Call call);

	public abstract void writeOperator(Operator oper);
	public abstract void writeLiteral(Literal literal);

	public abstract void writeIfAction(IfAction ifAction, int tabCount);
	public abstract void writeElseAction(ElseAction elseAction, int tabCount);
	public abstract void writeReturnAction(ReturnAction returnAction, int tabCount);
}
