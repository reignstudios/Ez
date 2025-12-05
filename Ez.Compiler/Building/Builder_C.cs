namespace Ez;

using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

public class Builder_C : Builder
{
	private bool isHeader = true; // HACK: This is used to write out forward-declarations. TODO: Make a `writeFuncDefinition` function explicitly or something.

	public Builder_C(string cachePath, Module module) : base(cachePath, module)
	{}

	// ---

	private const string sourcePathName = "src";
	private const string objectPathName = "obj";

	internal static string setupPaths(string workingCachePath)
	{
		var cachePath = Path.Combine(workingCachePath, "C");
		if (!Directory.Exists(cachePath))
		{
			Console.WriteLine($"Creating cache directory: '{cachePath}'");
			Directory.CreateDirectory(cachePath);
		}

		var cacheSourcePath = Path.Combine(cachePath, sourcePathName);
		if (!Directory.Exists(cacheSourcePath))
		{
			Console.WriteLine($"Creating cache directory - Source: '{cacheSourcePath}'");
			Directory.CreateDirectory(cacheSourcePath);
		}

		var cacheLibraryPath = Path.Combine(cachePath, objectPathName);
		if (!Directory.Exists(cacheLibraryPath))
		{
			Console.WriteLine($"Creating cache directory - Library: '{cacheLibraryPath}'");
			Directory.CreateDirectory(cacheLibraryPath);
		}

		return cachePath;
	}

	internal static string pathToSource(string cachePath, Module module)
	{
		var fileName = module.textPath('_');
		var filePath = Path.Combine(cachePath, sourcePathName, $"{fileName}.c");
		return filePath;
	}

	internal static string pathToObject(string cachePath, Module module)
	{
		var libName = module.textPath('_');
		var libPath = Path.Combine(cachePath, objectPathName, $"{libName}.o");
		return libPath;
	}

	// ---

	protected override void writeFile(string cachePath, Module module, Mode mode)
	{
		var sourcePath = pathToSource(cachePath, module);

		// Write module to output file.
		using (var stream = new FileStream(sourcePath, FileMode.Create, FileAccess.Write))
		{
			using (var writer = new StreamWriter(stream))//leaveOpen: true
			{
				this.writer = writer;

				//// HACK: Write C standard headers for testing.
				//this.writer.WriteLine("#include <stdlib.h>");
				//this.writer.WriteLine("#include <stdint.h>");
				//this.writer.WriteLine("#include <stdio.h>");

				// Write the module header.
				this.writeUseExterns(module);
				this.writeModuleUsedTypes(module); // Write type definitions.
				this.writeModuleUsedFunctions(module); // Write function forward-declares.
				this.writeModuleUsedExternalGlobalVars(module); // Write extern variables not from this module.

				// Write the module contents.
				this.isHeader = false;
				this.writeModule(module, 0);

				// Write C main function.
				if (module == Compiler.mainModule)
				{
					if (module.definition is Scope mScope && mScope.funcDefines != null)
					{
						FuncDefine? mainFunc = null;
						foreach (var funcDef in mScope.funcDefines)
						{
							// HACK: Just check for Ez `main` by name for now.
							// TODO: Use Ez `init` keyword on Modules to defines main.
							if (funcDef.nameToken.isText("main"))
							{
								mainFunc = funcDef;
								break;
							}
						}

						if (mainFunc != null)
						{
							this.writer.WriteLine();
							this.writeComment("Application Entry", 0);

							this.writer.WriteLine();
							this.writer.WriteLine("int main(void) {");
							
							this.writeTabs(1);
							this.writeFuncName(mainFunc);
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

	public override void writeComment(string comment, int tabCount)
	{
		this.writer.WriteLine();
		this.writeTabs(tabCount);
		this.writer.Write("/* ");
		this.writer.Write(comment);
		this.writer.Write(" */");
	}

	public override void writeStatement(Node node, Context context, int tabCount)
	{
		this.writeNode(node, context, tabCount);

		if (node is not Module &&
			node is not UseDefine &&
			node is not TypeDefine &&
			node is not FuncDefine &&
			node is not BranchAction)
		{
			this.writer.Write(';');
		}
	}

	// ---

	private void writeGenericsPath(UsedGenerics usedGenerics)
	{
		//this.writer.Write('_');
		foreach (var typeDef in usedGenerics.typeDefines)
		{
			this.writer.Write('_');
			this.writePath(typeDef);
		}
	}

	private void writeModuleUsedTypes(Module module)
	{
		if (module.usedTypeDefines == null) return;

		var hasUsedTypes = false;

		// Write struct forward-declares.
		foreach (var usedType in module.usedTypeDefines)
		{
			if (usedType.define.hasAttribute<ExternAttribute>()) continue; // Skip externs.

			if (!hasUsedTypes)
			{
				hasUsedTypes = true;
				this.writeComment("Used Types", 0);
				this.writer.WriteLine();
			}

			if (usedType.generics == null)
			{
				this.writeTypeStart(usedType.define);
				this.writer.WriteLine(";");
			}
			else
			{
				foreach (var generic in usedType.generics)
				{
					this.writeTypeStart(usedType.define);
					this.writeGenericsPath(generic);
					this.writer.WriteLine(";");
				}
			}
		}

		if (hasUsedTypes)
		{
			this.writer.WriteLine();

			// Write struct definitions.
			foreach (var usedType in module.usedTypeDefines)
			{
				if (usedType.define.hasAttribute<ExternAttribute>()) continue; // Skip externs.

				if (usedType.generics == null)
				{
					this.writeTypeDefinition(usedType, null);
				}
				else
				{
					foreach (var usedGeneric in usedType.generics)
					{
						this.writeTypeDefinition(usedType, usedGeneric);
					}
				}
			}
		}
	}

	private void writeModuleUsedFunctions(Module module)
	{
		if (module.usedFuncDefines == null) return;

		var hasUsedFunctions = false;

		foreach (var funcDefine in module.usedFuncDefines)
		{
			if (funcDefine.hasAttribute<ExternAttribute>()) continue; // Skip externs.

			if (!hasUsedFunctions)
			{
				hasUsedFunctions = true;
				this.writeComment("Used Functions", 0);
			}

			this.writer.WriteLine();
			this.writeFuncDefine(funcDefine, 0);
		}

		if (hasUsedFunctions)
		{
			this.writer.WriteLine(); // Spacer.
		}
	}

	private void writeModuleUsedExternalGlobalVars(Module module)
	{
		if (module.usedVarDefines == null) return;

		var hasUsedExternGlobalVars = false;

		foreach (var varDefine in module.usedVarDefines)
		{
			if (varDefine.meToken != null) continue;
			if (varDefine.ownModule == module) continue;
			if (varDefine.hasAttribute<ExternAttribute>()) continue; // Skip externs.

			if (!hasUsedExternGlobalVars)
			{
				hasUsedExternGlobalVars = true;
				this.writeComment("Extern Globals", 0);
			}

			this.writer.WriteLine();
			this.writer.Write("extern ");
			this.writeNode(varDefine, 0);
			this.writer.Write(';');
		}

		if (hasUsedExternGlobalVars)
		{
			this.writer.WriteLine(); // Spacer.
		}
	}

	// ---

	public override void writeDefinition(Definition definition, Context context, int tabCount)
	{
		if (definition is Assignment assignment) this.writeAssignment(assignment);
		else if (definition is Scope scope) this.writeScope(scope, context, tabCount);
	}

	public override void writeAssignment(Assignment assignment)
	{
		this.writer.Write(" = ");
		this.writeNode(assignment.node, Context.Definition);
	}

	public override void writeScope(Scope scope, Context context, int tabCount)
	{
		if (scope.owner is Module)
		{
			this.writeScopeNodes(scope, context, -1);
		}
		else
		{
			//if (scope.nodes.Count <= 0) this.writer.Write(" {}");

			this.writer.Write(" {");

			// Special constructor injection ---------------------------------------------------------------- //
			if (scope.owner is FuncDefine funcDefine && funcDefine.keyToken.kind == Token.Kind.InitKeyword && funcDefine.typeNode != null)
			{
				var funcTypeName = funcDefine.typeName;//TypeName.fromTypeNode(funcDefine.typeNode);
				if (funcTypeName != null && funcTypeName.define is TypeDefine funcTypeDefine)
				{
					this.writer.WriteLine();
					this.writeTabs(tabCount + 1);
					this.writeTypeName(funcTypeName, context);

					switch (funcTypeDefine.keyToken.kind)
					{
						case Token.Kind.ObjectKeyword:
						case Token.Kind.EntityKeyword:
							this.writer.Write(" me = malloc(sizeof(struct ");
							this.writePath(funcTypeDefine);
							this.writer.Write("));");
							break;

						default: // HACK: Since `me` always assumes `->` right now we just "wrap" the return-type in a pointer.
							this.writer.WriteLine(" _me;");
							this.writeTabs(tabCount + 1);
							this.writeTypeName(funcTypeName, context);
							this.writer.Write("* me = &_me;");
							break;
					}
					this.writeScopeNodes(scope, context, tabCount);

					this.writer.WriteLine();
					this.writeTabs(tabCount + 1);
					switch (funcTypeDefine.keyToken.kind)
					{
						case Token.Kind.ObjectKeyword:
						case Token.Kind.EntityKeyword: 
							this.writer.Write("return me;");
							break;

						default:
							this.writer.Write("return _me;");
							break;
					}
				}
				else
				{
					this.writeScopeNodes(scope, context, tabCount);
				}
			}
			// ---------------------------------------------------------------------------------------------- //
			else
			{
				this.writeScopeNodes(scope, context, tabCount);
			}

			this.writer.WriteLine();
			this.writeTabs(tabCount);
			this.writer.Write('}');
		}
	}

	// ---

	private void writeKeyDefineComment(KeyDefine keyDefine)
	{
		this.writer.WriteLine();
		this.writer.Write("/* ");
		this.writeToken(keyDefine.keyToken);
		this.writer.Write(' ');
		this.writeToken(keyDefine.nameToken);
		this.writer.Write(" */");
	}

	public override void writeModule(Module module, int tabCount)
	{
		//if (module.definition is SourceScope scope && scope.sourceFiles.Count > 0)
		//{
		//	foreach (var source in scope.sourceFiles)
		//	{
		//		this.writeComment(source.name, tabCount);
		//	}
		//}

		if (module.definition != null)
		{
			this.writeKeyDefineComment(module); // Header comment.
			this.writeDefinition(module.definition, Context.Definition, -1);
		}
	}

	private void writeTypeStart(TypeDefine typeDefine)
	{
		this.writer.Write("struct ");
		this.writePath(typeDefine);
	}

	private void writeTypeDefinition(UsedDefine<TypeDefine> usedType, UsedGenerics? usedGenerics)
	{
		var typeDefine = usedType.define;
		if (typeDefine.definition is Scope typeScope)
		{
			this.writeTypeStart(typeDefine);
			if (usedGenerics != null) this.writeGenericsPath(usedGenerics);

			//if (typeDefine.typeNode != null)
			//{
			//	this.writer.Write(' ');
			//	this.writeTypeNode(typeDef.typeNode);
			//}

			this.writeTypeDefineVars(typeScope, 0);
		}
	}

	public override void writeTypeDefine(TypeDefine typeDefine, int tabCount)
	{
		if (typeDefine.definition is Scope typeScope)
		{
			this.writeKeyDefineComment(typeDefine); // Header comment.
			this.writeTypeDefineGlobalVars(typeScope, tabCount);
			this.writeScopeFuncDefines(typeScope, tabCount); // NOTE: We'll only write types into headers.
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
				this.writeNode(varDefine, Context.Definition, tabCount);
				this.writer.Write(';');
			}

			this.writer.WriteLine();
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
			this.writeNode(varDefine, Context.Definition, tabCount);
			this.writer.WriteLine(';');
		}
	}

	private void writeFuncName(FuncDefine funcDef)
	{
		this.writePath(funcDef);

		if (funcDef.parameters != null)
		{
			//this.writer.Write("__");

			for (int i = 0; i < funcDef.parameters.Count; ++i)
			{
				var paramType = funcDef.parameters[i].typeDefine;
				if (paramType != null)
				{
					this.writer.Write("_");
					this.writePath(paramType, null);
				}
			}
		}
	}

	public override void writeFuncDefine(FuncDefine funcDef, int tabCount)
	{
		// Skip if function is extern.
		if (funcDef.hasAttribute<ExternAttribute>()) return;

		// Static (C term - file local)
		if (!funcDef.isUsedByOtherModules) this.writer.Write("static ");

		// Type
		//if (funcDef.typeNode != null) this.writeTypeNode(funcDef.typeNode, Context.Function);
		if (funcDef.typeName != null) this.writeTypeName(funcDef.typeName, Context.Function);
		else this.writer.Write("void");

		// Name
		this.writer.Write(' ');
		this.writeFuncName(funcDef);

		// Parameters
		this.writer.Write('(');
		
		var wroteMe = false;
		var wroteParams = false;
		
		if (funcDef.meToken != null && funcDef.ownDefine != null)
		{
			this.writer.Write("struct ");
			this.writePath(funcDef.ownDefine);
			this.writer.Write("* me");
			wroteMe = true;
		}
		
		if (funcDef.parameters != null)
		{
			wroteParams = funcDef.parameters.Count > 0;
			for (int i = 0; i < funcDef.parameters.Count; ++i)
			{
				if (i != 0 || wroteMe) this.writer.Write(", ");
				this.writeParameter(funcDef.parameters[i]);
			}
		}
		
		if (!wroteMe && !wroteParams)
		{
			this.writer.Write("void"); // Write `void` when empty parameters.
		}

		this.writer.Write(')');

		// Definition
		if (this.isHeader)
		{
			this.writer.Write(';'); // NOTE: Don't write definition in header.
		}
		else if (funcDef.definition != null)
		{
			this.writeDefinition(funcDef.definition, Context.Function, tabCount);
		}
	}

	private void writeUseExterns(Module module)
	{
		//if (module.usedUseExtern == null) return;

		//this.writeComment("Used Headers", 0);
		//this.writer.WriteLine();

		//foreach (var externAttr in module.usedUseExtern)
		//{
		//	this.writeUseExtern(externAttr);
		//}

		var usedExterns = new List<ExternAttribute>();

		// Add externs from used types.
		if (module.usedTypeDefines != null)
		{
			foreach (var usedType in module.usedTypeDefines)
			{
				var typeOwnModule = usedType.define.ownModule;

				if (typeOwnModule == null) continue;
				if (typeOwnModule.usedUseExtern == null) continue;

				foreach (var typeOwnModuleExtern in typeOwnModule.usedUseExtern)
				{
					var typeOwnModuleExternToken = typeOwnModuleExtern.nameLiteral.token;
					if (!usedExterns.Any(e => e.nameLiteral.token.isText(typeOwnModuleExternToken)))
					{
						usedExterns.Add(typeOwnModuleExtern);
					}
				}
			}
		}

		// Add externs from used funcs.
		if (module.usedFuncDefines != null)
		{
			foreach (var usedFunc in module.usedFuncDefines)
			{
				var funcOwnModule = usedFunc.ownModule;

				if (funcOwnModule == null) continue;
				if (funcOwnModule.usedUseExtern == null) continue;

				foreach (var typeOwnModuleExtern in funcOwnModule.usedUseExtern)
				{
					var funcOwnModuleExternToken = typeOwnModuleExtern.nameLiteral.token;
					if (!usedExterns.Any(e => e.nameLiteral.token.isText(funcOwnModuleExternToken)))
					{
						usedExterns.Add(typeOwnModuleExtern);
					}
				}
			}
		}

		// Add externs from used vars.
		if (module.usedVarDefines != null)
		{
			foreach (var usedVar in module.usedVarDefines)
			{
				var varOwnModule = usedVar.ownModule;

				if (varOwnModule == null) continue;
				if (varOwnModule.usedUseExtern == null) continue;

				foreach (var varOwnModuleExtern in varOwnModule.usedUseExtern)
				{
					var funcOwnModuleExternToken = varOwnModuleExtern.nameLiteral.token;
					if (!usedExterns.Any(e => e.nameLiteral.token.isText(funcOwnModuleExternToken)))
					{
						usedExterns.Add(varOwnModuleExtern);
					}
				}
			}
		}

		// Write the externs as #includes.
		foreach (var externAttr in usedExterns)
		{
			this.writeUseExtern(externAttr);
		}
	}

	private void writeUseExtern(ExternAttribute externAttr)
	{
		this.writer.Write("#include ");
		this.writeLiteral(externAttr.nameLiteral);
		this.writer.WriteLine();
	}

	public override void writeUseDefine(UseDefine useDef, int tabCount)
	{
		//var externAttr = useDef.getAttribute<ExternAttribute>();
		//if (externAttr != null)
		//{
		//	this.writer.Write("#include ");
		//	this.writeLiteral(externAttr.nameLiteral);
		//}
		//else
		//{
		//	if (useDef.definition == null)
		//	{
		//		throw new Compiler.Error($"Use definition is null: {useDef.keyToken.toError()}");
		//	}

		//	this.writer.Write("/* use ");
		//	this.writeNode(useDef.definition, Context.Definition);
		//	this.writer.WriteLine(" */");
		//}
	}

	public override void writeVarDefine(VarDefine varDef, Context context, int tabCount)
	{
		//if (varDef.typeNode != null)
		if (varDef.typeName != null)
		{
			//this.writeTypeNode(varDef.typeNode, context);
			this.writeTypeName(varDef.typeName, context);
			this.writer.Write(' ');
		}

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

			if (varDef.assignment != null)
			{
				this.writeAssignment(varDef.assignment);
			}
		}
	}

	public override void writeParameter(Parameter parameter)
	{
		//if (parameter.typeNode != null)
		if (parameter.typeName != null)
		{
			//this.writeTypeNode(parameter.typeNode, Context.Parameter);
			this.writeTypeName(parameter.typeName, Context.Parameter);
			this.writer.Write(' ');
		}

		this.writeToken(parameter.nameToken);
	}

	// ---

	public override void writeName(Name name)
	{
		this.writeNameImpl(name, false);
	}

	private void writeNameImpl(Name name, bool nameOnly)
	{
		if (name.isMe)
		{
			this.writer.Write("me");
			return;
		}

		if (name.define == null)
		{
			this.writer.Write('`');
			this.writeToken(name.token);
			this.writer.Write('`');
			return;
		}

		if (!nameOnly)
		{
			var externAttr = name.define.getAttribute<ExternAttribute>();
			if (externAttr != null)
			{
				this.writeExtern(externAttr);
				return;
			}
		}

		if (name.define is VarDefine nameVarDefine)
		{
			if (!nameVarDefine.isGlobal())
			{
				this.writeToken(name.define.nameToken);
			}
			else
			{
				this.writePath(nameVarDefine);
			}
		}
		else if (name.define is FuncDefine nameFuncDefine)
		{
			this.writePath(nameFuncDefine);
		}
		else if (name.define is KeyDefine nameKeyDefine && nameKeyDefine.meToken == null)
		{
			if (!nameOnly && name.define is TypeDefine)
			{
				this.writer.Write("struct ");
			}

			this.writePath(nameKeyDefine);
		}
		else
		{
			this.writeToken(name.define.nameToken);
		}
	}

	public override void writeTypeName(TypeName typeName, Context context)
	{
		this.writeName(typeName);

		if (typeName.genericArgs != null)
		{
			//this.writer.Write('[');
			//this.writer.Write("__");
			for (int i = 0; i < typeName.genericArgs.Length; ++i)
			{
				var genericTypeName = typeName.genericArgs[i].typeName;
				//if (genericTypeName != null)
				{
					this.writer.Write('_');
					if (genericTypeName != null) this.writeNameImpl(genericTypeName, true);
				}
				//this.writeTypeNode(typeName.generics[i], context);
			}
			//this.writer.Write(']');
		}

		switch (typeName.typeMarkToken?.kind)
		{
			case Token.Kind.MultiplyOperator:
			case Token.Kind.QuestionMark:
			case Token.Kind.ExclamationMark:
				this.writer.Write("*");
				break;

			default:
				if (typeName.define is TypeDefine typeDefine)
				{
					switch (context)
					{
						case Context.Definition: if (typeDefine.isEmbedAsPointer()) this.writer.Write("*"); break;
						case Context.Function: if (typeDefine.isPassByPointer()) this.writer.Write("*"); break;
						case Context.Parameter: if (typeDefine.isPassByPointer()) this.writer.Write("*"); break;
					}
					//switch (typeDefine.keyToken?.kind)
					//{
					//	case Token.Kind.AspectKeyword:
					//	case Token.Kind.ObjectKeyword:
					//	case Token.Kind.EntityKeyword:
					//		this.writer.Write("*");
					//		break;
					//}
				}
				break;
		}
	}

	public override void writeCall(Call call)
	{
		if (call.funcDefine == null)
		{
			this.writer.Write("`ERROR()`");
			return;
		}

		var funcExtern = call.funcDefine.getAttribute<ExternAttribute>();
		if (funcExtern != null)
		{
			this.writeExtern(funcExtern);
		}
		else
		{
			this.writeFuncName(call.funcDefine);
		}

		this.writer.Write('(');

		// Me argument.
		var hasMe = false;
		if (call.node is Operator callOper)
		{
			var callNameA = callOper.nodeA.getAs<Name>();
			if (callNameA != null && callNameA.define is TypedDefine)
			{
				hasMe = true;
				if (!callNameA.isPointerArgument()) this.writer.Write('&');
				this.writeNode(callOper.nodeA, Context.Function);
			}
		}

		// Func arguments.
		if (call.arguments != null &&
			call.funcDefine != null &&
			call.funcDefine.parameters != null &&
			call.funcDefine.parameters.Count == call.arguments.Count)
		{
			for (int i = 0; i < call.arguments.Count; ++i)
			{
				if (hasMe || i != 0) this.writer.Write(", ");

				var argument = call.arguments[i];
				var parameter = call.funcDefine.parameters[i];

				if (argument.isTypedArgument())
				{
					var isArgPointer = argument.isPointerArgument();
					var isParamPointer = parameter.isPointerParameter();

					if (!isArgPointer && isParamPointer) this.writer.Write('&');
					else if (isArgPointer && !isParamPointer) this.writer.Write('*');
				}

				this.writeNode(argument, Context.Function);
			}
		}
		
		this.writer.Write(')');
	}

	// ---

	public override void writeOperator(Operator oper, Context context)
	{
		if (oper.token.kind == Token.Kind.DotOperator)
		{
			this.writeDotOperator(oper, context);
		}
		else
		{
			this.writeNode(oper.nodeA, context);

			this.writer.Write(' ');
			this.writeToken(oper.token);
			this.writer.Write(' ');

			this.writeNode(oper.nodeB, context);
		}
	}

	private void writeDotOperator(Operator oper, Context context)
	{
		//this.writer.Write("/*::- ");
		//this.writer.Write(oper.nodeA.GetType().Name);
		//this.writer.Write(" -::*/");

		if (oper.nodeA is Name nodeAName)
		{
			if (!nodeAName.isTypeOrField())
			//if (nodeAName is not TypeName)
			{
				this.writeName(nodeAName);
				this.writeDotSymbol(nodeAName);
			}

			this.writeNode(oper.nodeB, context);
		}
		else if (oper.nodeA is Operator nodeAOper)
		{
			if (nodeAOper.nodeB is Name nodeAOperNameB)
			{
				if (!nodeAOperNameB.isTypeOrField())
				{
					this.writeNode(nodeAOperNameB, context);
					this.writeDotSymbol(nodeAOperNameB);
				}
				else
				{
					this.writeOperator(nodeAOper, context);

					if (oper.nodeB is Name nodeBOper)
					{
						this.writeDotSymbol(nodeBOper);
					}
				}
			}

			this.writeNode(oper.nodeB, context);
		}
		else
		{
			this.writer.Write("/* UNHANDLED OPERATOR: ");
			this.writeToken(oper.token);
			this.writer.Write(" */");
		}
	}

	private void writeDotSymbol(Name nodeAName)
	{
		if (nodeAName.isMe)
		{
			this.writer.Write("->");
		}
		else if (nodeAName.define is TypedDefine nodeATyped && nodeATyped.isPointerLocalVariable())
		{
			this.writer.Write("->");
		}
		else
		{
			this.writer.Write('.');
		}
	}

	//private void writeDotOperatorToken(TypeDefine typeDefine)
	//{
	//	switch (typeDefine.keyToken?.kind)
	//	{
	//		case Token.Kind.AspectKeyword:
	//		case Token.Kind.ObjectKeyword:
	//			this.writer.Write("->");
	//			break;

	//		default:
	//			this.writer.Write('.');
	//			break;
	//	}

	//	//if (defineA is not Module && defineA is not TypeDefine)
	//	//if (defineA is Parameter parameterA)
	//	//{
	//	//	// NOTE: For now we assume ALL parameters are passed as pointers.
	//	//	// TODO: Support Copy types in parameters.
	//	//	this.writeNode(oper.nodeA);
	//	//	this.writer.Write("->");
	//	//}
	//	//else if (defineA is VarDefine varDefineA && varDefineA.typeNode != null)
	//	//{
	//	//	var typeNameA = TypeName.fromTypeNode(varDefineA.typeNode);
	//	//	if (typeNameA != null)
	//	//	{
	//	//		this.writeNode(oper.nodeA);

	//	//		// TODO: Detect the type itself is a "Heap Object" in addition to type marks.
	//	//		if (typeNameA.typeMarkToken != null) this.writer.Write("->");
	//	//		else this.writer.Write('.');
	//	//	}
	//	//}
	//}

	// ---

	public override void writeLiteral(Literal literal)
	{
		//this.writeToken(literal.token);
		switch (literal.token.kind)
		{
			case Token.Kind.TrueLiteral: this.writer.Write("1"); break;
			case Token.Kind.FalseLiteral: this.writer.Write("0"); break;
			case Token.Kind.NoneLiteral: this.writer.Write("0"); break;
			default:
				//this.writer.Write('`');
				this.writeToken(literal.token);
				//this.writer.Write('`');
				break;
		}
	}

	// ---

	public override void writeIfAction(IfAction ifAction, int tabCount)
	{
		this.writer.Write("if ");

		if (ifAction.condition != null)
		{
			this.writer.Write('(');
			this.writeNode(ifAction.condition, Context.Function);
			this.writer.Write(')');
		}

		this.writeScope(ifAction.definition, Context.Function, tabCount);
	}

	public override void writeElseAction(ElseAction elseAction, int tabCount)
	{
		this.writer.Write("else ");

		if (elseAction.condition != null)
		{
			this.writer.Write("if (");
			this.writeNode(elseAction.condition, Context.Function);
			this.writer.Write(')');
		}

		this.writeScope(elseAction.definition, Context.Function, tabCount);
	}

	public override void writeReturnAction(ReturnAction returnAction, int tabCount)
	{
		this.writer.Write("return");

		if (returnAction.result != null)
		{
			this.writer.Write(' ');
			this.writeNode(returnAction.result, Context.Function);
		}
	}
}
