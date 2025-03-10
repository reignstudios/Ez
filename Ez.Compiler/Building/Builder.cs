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

	public Builder(string cachePath, Module module, Mode mode = Mode.Compile)
	{
		this.writeFile(cachePath, module, mode);
	}

	protected abstract void writeFile(string cachePath, Module module, Mode mode);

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

	public void writePath(NamedNode named, char separator = '_')
	{
		void writeMe()
		{
			this.writer.Write("me");
			this.writer.Write(separator);
		}

		void writeFrom(NamedNode n)
		{
			if (n.ownDefine != null && n.ownDefine is not Package)
			{
				writeFrom(n.ownDefine);
				this.writer.Write(separator);
			}

			if (n.meToken != null) writeMe();
			this.writeToken(n.nameToken);
		}

		if (named.ownDefine != null && named.ownDefine is not Package)
		{
			writeFrom(named.ownDefine);
			this.writer.Write(separator);
		}

		if (named.meToken != null) writeMe();
		this.writeToken(named.nameToken);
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

	protected void writeExtern(ExternAttribute externAttr)
	{
		//if (token.kind != Token.Kind.TextLiteral) return;
		var insideToken = externAttr.nameLiteral.token;
		insideToken.index += 1;
		insideToken.last -= 1;
		this.writeToken(insideToken);
	}

	// ---

	public void writeNode(Node node, int tabCount = 0)
	{
		if (node is Module module) this.writeModule(module, tabCount);
		else if (node is TypeDefine typeDef) this.writeTypeDefine(typeDef, tabCount);
		else if (node is FuncDefine funcDef) this.writeFuncDefine(funcDef, tabCount);

		else if (node is VarDefine varDef) this.writeVarDefine(varDef, tabCount);
		else if (node is Parameter param) this.writeParameter(param);

		else if (node is Call call) this.writeCall(call);
		else if (node is TypeName typeName) this.writeTypeName(typeName);
		else if (node is Name name) this.writeName(name);

		else if (node is Operator oper) this.writeOperator(oper);

		else if (node is Literal literal) this.writeLiteral(literal);

		//else if (node is Sequence sequence) this.writeSequence(sequence);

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

	public void writeTypeNode(Node typeNode, bool forcePointer = false)
	{
		var typeName = TypeName.fromTypeNode(typeNode);
		if (typeName != null)
		{
			this.writeTypeName(typeName);

			// HACK: Override force-pointer if we're dealing with an extern definition. ------------------------------------ //
			if (typeName.define is NamedNode typeDefineNamed && typeDefineNamed.getExternAttribute() != null)
			{
				forcePointer = false;
			}
			// ------------------------------------------------------------------------------------------------------------- //

			if (forcePointer || typeName.typeMarkToken != null)
			{
				this.writer.Write("*");
			}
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
