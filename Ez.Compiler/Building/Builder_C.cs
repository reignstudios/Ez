namespace Ez;

using System;
using System.IO;

public class Builder_C : Builder
{
	private bool isHeader = true;

	public Builder_C(string cachePath, Module module) : base(cachePath, module)
	{}

	// ---

	protected override void writeFile(string cachePath, Module module, Mode mode)
	{
		var outputFileName = module.textPath('_');
		var outputFilePathC = Path.Combine(cachePath, $"{outputFileName}.c");

		// Write module type header files.
		if (module.definition is Scope moduleScope && moduleScope.typeDefines != null)
		{
			foreach (var typeDefine in moduleScope.typeDefines)
			{
				var outputTypeName = typeDefine.nameToken.toText();
				var outputTypePath = Path.Combine(cachePath, $"{outputFileName}_{outputTypeName}.h");
				using (var stream = new FileStream(outputTypePath, FileMode.Create, FileAccess.Write))
				{
					using (var writer = new StreamWriter(stream))
					{
						this.writer = writer;
						this.writeTypeDefine(typeDefine, 0);
					}
				}
			}
		}

		this.writer = null;

		// Write module to output file.
		using (var stream = new FileStream(outputFilePathC, FileMode.Create, FileAccess.Write))
		{
			using (var writer = new StreamWriter(stream))//leaveOpen: true
			{
				this.writer = writer;

				// HACK TEST: Write C standard headers for testing.
				this.writer.WriteLine("#include <stdio.h>");
				this.writer.WriteLine("#include <stdlib.h>");

				if (module.usedTypeDefines != null)
				{
					// Write used types as C typedefs.
					foreach (var typeDefine in module.usedTypeDefines)
					{
						if (typeDefine.externAttribute() != null) continue;

						this.writer.WriteLine();
						this.writer.Write("typedef struct ");
						this.writePath(typeDefine);
						this.writer.Write(' ');
						this.writePath(typeDefine);
						this.writer.Write(';');
					}

					this.writer.WriteLine();

					// Write used type as C structures.
					foreach (var typeDefine in module.usedTypeDefines)
					{
						if (typeDefine.externAttribute() != null) continue;

						this.writer.WriteLine();
						this.writer.Write("#include \"");
						this.writePath(typeDefine);
						this.writer.Write(".h\"");
					}

					this.writer.WriteLine();
				}

				// Write used funcs as C forward - declares.
				if (module.usedFuncDefines != null)
				{
					foreach (var funcDefine in module.usedFuncDefines)
					{
						if (funcDefine.externAttribute() != null) continue;

						this.writer.WriteLine();
						this.writeFuncDefine(funcDefine, 0);
					}

					this.writer.WriteLine();
				}

				// Write extern variables not from this module.
				if (module.usedVarDefines != null)
				{
					foreach (var varDefine in module.usedVarDefines)
					{
						if (varDefine.meToken != null) continue;
						if (varDefine.ownModule != module) continue;
						if (varDefine.externAttribute() != null) continue;

						this.writer.WriteLine();
						this.writer.Write("extern ");
						this.writeNode(varDefine, 0);
						this.writer.WriteLine(';');
					}
				}

				this.isHeader = false;
				this.writeModule(module, 0);

				this.writer.WriteLine();

				// HACK TEST: Write C main function which calls Ez main function.
				if (module == Compiler.mainModule)
				{
					if (module.definition is Scope mScope && mScope.funcDefines != null)
					{
						FuncDefine? mainFunc = null;
						foreach (var funcDef in mScope.funcDefines)
						{
							if (funcDef.nameToken.isText("main"))
							{
								mainFunc = funcDef;
								break;
							}
						}

						if (mainFunc != null)
						{
							this.writer.WriteLine("int main(void) {");
							this.writeTabs(1);
							this.writePath(mainFunc);
							this.writer.WriteLine("();");
							this.writeTabs(1);
							this.writer.WriteLine("return 0;");
							this.writer.WriteLine("}");
						}
					}
				}
			}
		}
	}

	// ---

	public override void writeEndLine(Node node)
	{
		if (node is not Module &&
			node is not TypeDefine &&
			node is not FuncDefine &&
			node is not BranchAction) // TODO: Only KeyAction's which have scope.
		{
			this.writer.Write(';');
		}
	}

	public override void writeComment(string comment, int tabCount)
	{
		this.writer.WriteLine();
		this.writeTabs(tabCount);
		this.writer.Write("/* ");
		this.writer.Write(comment);
		this.writer.Write(" */");
	}

	// ---

	public override void writeDefinition(Definition definition, int tabCount)
	{
		if (definition is Assignment assignment) this.writeAssignment(assignment);
		else if (definition is Scope scope) this.writeScope(scope, tabCount);
	}

	public override void writeAssignment(Assignment assignment)
	{
		this.writer.Write(" = ");
		this.writeNode(assignment.node);
	}

	public override void writeScope(Scope scope, int tabCount)
	{
		if (scope.owner is Module)
		{
			this.writeScopeNodes(scope, -1);
		}
		else
		{
			if (scope.nodes.Count > 0)
			{
				this.writer.Write(" {");
				this.writeScopeNodes(scope, tabCount);
				this.writer.WriteLine();
				this.writeTabs(tabCount);
				this.writer.Write('}');
			}
			else
			{
				this.writer.Write(" {}");
			}
		}
	}

	// ---

	public override void writeModule(Module module, int tabCount)
	{
		if (module.definition is SourceScope scope && scope.sourceFiles.Count > 0)
		{
			//this.printSources(scope, tabCount);
			foreach (var source in scope.sourceFiles)
			{
				this.writeComment(source.name, tabCount);
			}
		}

		this.writer.WriteLine();
		this.writeTabs(tabCount);
		this.writer.Write("/* the ");
		//if (module.meToken != null) this.writer.Write("me.");
		this.writePath(module);
		this.writer.Write(" */");

		if (module.definition != null)
		{
			this.writeDefinition(module.definition, -1);
		}
	}

	public override void writeTypeDefine(TypeDefine typeDef, int tabCount)
	{
		if (typeDef.definition is Scope scope)
		{
			if (!this.isHeader)
			{
				this.writeTypeDefineGlobalVars(scope, tabCount);
				this.writeScopeFuncDefines(scope, tabCount); // NOTE: We'll only write types into headers.
				return;
			}

			this.writer.Write("struct ");

			//if (typeDef.meToken != null) this.writer.Write("me.");
			this.writePath(typeDef);

			if (typeDef.typeNode != null)
			{
				this.writer.Write(' ');
				this.writeTypeNode(typeDef.typeNode);
			}

			this.writeTypeDefineVars(scope, tabCount);
			//this.writeTypeDefineGlobalVars(scope, tabCount);
		}
	}

	private void writeTypeDefineVars(Scope scope, int tabCount)
	{
		this.writer.Write(" {");
		
		if (scope.varDefines != null)
		{
			tabCount++;
			foreach (var varDefine in scope.varDefines)
			{
				if (varDefine.meToken == null) continue;

				this.writer.WriteLine();
				this.writeTabs(tabCount);
				this.writeNode(varDefine, tabCount);
				this.writer.Write(';');
			}

			this.writer.WriteLine();
			//this.writeTabs(tabCount - 1);
		}

		this.writer.WriteLine("};");
	}

	private void writeTypeDefineGlobalVars(Scope scope, int tabCount)
	{
		if (scope.varDefines == null) return;

		foreach (var varDefine in scope.varDefines)
		{
			if (varDefine.meToken != null) continue;

			this.writer.WriteLine();
			//this.writeTabs(tabCount);
			//this.writer.Write("extern ");
			this.writeNode(varDefine, tabCount);
			this.writer.WriteLine(';');
		}
	}

	public override void writeFuncDefine(FuncDefine funcDef, int tabCount)
	{
		var defineExtern = funcDef.externAttribute();
		if (defineExtern != null) return;

		if (funcDef.typeNode != null)
		{
			this.writeTypeNode(funcDef.typeNode);
			this.writer.Write(' ');
		}
		else this.writer.Write("void ");

		this.writePath(funcDef);

		this.writer.Write('(');
		var wroteMe = false;
		if (funcDef.meToken != null && funcDef.ownDefine != null)
		{
			this.writePath(funcDef.ownDefine);
			this.writer.Write("* me");
			wroteMe = true;
		}
		if (funcDef.parameters != null)
		{
			for (int i = 0; i < funcDef.parameters.Count; ++i)
			{
				if (i != 0 || wroteMe) this.writer.Write(", ");
				this.writeParameter(funcDef.parameters[i]);
			}
		}
		this.writer.Write(')');

		if (this.isHeader)
		{
			this.writer.Write(';'); // NOTE: Don't write definition in header.
		}
		else if (funcDef.definition != null)
		{
			this.writeDefinition(funcDef.definition, tabCount);
		}
	}

	public override void writeVarDefine(VarDefine varDef, int tabCount)
	{
		if (varDef.typeNode != null)
		{
			this.writeTypeNode(varDef.typeNode);
			this.writer.Write(' ');
		}
		else this.writer.Write("ERROR ");

		if (varDef.meToken != null)
		{
			this.writeToken(varDef.nameToken);
		}
		else
		{
			if (varDef.ownDefine is FuncDefine)
			{
				this.writeToken(varDef.nameToken);
			}
			else
			{
				this.writePath(varDef);
			}

			if (varDef.definition != null)
			{
				this.writeDefinition(varDef.definition, tabCount);
			}
		}

		//this.writer.Write(';');
	}

	public override void writeParameter(Parameter parameter)
	{
		if (parameter.typeNode != null)
		{
			this.writeTypeNode(parameter.typeNode);
			this.writer.Write(' ');
		}

		this.writeToken(parameter.nameToken);
	}

	// ---

	public override void writeName(Name name)
	{
		if (name.token.kind == Token.Kind.MeKeyword)
		{
			this.writer.Write("me");
			return;
		}

		if (name.define != null)
		{
			if (name.define is TypedNode typed)
			{
				var externAttr = typed.externAttribute();
				if (externAttr != null)
				{
					this.writeExtern(externAttr);
					return;
				}
			}

			if (name.define is VarDefine nameVarDefine && !nameVarDefine.isGlobal())
			{
				this.writeToken(name.define.nameToken);
			}
			else if (name.define is FuncDefine nameFuncDefine)
			{
				this.writePath(nameFuncDefine);
			}
			else if (name.define is KeyDefine nameKeyDefine && nameKeyDefine.meToken == null)
			//else if (name is TypeName && name.define is KeyDefine nameKeyDefine)
			{
				this.writePath(nameKeyDefine);
			}
			else
			{
				this.writeToken(name.define.nameToken);
			}
		}
		else
		{
			this.writer.Write('`');
			this.writeToken(name.token);
			this.writer.Write('`');
		}
	}

	public override void writeTypeName(TypeName typeName)
	{
		this.writeName(typeName);

		if (typeName.generics != null)
		{
			//this.writer.Write('[');
			this.writer.Write("__");
			for (int i = 0; i < typeName.generics.Count; ++i)
			{
				if (i != 0) this.writer.Write("__");
				this.writeTypeNode(typeName.generics[i]);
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

	public override void writeCall(Call call)
	{
		//if (call.define is KeyDefine callDefine)
		//{
		//	var defineExtern = callDefine.externAttribute();
		//	if (defineExtern != null) this.writeExtern(defineExtern);
		//	else this.writePath(callDefine);
		//}
		//else
		//{
		//	this.writer.Write('`');
		//	this.writeToken(call.token);
		//	this.writer.Write('`');
		//}

		var oper = call.node as Operator;
		if (oper != null) this.writeNode(oper.nodeB);
		else this.writeNode(call.node);

		var isOperAMember = (
			oper != null &&
			oper.nodeA is Name operNameA &&
			operNameA.define is not Module &&
			operNameA.define is not TypeDefine
		);

		this.writer.Write('(');
		
		if (isOperAMember)
		{
			this.writer.Write('&'); // HACK: Since `me` is always a pointer right now.. TODO: Detect parameter is pointer and write accordingly.
			this.writeNode(oper.nodeA);
		}

		if (call.arguments != null)
		{
			for (int i = 0; i < call.arguments.Count; ++i)
			{
				if (isOperAMember || i != 0) this.writer.Write(", ");
				this.writeNode(call.arguments[i]);
			}
		}
		
		this.writer.Write(')');
	}

	// ---

	public override void writeOperator(Operator oper)
	{
		if (oper.token.kind == Token.Kind.DotOperator && oper.nodeA is Name nameA)
		{
			if (nameA.token.kind == Token.Kind.MeKeyword)
			{
				this.writeNode(oper.nodeA);
				this.writer.Write("->"); // HACK
			}
			else
			{
				var defineA = nameA.define;
				if (defineA is not Module && defineA is not TypeDefine)
				{
					this.writeNode(oper.nodeA);
					this.writer.Write('.'); // TODO: Get if we need to write `->` instead.
				}
			}
		}
		else
		{
			this.writeNode(oper.nodeA);

			this.writer.Write(' ');
			this.writeToken(oper.token);
			this.writer.Write(' ');
		}

		this.writeNode(oper.nodeB);
	}

	// ---

	public override void writeLiteral(Literal literal)
	{
		this.writeToken(literal.token);
	}

	// ---

	public override void writeIfAction(IfAction ifAction, int tabCount)
	{
		this.writer.Write("if ");

		if (ifAction.condition != null)
		{
			this.writer.Write('(');
			this.writeNode(ifAction.condition);
			this.writer.Write(')');
		}

		this.writeScope(ifAction.definition, tabCount);
	}

	public override void writeElseAction(ElseAction elseAction, int tabCount)
	{
		this.writer.Write("else ");

		if (elseAction.condition != null)
		{
			this.writer.Write("if (");
			this.writeNode(elseAction.condition);
			this.writer.Write(')');
		}

		this.writeScope(elseAction.definition, tabCount);
	}

	public override void writeReturnAction(ReturnAction returnAction, int tabCount)
	{
		this.writer.Write("return");

		if (returnAction.result != null)
		{
			this.writer.Write(' ');
			this.writeNode(returnAction.result);
		}
	}
}
