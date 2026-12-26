namespace Ez;

using System;
using System.IO;

public abstract class Builder // TODO: Make this an `IBuilder` interface.
{
	public enum Mode
	{
		Compile,
		Console,
		Shader // Only the stages of a shader module, kept on the module as text.
	}

	public Builder(string cachePath, Module module, Mode mode = Mode.Compile)
	{
		this.writeFile(cachePath, module, mode);
	}

	protected abstract void writeFile(string cachePath, Module module, Mode mode);

	// ---

	internal static void writeTabs(StreamWriter writer, int tabCount)
	{
		for (int i = 0; i < tabCount; i++)
		{
			writer.Write('\t');
			//writer.Write("    ");
		}
	}

	// ---

	public void writePath(StreamWriter writer, NamedDefine named, char? separator = '_')
	{
		void writeMe()
		{
			writer.Write(separator);
			writer.Write("me");
			//writer.Write(separator);
		}

		void writeNameOrOper(Token nameToken)
		{
			switch (nameToken.kind)
			{
				case Token.Kind.None: break; // Constructor.

				case Token.Kind.LowerCaseWord:
				case Token.Kind.UpperCaseWord:
					this.writeToken(writer, nameToken);
					break;

				case Token.Kind.PlusOperator: writer.Write("_add"); break;
				case Token.Kind.MinusOperator: writer.Write("_sub"); break;
				case Token.Kind.MultiplyOperator: writer.Write("_mul"); break;
				case Token.Kind.DivideOperator: writer.Write("_div"); break;
				case Token.Kind.IsEqualOperator: writer.Write("_equal"); break;
				case Token.Kind.ArrayPtr: writer.Write("_index"); break;
				case Token.Kind.ArraySet: writer.Write("_index_set"); break;

				default:
					throw new Compiler.Error($"Invalid name token '{nameToken.kind}' - {nameToken.toError()}");
			}
		}

		void writeFrom(NamedDefine n)
		{
			if (n.ownDefine != null && n.ownDefine is not Package)
			{
				writeFrom(n.ownDefine);
				//writer.Write(separator);
			}

			if (n.meToken != null) writeMe();
			if (n.isVarOrFunc()) writer.Write(separator);
			writeNameOrOper(n.nameToken);
			this.writeGenericPathSuffix(writer, n);
		}

		//var isConstructor = (named.nameToken.kind == Token.Kind.MeKeyword);

		if (named.ownDefine != null && named.ownDefine is not Package)
		{
			writeFrom(named.ownDefine);
			//writer.Write(separator);
		}

		if (named.meToken != null) writeMe();
		//if (!isConstructor && named.meToken != null) writeMe(); // NOTE: Skip `me` keywords on constructors.

		if (named.isVarOrFunc()) writer.Write(separator);
		writeNameOrOper(named.nameToken);
		this.writeGenericPathSuffix(writer, named);
	}

	protected virtual void writeGenericPathSuffix(StreamWriter writer, NamedDefine named) { }

	//public void writePath(NamedNode named, char separator = '.')
	//{
	//	void writeFrom(Scope scope)
	//	{
	//		var scopeOwnerScope = scope.owner?.scope;
	//		var scopeOwnerNamed = scope.ownerNamed();

	//		if (scopeOwnerScope != null)
	//		{
	//			writeFrom(scopeOwnerScope);
	//			writer.Write(separator);
	//		}

	//		if (scopeOwnerNamed != null)
	//		{
	//			this.writeToken(scopeOwnerNamed.nameToken);
	//		}
	//	}

	//	if (named.scope != null)
	//	{
	//		writeFrom(named.scope);
	//		writer.Write(separator);
	//	}

	//	this.writeToken(named.nameToken);
	//}

	// ---

	protected void writeToken(StreamWriter writer, Token token)
	{
		var tokenSpan = token.source.text.AsSpan(token.index, token.length);
		foreach (var c in tokenSpan) writer.Write(c);
	}

	protected void writeExtern(StreamWriter writer, CAttribute externAttr)
	{
		//if (token.kind != Token.Kind.TextLiteral) return;
		var insideToken = externAttr.nameLiteral.token;
		insideToken.index += 1;
		insideToken.last -= 1;
		this.writeToken(writer, insideToken);
	}

	// ---

	public void writeNode(StreamWriter writer, Node node, DefineContext context, int tabCount = 0)
	{
		if (node is Module module) this.writeModule(writer, module, tabCount);
		else if (node is TypeDefine typeDef) this.writeTypeDefine(writer, typeDef, tabCount);
		else if (node is FuncDefine funcDef) this.writeFuncDefine(writer, funcDef, tabCount);

		else if (node is UsingDefine usingDef) this.writeUsingDefine(writer, usingDef, tabCount);
		else if (node is VarDefine varDef) this.writeVarDefine(writer, varDef, context, tabCount);
		else if (node is ParamDefine param) this.writeParamDefine(writer, param);

		else if (node is Call call) this.writeCall(writer, call, context);
		else if (node is Bracket bracket) this.writeBracket(writer, bracket);
		else if (node is Parentheses paren) this.writeParentheses(writer, paren, context);

		else if (node is TypeName typeName) this.writeTypeName(writer, typeName, context);
		else if (node is Name name) this.writeName(writer, name);

		else if (node is DotOperator dotOper) this.writeDotOperator(writer, dotOper, context);
		else if (node is UnaryOperator uniOper) this.writeUnaryOperator(writer, uniOper, context);
		else if (node is BinaryOperator biOper) this.writeBinaryOperator(writer, biOper, context);

		else if (node is Literal literal) this.writeLiteral(writer, literal);

		//else if (node is Sequence sequence) this.writeSequence(sequence);

		else if (node is IfAction ifAction) this.writeIfAction(writer, ifAction, tabCount);
		else if (node is ElseAction elseAction) this.writeElseAction(writer, elseAction, tabCount);
		else if (node is MatchAction matchAction) this.writeMatchAction(writer, matchAction, tabCount);
		else if (node is ForAction forAction) this.writeForAction(writer, forAction, tabCount);
		else if (node is AllAction allAction) this.writeAllAction(writer, allAction, tabCount);

		else if (node is BreakAction breakAction) this.writeBreakAction(writer, breakAction, tabCount);
		else if (node is ReturnAction returnAction) this.writeReturnAction(writer, returnAction, tabCount);
		else if (node is FatalAction fatalAction) this.writeFatalAction(writer, fatalAction, tabCount);
		else if (node is FailAction failAction) this.writeFailAction(writer, failAction, tabCount);
		else if (node is FailHandler failHandler) this.writeFailHandler(writer, failHandler, tabCount);
		else if (node is FaultAction faultAction) this.writeFaultAction(writer, faultAction, tabCount);
		else if (node is FaultHandler faultHandler) this.writeFaultHandler(writer, faultHandler, tabCount);

		else if (node is CopyAction copyAction) this.writeCopyAction(writer, copyAction, context);
		else if (node is TakeAction takeAction) this.writeTakeAction(writer, takeAction, context);
		else if (node is FreeAction freeAction) this.writeFreeAction(writer, freeAction, tabCount);
		else if (node is FreeScope freeScope) this.writeFreeScope(writer, freeScope, tabCount);

		else if (node is not ImplBlock) throw new Compiler.Error($"Unhandled node type: {node.GetType().Name}");
	}

	public void writeScopeNodes(StreamWriter writer, Scope ownScope, DefineContext context, int tabCount)
	{
		tabCount++;
		foreach (var node in ownScope.nodes)
		{
			if (node is Module) continue; // Skip modules as they are recursively written to individual files.
			if (node is ImplBlock) continue; // Its declarations are emitted separately.

			this.writeStatement(writer, node, context, tabCount);
		}
	}

	// ---

	public virtual void writeBracket(StreamWriter writer, Bracket bracket)
	{
		this.writeNode(writer, bracket.node, DefineContext.Function);

		writer.Write('[');

		if (bracket.arguments != null)
		{
			for (int i = 0; i < bracket.arguments.Length; ++i)
			{
				if (i != 0) writer.Write(", ");

				var argument = bracket.arguments[i];
				this.writeNode(writer, argument, DefineContext.Function);
			}
		}

		writer.Write(']');
	}

	// ---

	public abstract void writeComment(StreamWriter writer, string comment, int tabCount);
	public abstract void writeStatement(StreamWriter writer, Node node, DefineContext context, int tabCount);

	public abstract void writeDefinition(StreamWriter writer, Definition definition, NamedDefine namedDefine, DefineContext context, int tabCount);
	public abstract void writeAssignment(StreamWriter writer, Assignment assignment, NamedDefine namedDefine, DefineContext context);
	public abstract void writeScope(StreamWriter writer, Scope scope, DefineContext context, int tabCount);

	public abstract void writeModule(StreamWriter writer, Module module, int tabCount);
	public abstract void writeTypeDefine(StreamWriter writer, TypeDefine typeDef, int tabCount);
	public abstract void writeFuncDefine(StreamWriter writer, FuncDefine funcDef, int tabCount);

	public abstract void writeUsingDefine(StreamWriter writer, UsingDefine usingDef, int tabCount);
	public abstract void writeVarDefine(StreamWriter writer, VarDefine varDef, DefineContext context, int tabCount);
	public abstract void writeParamDefine(StreamWriter writer, ParamDefine parameter);

	public abstract void writeCall(StreamWriter writer, Call call, DefineContext context);
	//public abstract void writeBracket(StreamWriter writer, Bracket bracket);
	public abstract void writeParentheses(StreamWriter writer, Parentheses parentheses, DefineContext context);

	public abstract void writeName(StreamWriter writer, Name name);
	public abstract void writeTypeName(StreamWriter writer, TypeName typeName, DefineContext context);

	public abstract void writeDotOperator(StreamWriter writer, DotOperator dotOper, DefineContext context);
	public abstract void writeUnaryOperator(StreamWriter writer, UnaryOperator uniOper, DefineContext context);
	public abstract void writeBinaryOperator(StreamWriter writer, BinaryOperator biOper, DefineContext context);
	public abstract void writeLiteral(StreamWriter writer, Literal literal);

	public abstract void writeIfAction(StreamWriter writer, IfAction ifAction, int tabCount);
	public abstract void writeElseAction(StreamWriter writer, ElseAction elseAction, int tabCount);
	public abstract void writeMatchAction(StreamWriter writer, MatchAction matchAction, int tabCount);
	public abstract void writeForAction(StreamWriter writer, ForAction forAction, int tabCount);
	public abstract void writeAllAction(StreamWriter writer, AllAction allAction, int tabCount);

	public abstract void writeBreakAction(StreamWriter writer, BreakAction breakAction, int tabCount);
	public abstract void writeReturnAction(StreamWriter writer, ReturnAction returnAction, int tabCount);
	public abstract void writeFatalAction(StreamWriter writer, FatalAction fatalAction, int tabCount);
	public abstract void writeFailAction(StreamWriter writer, FailAction failAction, int tabCount);
	public abstract void writeFailHandler(StreamWriter writer, FailHandler failHandler, int tabCount);
	public abstract void writeFaultAction(StreamWriter writer, FaultAction faultAction, int tabCount);
	public abstract void writeFaultHandler(StreamWriter writer, FaultHandler faultHandler, int tabCount);

	public abstract void writeCopyAction(StreamWriter writer, CopyAction copyAction, DefineContext context);
	public abstract void writeTakeAction(StreamWriter writer, TakeAction takeAction, DefineContext context);
	public abstract void writeFreeAction(StreamWriter writer, FreeAction freeAction, int tabCount);
	public virtual void writeFreeScope(StreamWriter writer, FreeScope scope, int tabCount)
	{
		writer.Write("free");
		this.writeScope(writer, scope.definition, DefineContext.Function, tabCount);
	}
}
