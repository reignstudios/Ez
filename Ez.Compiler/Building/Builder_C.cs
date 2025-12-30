namespace Ez;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Xml.Linq;
using static Ez.Builder;

public class Builder_C : Builder // TODO: Inherit from `StreamWriter` and `IBuilder` interface.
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
				//this.writer = writer;

				// Write the module header.
				this.writeUseExterns(writer, module);
				this.writeModuleUsedTypes(writer, module); // Write type definitions.
				this.writeModuleUsedFunctions(writer, module); // Write function forward-declares.
				this.writeModuleUsedExternalGlobalVars(writer, module); // Write extern variables not from this module.

				// Write the module contents.
				this.isHeader = false;
				this.writeModule(writer, module, 0);

				// Write C main function.
				if (module == Compiler.mainModule)
				{
					if (module.definition is CodeScope mScope && mScope.funcDefines != null)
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
							writer.WriteLine();
							this.writeComment(writer, "Application Entry", 0);

							writer.WriteLine();
							writer.WriteLine("int main(void) {");
							
							this.writeTabs(writer, 1);
							this.writeFuncName(writer, mainFunc);
							writer.WriteLine("();");

							this.writeTabs(writer, 1);
							writer.WriteLine("return 0;");
							writer.WriteLine("}");
						}
					}
				}
			}
		}
	}

	// ---

	public override void writeComment(StreamWriter writer, string comment, int tabCount)
	{
		writer.WriteLine();
		this.writeTabs(writer, tabCount);
		writer.Write("/* ");
		writer.Write(comment);
		writer.Write(" */");
	}

	public override void writeStatement(StreamWriter writer, Node node, Context context, int tabCount)
	{
		this.writeNode(writer, node, context, tabCount);

		if (node is not Module &&
			node is not UseDefine &&
			node is not TypeDefine &&
			node is not FuncDefine &&
			node is not BranchAction)
		{
			writer.Write(';');
		}
	}

	// ---

	private void writeGenericsPath(StreamWriter writer, UsedGenerics? usedGenerics)
	{
		if (usedGenerics == null) return;

		//writer.Write('_');
		foreach (var typeDef in usedGenerics.typeDefines)
		{
			writer.Write('_');
			this.writePath(writer, typeDef);
		}
	}

	private void writeModuleUsedTypes(StreamWriter writer, Module module)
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
				this.writeComment(writer, "Used Types", 0);
				writer.WriteLine();
			}

			if (usedType.generics == null)
			{
				this.writeTypeStart(writer, usedType.define);
				writer.WriteLine(";");
			}
			else
			{
				foreach (var generic in usedType.generics)
				{
					this.writeTypeStart(writer, usedType.define);
					this.writeGenericsPath(writer, generic);
					writer.WriteLine(";");
				}
			}
		}

		if (hasUsedTypes)
		{
			//writer.WriteLine();

			// Write struct definitions.
			foreach (var usedType in module.usedTypeDefines)
			{
				if (usedType.define.hasAttribute<ExternAttribute>()) continue; // Skip externs.

				if (usedType.generics == null)
				{
					this.writeTypeDefinition(writer, usedType, null);
				}
				else
				{
					foreach (var usedGeneric in usedType.generics)
					{
						this.writeTypeDefinition(writer, usedType, usedGeneric);
					}
				}
			}
		}
	}

	private void writeModuleUsedFunctions(StreamWriter writer, Module module)
	{
		if (module.usedFuncDefines == null) return;

		var hasUsedFunctions = false;

		foreach (var funcDefine in module.usedFuncDefines)
		{
			if (funcDefine.hasAttribute<ExternAttribute>()) continue; // Skip externs.

			if (!hasUsedFunctions)
			{
				hasUsedFunctions = true;
				this.writeComment(writer, "Used Functions", 0);
			}

			writer.WriteLine();
			this.writeFuncDefine(writer, funcDefine, 0);
		}

		//if (hasUsedFunctions)
		//{
		//	writer.WriteLine(); // Spacer.
		//}
	}

	private void writeModuleUsedExternalGlobalVars(StreamWriter writer, Module module)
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
				this.writeComment(writer, "Extern Globals", 0);
			}

			writer.WriteLine();
			writer.Write("extern ");
			this.writeNode(writer, varDefine, 0);
			writer.Write(';');
		}

		//if (hasUsedExternGlobalVars)
		//{
		//	writer.WriteLine(); // Spacer.
		//}
	}

	// ---

	public override void writeDefinition(StreamWriter writer, Definition definition, NamedDefine namedDefine, Context context, int tabCount)
	{
		if (definition is Assignment assignment) this.writeAssignment(writer, assignment, namedDefine);
		else if (definition is EnumScope enumScope) this.writeScope(writer, enumScope, context, tabCount);
		else if (definition is CodeScope codeScope) this.writeScope(writer, codeScope, context, tabCount);
	}

	public override void writeAssignment(StreamWriter writer, Assignment assignment, NamedDefine define)
	{
		writer.Write(" = ");

		var assignNode = assignment.node;
		var assignTypeName = assignNode.getTypeName();
		if (assignTypeName != null && assignNode.hasMemoryAddress())
		{
			var defineTypeName = define.getTypeName();
			this.writeNodePointerMarks(writer, assignTypeName, defineTypeName!, Context.Function);
		}

		this.writeNode(writer, assignNode, Context.Function);
		//this.writeNode(writer, assignNode, Context.Definition);
	}

	public override void writeScope(StreamWriter writer, Scope scope, Context context, int tabCount)
	{
		if (scope.owner is Module)
		{
			this.writeScopeNodes(writer, scope, context, -1);
		}
		else
		{
			//if (scope.nodes.Count <= 0) writer.Write(" {}");

			writer.Write(" {");

			// Special constructor injection ---------------------------------------------------------------- //
			if (scope.owner is FuncDefine funcDef && funcDef.keyToken.kind == Token.Kind.InitKeyword && funcDef.typeNode != null)
			{
				var funcTypeName = funcDef.typeName;
				var funcTypeDefine = funcDef.typeDefine;
				if (funcTypeName != null && funcTypeDefine != null)
				{
					writer.WriteLine();
					this.writeTabs(writer, tabCount + 1);
					this.writeTypeName(writer, funcTypeName, context);

					switch (funcTypeDefine.keyToken.kind)
					{
						case Token.Kind.ObjectKeyword:
						case Token.Kind.EntityKeyword:
							writer.Write(" me = malloc(sizeof(struct ");
							this.writePath(writer, funcTypeDefine);
							writer.Write("));");
							break;

						default: // HACK: Since `me` always assumes `->` right now we just "wrap" the return-type in a pointer.
							writer.Write(" me;");
							//writer.WriteLine(" _me;");
							//this.writeTabs(writer, tabCount + 1);
							//this.writeTypeName(writer, funcTypeName, context);
							//writer.Write("* me = &_me;");
							break;
					}
					this.writeScopeNodes(writer, scope, context, tabCount);

					writer.WriteLine();
					this.writeTabs(writer, tabCount + 1);
					writer.Write("return me;");
					//switch (funcTypeDefine.keyToken.kind)
					//{
					//	case Token.Kind.ObjectKeyword:
					//	case Token.Kind.EntityKeyword: 
					//		writer.Write("return me;");
					//		break;

					//	default:
					//		writer.Write("return me;");
					//		break;
					//}
				}
				else
				{
					this.writeScopeNodes(writer, scope, context, tabCount);
				}
			}
			// ---------------------------------------------------------------------------------------------- //
			else
			{
				this.writeScopeNodes(writer, scope, context, tabCount);
			}

			writer.WriteLine();
			this.writeTabs(writer, tabCount);
			writer.Write('}');
		}
	}

	// ---

	private void writeKeyDefineComment(StreamWriter writer, KeyDefine keyDefine)
	{
		writer.WriteLine();
		writer.Write("/* ");
		this.writeToken(writer, keyDefine.keyToken);
		writer.Write(' ');
		this.writeToken(writer, keyDefine.nameToken);
		writer.Write(" */");
	}

	public override void writeModule(StreamWriter writer, Module module, int tabCount)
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
			//this.writeKeyDefineComment(writer, module); // Header comment.
			this.writeDefinition(writer, module.definition, module, Context.Member, -1);
		}
	}

	private void writeTypeStart(StreamWriter writer, TypeDefine typeDefine)
	{
		if (typeDefine.keyToken.kind == Token.Kind.EnumKeyword)
		{
			writer.Write("enum ");
		}
		else
		{
			writer.Write("struct ");
		}

		this.writePath(writer, typeDefine);
	}

	private void writeTypeDefinition(StreamWriter writer, UsedDefine<TypeDefine> usedType, UsedGenerics? usedGenerics)
	{
		var typeDefine = usedType.define;
		if (typeDefine.definition is EnumScope enumScope)
		{
			this.writeTypeStart(writer, typeDefine);
			this.writeEnumDefineValues(writer, enumScope, 0);
		}
		else if (typeDefine.definition is CodeScope codeScope)
		{
			this.writeTypeStart(writer, typeDefine);
			this.writeGenericsPath(writer, usedGenerics);
			this.writeTypeDefineVars(writer, codeScope, 0);
		}
	}

	public override void writeTypeDefine(StreamWriter writer, TypeDefine typeDefine, int tabCount)
	{
		if (typeDefine.definition is EnumScope enumScope)
		{
			// TODO: Hand extention function declarations here eventually..
		}
		else if (typeDefine.definition is CodeScope codeScope)
		{
			this.writeKeyDefineComment(writer, typeDefine); // Header comment.
			this.writeTypeDefineGlobalVars(writer, codeScope, tabCount);
			this.writeScopeFuncDefines(writer, codeScope, tabCount); // NOTE: We'll only write types into headers.
		}
	}

	private void writeEnumDefineValues(StreamWriter writer, EnumScope enumScope, int tabCount)
	{
		if (enumScope.valueDefines == null) throw new Compiler.Error($"Failed to write EnumDefine values: No values");

		writer.Write(" {");

		tabCount++;
		foreach (var valueDefine in enumScope.valueDefines)
		{
			writer.WriteLine();
			this.writeTabs(writer, tabCount);
			this.writePath(writer, valueDefine);
			writer.Write(',');
		}

		writer.WriteLine();
		writer.WriteLine("};");
	}

	private void writeTypeDefineVars(StreamWriter writer, CodeScope codeScope, int tabCount)
	{
		if (codeScope.varDefines == null) throw new Compiler.Error($"Failed to write TypeDefine variables: No variables");

		writer.Write(" {");
		
		tabCount++;
		foreach (var varDefine in codeScope.varDefines)
		{
			if (varDefine.meToken == null) continue;

			writer.WriteLine();
			this.writeTabs(writer, tabCount);
			this.writeNode(writer, varDefine, Context.Member, tabCount);
			writer.Write(';');
		}

		writer.WriteLine();
		writer.WriteLine("};");
	}

	private void writeTypeDefineGlobalVars(StreamWriter writer, CodeScope codeScope, int tabCount)
	{
		if (codeScope.varDefines == null) return;

		foreach (var varDefine in codeScope.varDefines)
		{
			if (varDefine.meToken != null) continue;

			writer.WriteLine();
			this.writeNode(writer, varDefine, Context.Member, tabCount);
			writer.WriteLine(';');
		}
	}

	private void writeFuncName(StreamWriter writer, FuncDefine funcDef)
	{
		this.writePath(writer, funcDef);

		if (funcDef.parameters != null)
		{
			//writer.Write("__");

			for (int i = 0; i < funcDef.parameters.Count; ++i)
			{
				var paramType = funcDef.parameters[i].typeDefine;
				if (paramType != null)
				{
					writer.Write("_");
					this.writePath(writer, paramType, null);
				}
			}
		}
	}

	public override void writeFuncDefine(StreamWriter writer, FuncDefine funcDef, int tabCount)
	{
		// Skip if function is extern.
		if (funcDef.hasAttribute<ExternAttribute>()) return;

		// Static (C term - file local)
		if (!funcDef.isUsedByOtherModules) writer.Write("static ");

		// Type
		if (funcDef.typeName != null) this.writeTypeName(writer, funcDef.typeName, Context.Function);
		else writer.Write("void");

		// Name
		writer.Write(' ');
		this.writeFuncName(writer, funcDef);

		// Parameters
		writer.Write('(');
		
		var wroteMe = false;
		var wroteParams = false;
		
		if (funcDef.meToken != null && funcDef.ownDefine != null)
		{
			writer.Write("struct ");
			this.writePath(writer, funcDef.ownDefine);
			if (funcDef.ownDefine.keyToken.kind != Token.Kind.StructKeyword) writer.Write('*');
			//writer.Write("* me");
			writer.Write(" me");
			wroteMe = true;
		}
		
		if (funcDef.parameters != null)
		{
			wroteParams = funcDef.parameters.Count > 0;
			for (int i = 0; i < funcDef.parameters.Count; ++i)
			{
				if (i != 0 || wroteMe) writer.Write(", ");
				this.writeParameter(writer, funcDef.parameters[i]);
			}
		}
		
		if (!wroteMe && !wroteParams)
		{
			writer.Write("void"); // Write `void` when empty parameters.
		}

		writer.Write(')');

		// Definition
		if (this.isHeader)
		{
			writer.Write(';'); // NOTE: Don't write definition in header.
		}
		else
		{
			if (funcDef.definition == null)
			{
				throw new Compiler.Error($"Function has no definition: {funcDef.nameToken.toError()}");
			}

			this.writeDefinition(writer, funcDef.definition, funcDef, Context.Function, tabCount);
		}
	}

	private void writeUseExterns(StreamWriter writer, Module module)
	{
		var usedExterns = new List<ExternAttribute>();

		// Add externs from used types.
		if (module.usedTypeDefines != null)
		{
			foreach (var usedType in module.usedTypeDefines)
			{
				this.addModuleUseExterns(usedExterns, usedType.define);
			}
		}

		// Add externs from used funcs.
		if (module.usedFuncDefines != null)
		{
			foreach (var usedFunc in module.usedFuncDefines)
			{
				this.addModuleUseExterns(usedExterns, usedFunc);
			}
		}

		// Add externs from used vars.
		if (module.usedVarDefines != null)
		{
			foreach (var usedVar in module.usedVarDefines)
			{
				this.addModuleUseExterns(usedExterns, usedVar);
			}
		}

		// Write the externs as #includes.
		foreach (var externAttr in usedExterns)
		{
			this.writeUseExtern(writer, externAttr);
		}
	}

	private void addModuleUseExterns(List<ExternAttribute> usedExterns, NamedDefine namedDefine)
	{
		var ownModule = namedDefine.ownModule;

		if (ownModule == null) return;
		if (ownModule.usedUseExtern == null) return;

		foreach (var ownModuleExtern in ownModule.usedUseExtern)
		{
			var ownModuleExternToken = ownModuleExtern.nameLiteral.token;
			if (!usedExterns.Any(e => e.nameLiteral.token.isText(ownModuleExternToken)))
			{
				usedExterns.Add(ownModuleExtern);
			}
		}
	}

	private void writeUseExtern(StreamWriter writer, ExternAttribute externAttr)
	{
		writer.Write("#include ");
		this.writeLiteral(writer, externAttr.nameLiteral);
		writer.WriteLine();
	}

	public override void writeUseDefine(StreamWriter writer, UseDefine useDef, int tabCount)
	{
		//var externAttr = useDef.getAttribute<ExternAttribute>();
		//if (externAttr != null)
		//{
		//	writer.Write("#include ");
		//	this.writeLiteral(writer, externAttr.nameLiteral);
		//}
		//else
		//{
		//	if (useDef.definition == null)
		//	{
		//		throw new Compiler.Error($"Use definition is null: {useDef.keyToken.toError()}");
		//	}

		//	writer.Write("/* use ");
		//	this.writeNode(writer, useDef.definition, Context.Definition);
		//	writer.WriteLine(" */");
		//}
	}

	public override void writeVarDefine(StreamWriter writer, VarDefine varDef, Context context, int tabCount)
	{
		this.writeTypeName(writer, varDef.typeName!, context);
		writer.Write(' ');

		if (varDef.meToken != null)
		{
			writer.Write('_');
			this.writeToken(writer, varDef.nameToken);
		}
		else
		{
			if (varDef.ownDefine is FuncDefine)
			{
				writer.Write('_');
				this.writeToken(writer, varDef.nameToken);
			}
			else
			{
				this.writePath(writer, varDef);
			}

			if (varDef.assignment != null)
			{
				this.writeAssignment(writer, varDef.assignment, varDef);
			}
		}
	}

	public override void writeParameter(StreamWriter writer, Parameter parameter)
	{
		this.writeTypeName(writer, parameter.typeName!, Context.Parameter);
		writer.Write(' ');

		writer.Write('_');
		this.writeToken(writer, parameter.nameToken);
	}

	// ---

	public override void writeParentheses(StreamWriter writer, Parentheses parentheses, Context context)
	{
		writer.Write('(');
		this.writeNode(writer, parentheses.node, context);
		writer.Write(')');
	}

	// ---

	public override void writeName(StreamWriter writer, Name name)
	{
		this.writeNameImpl(writer, name, false);
	}

	private void writeNameImpl(StreamWriter writer, Name name, bool nameOnly)
	{
		if (name.define == null)
		{
			throw new Compiler.Error($"Name's define is null: {name.token.toError()}");
		}

		if (name.isMe)
		{
			writer.Write("me");
			return;
		}

		if (!nameOnly)
		{
			var externAttr = name.define.getAttribute<ExternAttribute>();
			if (externAttr != null)
			{
				this.writeExtern(writer, externAttr);
				return;
			}
		}

		if (name.define is VarDefine nameVarDefine)
		{
			if (!nameVarDefine.isGlobal())
			{
				writer.Write('_');
				this.writeToken(writer, name.define.nameToken);
			}
			else
			{
				this.writePath(writer, nameVarDefine);
			}
		}
		else if (name.define is Parameter nameParamDefine)
		{
			writer.Write('_');
			this.writeToken(writer, name.define.nameToken);
		}
		else if (name.define is EnumValueDefine enumValueDef)
		{
			throw new Exception(enumValueDef.nameToken.toError());
			this.writePath(writer, enumValueDef);
		}
		else if (name.define is FuncDefine nameFuncDefine)
		{
			this.writePath(writer, nameFuncDefine);
		}
		else if (name.define is KeyDefine nameKeyDefine && nameKeyDefine.meToken == null)
		{
			if (!nameOnly && name.define is TypeDefine nameTypeDef)
			{
				this.writeTypeStart(writer, nameTypeDef);
			}
			else
			{
				this.writePath(writer, nameKeyDefine);
			}
		}
		else
		{
			//writer.Write('_');
			//this.writeToken(writer, name.define.nameToken);
			throw new Compiler.Error($"Name's define is unknown: {name.token.toError()}");
		}
	}

	public override void writeTypeName(StreamWriter writer, TypeName typeName, Context context)
	{
		this.writeName(writer, typeName);

		if (typeName.genericArgs != null)
		{
			//writer.Write('[');
			//writer.Write("__");
			for (int i = 0; i < typeName.genericArgs.Length; ++i)
			{
				var genericTypeName = typeName.genericArgs[i].typeName;
				//if (genericTypeName != null)
				{
					writer.Write('_');
					if (genericTypeName != null) this.writeNameImpl(writer, genericTypeName, true);
				}
				//this.writeTypeNode(writer, typeName.generics[i], context);
			}
			//writer.Write(']');
		}

		var typeDefine = typeName.typeDefine;
		if (typeDefine != null)
		{
			if (this.isTypeDefinePointer(typeDefine, context)) writer.Write('*');
		}

		if (typeName.typeMarks != null)
		{
			foreach (var typeMark in typeName.typeMarks)
			{
				if (typeMark.pointerToken != null) writer.Write("*");
			}
		}
	}

	private void writeCallFuncName(StreamWriter writer, FuncDefine funcDefine)
	{
		var funcExtern = funcDefine.getAttribute<ExternAttribute>();
		if (funcExtern != null)
		{
			this.writeExtern(writer, funcExtern);
		}
		else
		{
			this.writeFuncName(writer, funcDefine);
		}
	}

	private void writeNodePointerMarks(StreamWriter writer, TypeName argTypeName, TypeName paramTypeName, Context context)
	{
		var argPointerCount = this.getTypeNamePointerCount(argTypeName!, context);
		var paramPointerCount = this.getTypeNamePointerCount(paramTypeName, context);
		var pointerCountDiff = paramPointerCount - argPointerCount;

		if (pointerCountDiff > 0)
		{
			//for (int i = 0; i < pointerCountDiff; ++i) writer.Write('&');
			if (pointerCountDiff > 1) throw new Compiler.Error("Failed to write pointer address: Too much depth");
			writer.Write('&');
		}
		else if (pointerCountDiff < 0)
		{
			for (int i = 0; i > pointerCountDiff; --i) writer.Write('*');
		}
	}

	private bool isTypeNamePointer(TypeName typeName, Context context)
	{
		switch (context)
		{
			case Context.Member:
				return typeName.isPointerWhenMember();

			case Context.Function:
			case Context.Parameter:
				return typeName.isPointerWhenPassed();
		}

		return false;
	}

	private bool isTypeDefinePointer(TypeDefine typeDef, Context context)
	{
		switch (context)
		{
			case Context.Member:
				return typeDef.isPointerWhenMember();

			case Context.Function:
			case Context.Parameter:
				return typeDef.isPointerWhenPassed();
		}

		return false;
	}

	private int getTypeNamePointerCount(TypeName typeName, Context context)
	{
		var defaultCount = (this.isTypeDefinePointer(typeName.typeDefine!, context)) ? 1 : 0;
		var typeMarksCount = (typeName.typeMarks != null) ? typeName.typeMarks.Length : 0;
		return defaultCount + typeMarksCount;
	}

	public override void writeCall(StreamWriter writer, Call call)
	{
		if (call.funcDefine == null) throw new Compiler.Error($"Call has no function definition.");

		this.writeCallFuncName(writer, call.funcDefine);
		writer.Write('(');

		// Me argument.
		var meNode = call.node.findMeNode();
		if (meNode != null)
		{
			//hasMe = true;
			//if (!meNode.isPointerArgument()) writer.Write('&');
			this.writeNode(writer, meNode, Context.Function);
		}

		// Func arguments.
		if (call.arguments != null &&
			call.funcDefine != null &&
			call.funcDefine.parameters != null &&
			call.funcDefine.parameters.Count == call.arguments.Count)
		{
			for (int i = 0; i < call.arguments.Count; ++i)
			{
				if (i != 0 || meNode != null) writer.Write(", ");

				var argument = call.arguments[i];
				var parameter = call.funcDefine.parameters[i];

				var argTypeName = argument.getTypeName();
				if (argTypeName != null && argument.hasMemoryAddress())
				{
					var paramTypeName = parameter.getTypeName();
					this.writeNodePointerMarks(writer, argTypeName, paramTypeName!, Context.Function);
				}
				this.writeNode(writer, argument, Context.Function);
			}
		}
		
		writer.Write(')');
	}

	private void writeUniaryOperatorCall(StreamWriter writer, UniaryOperator oper)
	{
		if (oper.funcDefine == null) throw new Compiler.Error($"Call operator has no function definition: {oper.token.toError()}");
		//if (oper.funcDefine.parameters != null) throw new Compiler.Error($"Call operator function has parameters: {oper.token.toError()}");

		var meNode = oper.node;

		this.writeCallFuncName(writer, oper.funcDefine);
		writer.Write('(');

		// Me argument (operator NodeA).
		this.writeNode(writer, meNode, Context.Function);

		writer.Write(')');
	}

	private void writeOperatorCall(StreamWriter writer, Operator oper)
	{
		if (oper.funcDefine == null) throw new Compiler.Error($"Call operator has no function definition: {oper.token.toError()}");
		if (oper.funcDefine.parameters == null) throw new Compiler.Error($"Call operator function has not parameters: {oper.token.toError()}");
		if (oper.funcDefine.parameters.Count != 1) throw new Compiler.Error($"Call operator function incorrect parameters: {oper.token.toError()}");

		var meNode = oper.nodeA;

		this.writeCallFuncName(writer, oper.funcDefine);
		writer.Write('(');

		// Me argument (operator NodeA).
		this.writeNode(writer, meNode, Context.Function);

		writer.Write(", ");

		// Func argument (operator NodeB).
		var argument = oper.nodeB;
		var parameter = oper.funcDefine.parameters[0];

		var argTypeName = argument.getTypeName();
		if (argTypeName != null&& argument.hasMemoryAddress())
		{
			var paramTypeName = parameter.getTypeName();
			this.writeNodePointerMarks(writer, argTypeName, paramTypeName!, Context.Function);
		}
		this.writeNode(writer, argument, Context.Function);

		writer.Write(')');
	}

	// ---

	public override void writeUniaryOperator(StreamWriter writer, UniaryOperator uniOper, Context context)
	{
		if (uniOper.funcDefine != null)
		{
			this.writeUniaryOperatorCall(writer, uniOper);
		}
		else
		{
			this.writeToken(writer, uniOper.token);
			this.writeNode(writer, uniOper.node, context);
		}
	}

	public override void writeOperator(StreamWriter writer, Operator oper, Context context)
	{
		if (oper.token.kind == Token.Kind.DotOperator)
		{
			this.writeDotOperator(writer, oper, context);
		}
		else if (oper.funcDefine != null)
		{
			this.writeOperatorCall(writer, oper);
		}
		else
		{
			//var notEqualOper = (oper.token.kind != Token.Kind.EqualOperator);
			//if (notEqualOper && oper.nodeA.hasMemoryAddress())
			//{
			//	this.writeNodePointerMarks(writer, nodeATypeName!, nodeBTypeName!, Context.Function);
			//}
			this.writeNode(writer, oper.nodeA, context);

			writer.Write(' ');
			switch (oper.token.kind)
			{
				case Token.Kind.AndKeyword: writer.Write("&&"); break;
				case Token.Kind.OrKeyword: writer.Write("||"); break;

				default:
					this.writeToken(writer, oper.token);
					break;
			}
			writer.Write(' ');

			var nodeBTypeName = oper.nodeB.getTypeName();
			if (nodeBTypeName != null && oper.nodeB.hasMemoryAddress())
			{
				var nodeATypeName = oper.nodeA.getTypeName();
				this.writeNodePointerMarks(writer, nodeBTypeName, nodeATypeName!, Context.Function);
			}
			this.writeNode(writer, oper.nodeB, context);
		}
		//else
		//{
		//	if (oper.funcDefine != null)
		//	{
		//		this.writeOperatorCall(writer, oper);
		//	}
		//	else
		//	{
		//		this.writeNode(writer, oper.nodeA, context);

		//		writer.Write(' ');
		//		this.writeToken(writer, oper.token);
		//		writer.Write(' ');

		//		this.writeNode(writer, oper.nodeB, context);
		//	}

		//}
	}

	private void writeDotOperator(StreamWriter writer, Operator oper, Context context, bool writeDot = false)
	{
		//writer.Write("/*::- ");
		//writer.Write(oper.nodeA.GetType().Name);
		//writer.Write(" -::*/");

		if (oper.nodeA is Name nodeAName)
		{
			//if (nodeAName.isMember())
			if (nodeAName is not TypeName)
			{
				this.writeName(writer, nodeAName);
				this.writeDotSymbol(writer, nodeAName, context);
			}

			//this.writeNode(writer, oper.nodeB, context);
		}
		else if (oper.nodeA is Operator nodeAOper)
		{
			if (nodeAOper.token.kind == Token.Kind.DotOperator)
			{
				this.writeDotOperator(writer, nodeAOper, context, true);
			}

			//if (nodeAOper.nodeB is Name nodeAOperNameB)
			//{
			//	if (nodeAOperNameB.isMember())
			//	{
			//		this.writeNode(writer, nodeAOperNameB, context);
			//		this.writeDotSymbol(writer, nodeAOperNameB);
			//	}
			//	else
			//	{
			//		this.writeOperator(writer, nodeAOper, context);

			//		if (oper.nodeB is Name nodeBOper)
			//		{
			//			this.writeDotSymbol(writer, nodeBOper);
			//		}
			//	}
			//}

			//this.writeNode(writer, oper.nodeB, context);
		}
		else
		{
			throw new Compiler.Error($"Failed to write DotOperator - {oper.token.toError()}");
		}

		if (oper.nodeB is Name nodeBName && nodeBName is not TypeName)
		{
			//this.writeNode(writer, oper.nodeB, context);
			this.writeName(writer, nodeBName);
			if (writeDot) this.writeDotSymbol(writer, nodeBName, context);
		}
		else
		{
			//throw new Compiler.Error($"Failed to write DotOperator - {oper.token.toError()}");
		}
	}

	private void writeDotSymbol(StreamWriter writer, Node nodeA, Context context)
	{
		//var nodeATypeName = nodeA.findTypeName();
		//if (nodeATypeName == null) throw new Compiler.Error("Failed to write `.` operator: Node has no type name.");

		//if (nodeATypeName.typeDefine != null)
		//{
		//	writer.Write(nodeATypeName.isPointerType() ? "->" : '.');
		//}

		var nodeATypeName = nodeA.getTypeName();
		writer.Write(this.isTypeNamePointer(nodeATypeName!, context) ? "->" : '.');

		//var nodeAName = nodeA.findTail<Name>();
		//if (nodeAName == null) throw new Compiler.Error("Failed to write `.` operator: Node is not Name.");

		//if (nodeAName.isMe)
		//{
		//	if (nodeAName.define == null) throw new Compiler.Error($"Failed to write `.` operator: Me define is null {nodeAName.token.toError()}");
		//	if (nodeAName.define is TypeDefine nodeATypeDef && nodeATypeDef.keyToken.kind == Token.Kind.StructKeyword) writer.Write('.');
		//	else writer.Write("->");
		//}
		//else if (nodeAName.define is TypedDefine nodeATyped && nodeATyped.isPointerLocalVariable())
		//{
		//	writer.Write("->");
		//}
		//else
		//{
		//	writer.Write('.');
		//}
	}

	//private void writeDotOperatorToken(TypeDefine typeDefine)
	//{
	//	switch (typeDefine.keyToken?.kind)
	//	{
	//		case Token.Kind.AspectKeyword:
	//		case Token.Kind.ObjectKeyword:
	//			writer.Write("->");
	//			break;

	//		default:
	//			writer.Write('.');
	//			break;
	//	}

	//	//if (defineA is not Module && defineA is not TypeDefine)
	//	//if (defineA is Parameter parameterA)
	//	//{
	//	//	// NOTE: For now we assume ALL parameters are passed as pointers.
	//	//	// TODO: Support Copy types in parameters.
	//	//	this.writeNode(writer, oper.nodeA);
	//	//	writer.Write("->");
	//	//}
	//	//else if (defineA is VarDefine varDefineA && varDefineA.typeNode != null)
	//	//{
	//	//	var typeNameA = TypeName.fromTypeNode(varDefineA.typeNode);
	//	//	if (typeNameA != null)
	//	//	{
	//	//		this.writeNode(writer, oper.nodeA);

	//	//		// TODO: Detect the type itself is a "Heap Object" in addition to type marks.
	//	//		if (typeNameA.typeMarkToken != null) writer.Write("->");
	//	//		else writer.Write('.');
	//	//	}
	//	//}
	//}

	// ---

	public override void writeLiteral(StreamWriter writer, Literal literal)
	{
		//this.writeToken(writer, literal.token);
		switch (literal.token.kind)
		{
			case Token.Kind.TrueLiteral: writer.Write("1"); break;
			case Token.Kind.FalseLiteral: writer.Write("0"); break;
			case Token.Kind.NoneLiteral: writer.Write("0"); break;
			default:
				//writer.Write('`');
				this.writeToken(writer, literal.token);
				//writer.Write('`');
				break;
		}
	}

	// ---

	public override void writeIfAction(StreamWriter writer, IfAction ifAction, int tabCount)
	{
		writer.Write("if ");

		if (ifAction.condition != null)
		{
			writer.Write('(');
			this.writeNode(writer, ifAction.condition, Context.Function);
			writer.Write(')');
		}

		this.writeScope(writer, ifAction.definition, Context.Function, tabCount);
	}

	public override void writeElseAction(StreamWriter writer, ElseAction elseAction, int tabCount)
	{
		writer.Write("else ");

		if (elseAction.condition != null)
		{
			writer.Write("if (");
			this.writeNode(writer, elseAction.condition, Context.Function);
			writer.Write(')');
		}

		this.writeScope(writer, elseAction.definition, Context.Function, tabCount);
	}

	public override void writeForAction(StreamWriter writer, ForAction forAction, int tabCount)
	{
		writer.Write("while (");
		if (forAction.condition != null)
		{
			this.writeNode(writer, forAction.condition, Context.Function);
		}
		else
		{
			writer.Write('1');
		}
		writer.Write(')');

		this.writeScope(writer, forAction.definition, Context.Function, tabCount);
	}

	public override void writeBreakAction(StreamWriter writer, BreakAction returnAction, int tabCount)
	{
		writer.Write("break");
	}

	public override void writeReturnAction(StreamWriter writer, ReturnAction returnAction, int tabCount)
	{
		writer.Write("return");

		if (returnAction.result != null)
		{
			writer.Write(' ');
			this.writeNode(writer, returnAction.result, Context.Function);
		}
	}
}
