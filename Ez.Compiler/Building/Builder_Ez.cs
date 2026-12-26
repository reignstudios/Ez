namespace Ez;

using System;
using System.IO;

public class Builder_Ez : Builder // TODO: Inherit from `StreamWriter` and `IBuilder` interface.
{
	public Builder_Ez(string cachePath, Module module) : base(cachePath, module)
	{ }

	// ---

	internal static string setupPaths(string workingCachePath)
	{
		var cachePath = Path.Combine(workingCachePath, "Ez");
		if (!Directory.Exists(cachePath))
		{
			Console.WriteLine($"Creating cache directory: '{cachePath}'");
			Directory.CreateDirectory(cachePath);
		}

		return cachePath;
	}

	internal static string pathToSource(string cachePath, Module module)
	{
		var fileName = module.textPath('_');
		var filePath = Path.Combine(cachePath, $"{fileName}.z");
		return filePath;
	}

	// ---

	protected override void writeFile(string cachePath, Module module, Mode mode)
	{
		var sourcePath = pathToSource(cachePath, module);

		// Write module to output file.
		using (var fileStream = new FileStream(sourcePath, FileMode.Create, FileAccess.Write))
		{
			using (var writer = new StreamWriter(fileStream))
			{
				this.writeModule(writer, module, 0);
			}
		}
	}

	// ---

	public override void writeComment(StreamWriter writer, string comment, int tabCount)
	{
		writer.WriteLine();
		writeTabs(writer, tabCount);
		writer.Write("# ");
		writer.Write(comment);
	}

	public override void writeStatement(StreamWriter writer, Node node, DefineContext context, int tabCount)
	{
		writer.WriteLine();
		writeTabs(writer, tabCount);

		this.writeNode(writer, node, context, tabCount);
	}

	// ---

	public override void writeDefinition(StreamWriter writer, Definition definition, NamedDefine namedDefine, DefineContext context, int tabCount)
	{
		if (definition is Assignment assignment) this.writeAssignment(writer, assignment, namedDefine, context);
		else if (definition is CodeScope scope) this.writeScope(writer, scope, context, tabCount);
	}

	public override void writeAssignment(StreamWriter writer, Assignment assignment, NamedDefine namedDefine, DefineContext context)
	{
		writer.Write(" = ");
		this.writeNode(writer, assignment.node, DefineContext.Member);
	}

	public override void writeScope(StreamWriter writer, Scope scope, DefineContext context, int tabCount)
	{
		if (scope.nodes.Length > 0)
		{
			writer.Write(" {");
			this.writeScopeNodes(writer, scope, context, tabCount);
			writer.WriteLine();
			writeTabs(writer, tabCount);
			writer.Write('}');
		}
		else
		{
			writer.Write(" {}");
		}
	}

	// ---

	public override void writeModule(StreamWriter writer, Module module, int tabCount)
	{
		if (module.definition is SourceScope scope && scope.sourceFiles.Length > 0)
		{
			//this.writeSources(scope, tabCount);
			foreach (var source in scope.sourceFiles)
			{
				this.writeComment(writer, source.name, tabCount);
			}
		}

		writer.WriteLine();
		writeTabs(writer, tabCount);
		writer.Write("module ");
		//if (module.meToken != null) writer.Write("me.");
		this.writeToken(writer, module.nameToken);

		if (module.definition != null)
		{
			this.writeDefinition(writer, module.definition, module, DefineContext.Member, tabCount);
		}
	}

	public override void writeTypeDefine(StreamWriter writer, TypeDefine typeDef, int tabCount)
	{
		writer.Write("type "); // TODO - Handle different tokens.

		if (typeDef.meToken != null) writer.Write("me.");
		this.writeToken(writer, typeDef.nameToken);

		if (typeDef.genericDefines != null)
		{
			writer.Write('<');
			for (int i = 0; i < typeDef.genericDefines.Length; ++i)
			{
				if (i != 0) writer.Write(", ");
				this.writeToken(writer, typeDef.genericDefines[i].nameToken);
			}
			writer.Write('>');
		}

		//if (typeDef.typeNode != null)
		//{
		//	writer.Write(' ');
		//	//writer.Write(": ");
		//	this.writeTypeNode(typeDef.typeNode);
		//}

		if (typeDef.definition != null)
		{
			this.writeDefinition(writer, typeDef.definition, typeDef, DefineContext.Member, tabCount);
		}
	}

	public override void writeFuncDefine(StreamWriter writer, FuncDefine funcDef, int tabCount)
	{
		if (funcDef.keyToken.kind == Token.Kind.FiniKeyword)
		{
			writer.Write("fini()");
			if (funcDef.definition != null)
				this.writeDefinition(writer, funcDef.definition, funcDef, DefineContext.Function, tabCount);
			return;
		}
		var isInitializer = funcDef.keyToken.kind == Token.Kind.InitKeyword;
		if (isInitializer) writer.Write("init");
		else writer.Write(funcDef.keyToken.kind == Token.Kind.IterKeyword ? "iter " : "func ");

		if (funcDef.meToken != null) writer.Write("me.");
		if (!isInitializer || funcDef.nameToken.kind == Token.Kind.LowerCaseWord)
		{
			if (isInitializer) writer.Write(' ');
			this.writeToken(writer, funcDef.nameToken);
		}

		if (!funcDef.isInitializerDefine) writer.Write('(');
		if (funcDef.parameters != null)
		{
			for (int i = 0; i < funcDef.parameters.Length; ++i)
			{
				if (i != 0) writer.Write(", ");
				this.writeParamDefine(writer, funcDef.parameters[i]);
			}
		}
		if (!funcDef.isInitializerDefine) writer.Write(')');

		if (!isInitializer && funcDef.returnDefine != null)
		{
			var funcTypeName = funcDef.returnDefine.getTypeName();
			if (funcTypeName != null)
			{
				writer.Write(' ');
				if (funcDef.returnDefine.hasKeyToken() && funcDef.keyToken.kind != Token.Kind.InitKeyword)
				{
					this.writeToken(writer, funcDef.returnDefine.keyToken);
					writer.Write(' ');
				}
				this.writeTypeName(writer, funcTypeName, DefineContext.Function);
			}
		}

		if (funcDef.aliasExpression != null)
		{
			writer.Write(" = ");
			this.writeNode(writer, funcDef.aliasExpression, DefineContext.Function, tabCount);
		}
		else if (funcDef.definition != null)
		{
			this.writeDefinition(writer, funcDef.definition, funcDef, DefineContext.Function, tabCount);
		}
	}

	public override void writeUsingDefine(StreamWriter writer, UsingDefine usingDef, int tabCount)
	{
		writer.Write("using ");
		if (usingDef.definition != null) this.writeNode(writer, usingDef.definition, DefineContext.Member);
	}

	public override void writeVarDefine(StreamWriter writer, VarDefine varDef, DefineContext context, int tabCount)
	{
		if (varDef.isIteratorBinding) return;
		this.writeToken(writer, varDef.keyToken);
		writer.Write(' ');

		if (varDef.meToken != null) writer.Write("me.");
		this.writeToken(writer, varDef.nameToken);

		var varTypeName = varDef.getTypeName();
		if (varTypeName != null)
		{
			writer.Write(' ');
			this.writeTypeName(writer, varTypeName, context);
		}

		if (varDef.assignment != null)
		{
			this.writeAssignment(writer, varDef.assignment, varDef, context);
		}
	}

	public override void writeParamDefine(StreamWriter writer, ParamDefine parameter)
	{
		if (parameter is VarArgsParamDefine)
		{
			writer.Write(Lexer.VarArgsOperator);
			return;
		}

		if (parameter.hasKeyToken())
		{
			this.writeToken(writer, parameter.keyToken);
			writer.Write(' ');
		}
		this.writeToken(writer, parameter.nameToken);

		writer.Write(' ');
		//writer.Write(": ");

		var paramTypeName = parameter.getTypeName()!;
		this.writeTypeName(writer, paramTypeName, DefineContext.Parameter);
	}

	public override void writeParentheses(StreamWriter writer, Parentheses parentheses, DefineContext context)
	{
		writer.Write('(');
		this.writeNode(writer, parentheses.node, context);
		writer.Write(')');
	}

	public override void writeName(StreamWriter writer, Name name)
	{
		if (name.isMe)
		{
			writer.Write("me");
			return;
		}

		if (name.define != null)
		{
			//if (name is TypeName)
			//{
			//	name.define.writePath('_');
			//}
			//else
			{
				this.writeToken(writer, name.define.nameToken);
			}
		}
		else
		{
			writer.Write('`');
			this.writeToken(writer, name.token);
			writer.Write('`');
		}
	}

	public override void writeTypeName(StreamWriter writer, TypeName typeName, DefineContext context)
	{
		if (typeName.isConst()) writer.Write("const ");
		this.writeName(writer, typeName);

		if (typeName.genericArgs != null)
		{
			writer.Write('<');
			for (int i = 0; i < typeName.genericArgs.Length; ++i)
			{
				if (i != 0) writer.Write(", ");
				var genericTypeName = typeName.genericArgs[i].typeName;
				if (genericTypeName != null) this.writeTypeName(writer, genericTypeName, context);
			}
			writer.Write('>');
		}

		if (typeName.markToken is Token mark) writer.Write(mark.toText());
		if (typeName.pointerTokens != null)
		{
			foreach (var pointer in typeName.pointerTokens) writer.Write(pointer.toText());
		}
	}

	public override void writeCall(StreamWriter writer, Call call, DefineContext context)
	{
		//this.writeName(call);
		this.writeNode(writer, call.node, DefineContext.Function);
		if (call.isBaseCall) writer.Write(".base");

		writer.Write('(');
		if (call.arguments != null)
		{
			for (int i = 0; i < call.arguments.Length; ++i)
			{
				if (i != 0) writer.Write(", ");
				this.writeNode(writer, call.arguments[i], DefineContext.Function);
			}
		}
		writer.Write(')');
	}

	public override void writeDotOperator(StreamWriter writer, DotOperator dotOper, DefineContext context)
	{
		this.writeNode(writer, dotOper.nodeA, context);
		this.writeToken(writer, dotOper.token);
		this.writeNode(writer, dotOper.nodeB, context);
	}

	public override void writeUnaryOperator(StreamWriter writer, UnaryOperator uniOper, DefineContext context)
	{
		this.writeToken(writer, uniOper.token);
		this.writeNode(writer, uniOper.node, context);
	}

	public override void writeBinaryOperator(StreamWriter writer, BinaryOperator oper, DefineContext context)
	{
		if (oper.token.kind == Token.Kind.CastOperator)
		{
			this.writeNode(writer, oper.nodeB, context);
			this.writeToken(writer, oper.token);
			this.writeNode(writer, oper.nodeA, context);
			return;
		}

		this.writeNode(writer, oper.nodeA, context);

		writer.Write(' ');
		this.writeToken(writer, oper.token);
		writer.Write(' ');

		this.writeNode(writer, oper.nodeB, context);
	}

	public override void writeLiteral(StreamWriter writer, Literal literal)
	{
		this.writeToken(writer, literal.token);
	}

	public override void writeIfAction(StreamWriter writer, IfAction ifAction, int tabCount)
	{
		writer.Write("if ");

		if (ifAction.condition != null)
		{
			this.writeNode(writer, ifAction.condition, DefineContext.Function);
		}

		this.writeScope(writer, ifAction.definition, DefineContext.Function, tabCount);
	}

	public override void writeElseAction(StreamWriter writer, ElseAction elseAction, int tabCount)
	{
		writer.Write("else ");

		if (elseAction.condition != null)
		{
			this.writeNode(writer, elseAction.condition, DefineContext.Function);
		}

		this.writeScope(writer, elseAction.definition, DefineContext.Function, tabCount);
	}

	public override void writeMatchAction(StreamWriter writer, MatchAction matchAction, int tabCount)
	{
		writer.Write("match ");
		this.writeNode(writer, matchAction.value, DefineContext.Function);
		writer.Write(" {");

		foreach (var matchCase in matchAction.cases)
		{
			writer.WriteLine();
			writeTabs(writer, tabCount + 1);
			if (matchCase.isElse) writer.Write("else");
			for (int i = 0; i < matchCase.values.Length; ++i)
			{
				if (i != 0) writer.Write(' ');
				this.writeNode(writer, matchCase.values[i], DefineContext.Function);
			}
			this.writeScope(writer, matchCase.definition, DefineContext.Function, tabCount + 1);
		}

		writer.WriteLine();
		writeTabs(writer, tabCount);
		writer.Write('}');
	}

	public override void writeForAction(StreamWriter writer, ForAction forAction, int tabCount)
	{
		writer.Write("for ");
		if (forAction.binding != null)
		{
			this.writeToken(writer, forAction.binding.nameToken);
			writer.Write(" = ");
		}

		if (forAction.condition != null)
		{
			this.writeNode(writer, forAction.condition, DefineContext.Function);
		}

		this.writeScope(writer, forAction.definition, DefineContext.Function, tabCount);
	}

	public override void writeAllAction(StreamWriter writer, AllAction allAction, int tabCount)
	{
		writer.Write("all ");

		foreach (var param in allAction.parameters)
		{
			this.writeParamDefine(writer, param);
		}

		this.writeScope(writer, allAction.definition, DefineContext.Function, tabCount);
	}

	public override void writeBreakAction(StreamWriter writer, BreakAction returnAction, int tabCount)
	{
		writer.Write(returnAction.isContinue ? "continue" : "break");
	}

	public override void writeReturnAction(StreamWriter writer, ReturnAction returnAction, int tabCount)
	{
		writer.Write(returnAction.isYield ? "yield" : "return");

		if (returnAction.result != null)
		{
			writer.Write(' ');
			this.writeNode(writer, returnAction.result, DefineContext.Function);
		}
	}

	public override void writeFatalAction(StreamWriter writer, FatalAction fatalAction, int tabCount)
	{
		writer.Write("fatal ");
		writer.Write(fatalAction.message.toText());
	}

	public override void writeFailAction(StreamWriter writer, FailAction failAction, int tabCount)
	{
		writer.Write("fail");
	}

	public override void writeFailHandler(StreamWriter writer, FailHandler failHandler, int tabCount)
	{
		this.writeNode(writer, failHandler.node, DefineContext.Function);
		writer.Write(" !? ");
		if (failHandler.block != null) this.writeScope(writer, failHandler.block, DefineContext.Function, tabCount);
		else if (failHandler.handler != null) this.writeNode(writer, failHandler.handler, DefineContext.Function, tabCount);
	}

	public override void writeFaultAction(StreamWriter writer, FaultAction faultAction, int tabCount)
	{
		writer.Write("fault ");
		this.writeNode(writer, faultAction.value, DefineContext.Function);
	}

	public override void writeFaultHandler(StreamWriter writer, FaultHandler faultHandler, int tabCount)
	{
		this.writeNode(writer, faultHandler.node, DefineContext.Function);
		writer.Write(" !! ");
		if (faultHandler.binding != null)
		{
			writer.Write(faultHandler.binding.nameToken.toText());
			writer.Write(' ');
			this.writeNode(writer, faultHandler.binding.getTypeName()!, DefineContext.Function);
			writer.Write(' ');
		}
		if (faultHandler.block != null) this.writeScope(writer, faultHandler.block, DefineContext.Function, tabCount);
		else if (faultHandler.handler != null) this.writeNode(writer, faultHandler.handler, DefineContext.Function, tabCount);
	}

	// ---

	public override void writeCopyAction(StreamWriter writer, CopyAction copyAction, DefineContext context)
	{
		if (copyAction.node == null) throw new Compiler.Error("CopyAction's node is null");

		writer.Write("copy ");
		this.writeNode(writer, copyAction.node, DefineContext.Function);
	}

	public override void writeTakeAction(StreamWriter writer, TakeAction takeAction, DefineContext context)
	{
		if (takeAction.node == null) throw new Compiler.Error("TakeAction's node is null");

		writer.Write("take ");
		this.writeNode(writer, takeAction.node, DefineContext.Function);
	}

	public override void writeFreeAction(StreamWriter writer, FreeAction freeAction, int tabCount)
	{
		if (freeAction.node == null) throw new Compiler.Error("FreeAction's node is null");

		writer.Write("free ");
		this.writeNode(writer, freeAction.node, DefineContext.Function);
	}
}
