namespace Ez;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Security.Principal;
using System.Xml.Linq;
using static Ez.Builder;

public class Builder_C : Builder // TODO: Inherit from `StreamWriter` and `IBuilder` interface.
{
	private bool isHeader = true; // HACK: This is used to write out forward-declarations. TODO: Make a `writeFuncDefinition` function explicitly or something.
	private TypeDefine? activeGenericTypeDefine;
	private UsedGenerics? activeGenerics;
	private bool suppressGenericPathSuffix;

	private const string sourcePathName = "src";
	private const string objectPathName = "obj";

	private const string baseName = "base";
	//private const string ctorName = "__init";

	public Builder_C(string cachePath, Module module) : base(cachePath, module)
	{}

	// ---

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
				writer.WriteLine("#include <stdint.h>");
				writer.WriteLine("#include <string.h>");
				writer.WriteLine("#include <stdlib.h>");

				writeEzWeakHeader(writer); // Write temporary `EzWeak` header for weak (`!`) fat-pointer implimentation.

				this.writeModuleUsedTypes(writer, module); // Write type definitions.
				this.writeModuleUsedFunctions(writer, module); // Write function forward-declares.
				this.writeModuleUsedGlobalVars(writer, module); // Write local variables from this module.
				this.writeModuleUsedExternalGlobalVars(writer, module); // Write extern variables NOT from this module.

				// Write the module contents.
				this.isHeader = false;
				this.writeModule(writer, module, 0);

				// Write C main function.
				if (module == Compiler.mainModule)
				{
					var mainFunc = Compiler.findMainFunc();

					writer.WriteLine();
					this.writeComment(writer, "Application Entry", 0);

					writer.WriteLine();
					writer.WriteLine("int main(void) {");
							
					writeTabs(writer, 1);
					this.writeFuncName(writer, mainFunc);
					writer.WriteLine("();");

					writeTabs(writer, 1);
					writer.WriteLine("return 0;");
					writer.WriteLine("}");
				}
			}
		}
	}

	// ---

	// NOTE: These `EzWeak` variables are a HACK and need to be replaced in the future with properly resovled sub-structure of `genID`, however
	// for that we'll need more generic type restriction features and possible other casting features added. So this is the "working solution" for now.

	private const string EzWeak_Type = "EzWeak"; // NOTE: Renamed to `EzWeak2` to temporarily avoid conflicts with `Ez.Weak` type in standard lib.
	private const string EzWeak_genID_Type = "uintptr_t"; // HACK: Must match `Object`/`Entity` type's `genID` field size.
	private const string EzWeak_initCall = EzWeak_Type;
	private const string EzWeak_genIDCall = "EzWeak_genID";
	private const string EzWeak_isValidCall = "EzWeak_isValid";
	private const string EzWeak_isEqualCall = "EzWeak_isEqual";
	private const string EzWeak_checkedPtrCall = "EzWeak_checkedPtr";

	private static void writeEzWeakHeader(StreamWriter writer)
	{
		writer.WriteLine($"struct {EzWeak_Type} {{ void *ptr; {EzWeak_genID_Type} genID; }};");
		writer.WriteLine($"static inline {EzWeak_genID_Type} {EzWeak_genIDCall}(const void *ptr) {{ {EzWeak_genID_Type} id; memcpy(&id, ptr, sizeof id); return id; }}");
		writer.WriteLine($"static inline struct {EzWeak_Type} {EzWeak_initCall}(void *ptr) {{ return (struct {EzWeak_Type}){{ ptr, ptr ? {EzWeak_genIDCall}(ptr) : 0 }}; }}");
		writer.WriteLine($"static inline int {EzWeak_isValidCall}(struct {EzWeak_Type} ref) {{ return ref.ptr && {EzWeak_genIDCall}(ref.ptr) == ref.genID; }}");
		writer.WriteLine($"static inline int {EzWeak_isEqualCall}(struct {EzWeak_Type} a, struct {EzWeak_Type} b) {{ return a.ptr == b.ptr && a.genID == b.genID; }}");
		writer.WriteLine($"static inline void *{EzWeak_checkedPtrCall}(struct {EzWeak_Type} ref) {{ if (!{EzWeak_isValidCall}(ref)) abort(); return ref.ptr; }}");
	}

	// ---

	public override void writeComment(StreamWriter writer, string comment, int tabCount)
	{
		//writer.WriteLine();
		writeTabs(writer, tabCount);
		writer.Write("/* ");
		writer.Write(comment);
		writer.Write(" */");
	}

	public override void writeStatement(StreamWriter writer, Node node, DefineContext context, int tabCount)
	{
		var isDefConstant = (node is VarDefine varDef && varDef.isDef());

		if (!isDefConstant && 
			node is not UseDefine &&
			node is not TypeDefine)
		{
			writer.WriteLine();
			writeTabs(writer, tabCount);
		}

		this.writeNode(writer, node, context, tabCount);

		if (!isDefConstant &&
			node is not Module &&
			node is not UseDefine &&
			node is not TypeDefine &&
			node is not FuncDefine &&
			node is not BranchAction)
		{
			writer.Write(';');
		}
	}

	// ---

	protected override void writeGenericPathSuffix(StreamWriter writer, NamedDefine named)
	{
		if (this.suppressGenericPathSuffix) return;
		if (this.activeGenericTypeDefine != null && named == this.activeGenericTypeDefine && this.activeGenerics != null)
		{
			this.writeGenericsPath(writer, this.activeGenerics);
		}
	}

	private TypeName? resolveActiveTypeName(TypeName? typeName)
	{
		if (typeName == null) return null;

		if (this.activeGenericTypeDefine != null && this.activeGenerics != null)
		{
			if (typeName.define is GenericDefine genDef &&
				genDef.ownDefine == this.activeGenericTypeDefine &&
				genDef.index < this.activeGenerics.typeNames.Length)
			{
				var argTypeName = this.activeGenerics.typeNames[genDef.index];
				if (typeName.typeMarks == null) return argTypeName;

				var combinedMarks = TypeName.combineTypeMarks(argTypeName.typeMarks, typeName.typeMarks);
				return new TypeName(argTypeName.token, argTypeName.genericArgs, combinedMarks)
				{
					define = argTypeName.define,
					typeDefine = argTypeName.typeDefine
				};
			}

			if (typeName.genericArgs != null)
			{
				var changed = false;
				var newArgs = new Generic[typeName.genericArgs.Length];
				for (int i = 0; i < typeName.genericArgs.Length; ++i)
				{
					var origArgName = typeName.genericArgs[i].typeName;
					var subArgName = this.resolveActiveTypeName(origArgName);
					if (subArgName != null && subArgName != origArgName)
					{
						changed = true;
						newArgs[i] = new Generic(subArgName) { typeName = subArgName };
					}
					else
					{
						newArgs[i] = typeName.genericArgs[i];
					}
				}

				if (changed)
				{
					var substituted = new TypeName(typeName.token, newArgs, typeName.typeMarks)
					{
						define = typeName.define,
						typeDefine = typeName.typeDefine
					};

					var actualTypeDef = substituted.getTypeDefine();
					if (actualTypeDef != null && substituted.hasConcreteGenericArgs())
					{
						actualTypeDef.findOrAddGenerics(substituted);
					}

					return substituted;
				}
			}
		}

		return typeName;
	}

	private int getResolvedPointerDepth(Node node, DefineContext context)
	{
		var effectiveContext = context;
		if (effectiveContext == DefineContext.Function)
		{
			var isMethodReceiverMe = node is Name meName && meName.isMe && meName.define is TypeDefine;
			var isDirectIndirectParam = node is Name paramName && paramName.define is ParamDefine paramDef && paramDef.isIndirectRef();
			if (!isMethodReceiverMe && !isDirectIndirectParam)
			{
				effectiveContext = DefineContext.Member;
			}
		}

		var resolvedTypeName = this.resolveActiveTypeName(node.getTypeName());
		if (resolvedTypeName != null && node.getTypeDefine() is GenericDefine)
		{
			var baseDepth = node.getPointerDepth(effectiveContext, 0);
			var rawTypeDepth = node.getTypeName()!.getPointerDepth(effectiveContext, 0);
			var bracketAdjustment = baseDepth - rawTypeDepth;
			return resolvedTypeName.getPointerDepth(effectiveContext, bracketAdjustment);
		}
		return node.getPointerDepth(effectiveContext, 0);
	}

	private void writeMangledTypePath(StreamWriter writer, TypeName typeName)
	{
		var resolved = this.resolveActiveTypeName(typeName)!;
		var typeDef = resolved.getTypeDefine();
		if (typeDef == null) throw new Compiler.Error($"Failed to resolve TypeDefine for mangled path: {typeName.token.toError()}");

		var prevSuppress = this.suppressGenericPathSuffix;
		this.suppressGenericPathSuffix = true;
		this.writePath(writer, typeDef);
		this.suppressGenericPathSuffix = prevSuppress;

		if (resolved.genericArgs != null)
		{
			foreach (var arg in resolved.genericArgs)
			{
				if (arg.typeName != null)
				{
					writer.Write('_');
					this.writeMangledTypePath(writer, arg.typeName);
				}
			}
		}
	}

	private void writeGenericsPath(StreamWriter writer, UsedGenerics? usedGenerics)
	{
		if (usedGenerics == null) return;

		foreach (var argTypeName in usedGenerics.typeNames)
		{
			writer.Write('_');
			this.writeMangledTypePath(writer, argTypeName);
		}
	}

	private void writeModuleUsedTypes(StreamWriter writer, Module module)
	{
		if (module.usedTypeDefines == null) return;

		var hasUsedTypes = false;

		// Write struct forward-declares.
		foreach (var usedType in module.usedTypeDefines)
		{
			if (usedType.define.isEnum()) continue; // Skip enums.
			if (usedType.define.isAlias()) continue; // Skip aliases.
			if (usedType.define.hasAttribute<ExternAttribute>()) continue; // Skip externs.
			if (usedType.define.isGeneric() && usedType.generics == null) continue; // Skip uninstantiated generics.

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
					var prevTypeDef = this.activeGenericTypeDefine;
					var prevGenerics = this.activeGenerics;
					this.activeGenericTypeDefine = usedType.define;
					this.activeGenerics = generic;

					this.writeTypeStart(writer, usedType.define);
					writer.WriteLine(";");

					this.activeGenericTypeDefine = prevTypeDef;
					this.activeGenerics = prevGenerics;
				}
			}
		}

		if (hasUsedTypes)
		{
			// Write struct definitions.
			foreach (var usedType in module.usedTypeDefines)
			{
				if (usedType.define.isAlias()) continue; // Skip aliases.
				if (usedType.define.hasAttribute<ExternAttribute>()) continue; // Skip externs.
				if (usedType.define.isGeneric() && usedType.generics == null) continue; // Skip uninstantiated generics.

				if (usedType.generics == null)
				{
					this.writeTypeDefinition(writer, usedType, null);
				}
				else
				{
					foreach (var usedGeneric in usedType.generics)
					{
						var prevTypeDef = this.activeGenericTypeDefine;
						var prevGenerics = this.activeGenerics;
						this.activeGenericTypeDefine = usedType.define;
						this.activeGenerics = usedGeneric;

						this.writeTypeDefinition(writer, usedType, usedGeneric);

						this.activeGenericTypeDefine = prevTypeDef;
						this.activeGenerics = prevGenerics;
					}
				}
			}
		}

		// Write member-take helpers for any extern object types (e.g. `Text`).
		foreach (var usedType in module.usedTypeDefines)
		{
			if (!usedType.define.usesMemberTake) continue;
			if (!usedType.define.hasAttribute<ExternAttribute>()) continue;

			this.writeMemberTakeHelper(writer, usedType.define);
		}
	}

	private void writeModuleUsedFunctions(StreamWriter writer, Module module)
	{
		if (module.usedFuncDefines == null) return;

		var hasUsedFunctions = false;

		foreach (var funcDefine in module.usedFuncDefines)
		{
			if (funcDefine.hasAttribute<ExternAttribute>()) continue; // Skip externs.

			if (funcDefine.ownDefine is TypeDefine ownerTypeDef && ownerTypeDef.isGeneric())
			{
				var usedType = module.usedTypeDefines?.Find(u => u.define == ownerTypeDef);
				var genericsList = usedType?.generics ?? ownerTypeDef.usedGenerics;
				if (genericsList == null) continue;

				foreach (var usedGeneric in genericsList)
				{
					if (!hasUsedFunctions)
					{
						hasUsedFunctions = true;
						this.writeComment(writer, "Used Functions", 0);
					}

					var prevTypeDef = this.activeGenericTypeDefine;
					var prevGenerics = this.activeGenerics;
					this.activeGenericTypeDefine = ownerTypeDef;
					this.activeGenerics = usedGeneric;

					writer.WriteLine();
					this.writeFuncDefine(writer, funcDefine, 0);

					this.activeGenericTypeDefine = prevTypeDef;
					this.activeGenerics = prevGenerics;
				}
				continue;
			}

			if (!hasUsedFunctions)
			{
				hasUsedFunctions = true;
				this.writeComment(writer, "Used Functions", 0);
			}

			writer.WriteLine();
			this.writeFuncDefine(writer, funcDefine, 0);
		}
	}

	private void writeModuleUsedGlobalVars(StreamWriter writer, Module module)
	{
		if (module.usedTypeDefines == null) return;

		// Write type global vars.
		writer.WriteLine();
		this.writeComment(writer, "Local Globals", 0);

		foreach (var usedType in module.usedTypeDefines)
		{
			if (usedType.define.ownModule != module) continue;
			if (usedType.define.definition is CodeScope codeScope)
			{
				if (!usedType.define.isGeneric()) this.writeTypeDefineGlobalVars(writer, codeScope, 0);
				else if (usedType.define.usedGenerics is { } specializations)
				{
					var previousType = this.activeGenericTypeDefine;
					var previousGenerics = this.activeGenerics;
					this.activeGenericTypeDefine = usedType.define;
					foreach (var specialization in specializations)
					{
						this.activeGenerics = specialization;
						this.writeTypeDefineGlobalVars(writer, codeScope, 0);
					}
					this.activeGenericTypeDefine = previousType;
					this.activeGenerics = previousGenerics;
				}
			}
		}
	}

	private void writeModuleUsedExternalGlobalVars(StreamWriter writer, Module module)
	{
		if (module.usedVarDefines == null) return;

		var hasUsedExternGlobalVars = false;

		foreach (var varDefine in module.usedVarDefines)
		{
			if (varDefine.meToken != null) continue;
			if (varDefine.isDef()) continue;
			if (varDefine.ownModule == module && varDefine != Compiler.ezVar_freeDepth) continue;
			if (varDefine.hasAttribute<ExternAttribute>()) continue; // Skip externs.

			if (!hasUsedExternGlobalVars)
			{
				hasUsedExternGlobalVars = true;

				writer.WriteLine();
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

	public override void writeDefinition(StreamWriter writer, Definition definition, NamedDefine namedDefine, DefineContext context, int tabCount)
	{
		if (definition is Assignment assignment) this.writeAssignment(writer, assignment, namedDefine, context);
		else if (definition is EnumScope enumScope) this.writeScope(writer, enumScope, context, tabCount);
		else if (definition is CodeScope codeScope) this.writeScope(writer, codeScope, context, tabCount);
	}

	public override void writeAssignment(StreamWriter writer, Assignment assignment, NamedDefine define, DefineContext context)
	{
		writer.Write(" = ");

		var assignNode = assignment.node;
		var defineTypeName = this.resolveActiveTypeName(define.getTypeName());
		if (this.writeWeakConversion(writer, assignNode, defineTypeName, context, define is VarDefine variable && variable.isGlobal())) return;
		var defineTypeDef = defineTypeName?.getTypeDefine();
		var definePointerDepth = this.getResolvedPointerDepth(define, context);

		if (context != DefineContext.Generic &&
			defineTypeDef != null &&
			this.writeUpcastNode(writer, assignNode, defineTypeDef, definePointerDepth))
		{
			return;
		}

		var assignTypeName = this.resolveActiveTypeName(assignNode.getTypeName());
		if (assignTypeName != null && assignNode.hasMemoryAddress() && context != DefineContext.Generic)
		{
			var assignPointerDepth = this.getResolvedPointerDepth(assignNode, context);
			this.writePointerMarks(writer, assignTypeName, assignPointerDepth, defineTypeName!, definePointerDepth);
		}

		this.writeNode(writer, assignNode, DefineContext.Function);
		//this.writeNode(writer, assignNode, Context.Definition);
	}

	public override void writeScope(StreamWriter writer, Scope scope, DefineContext context, int tabCount)
	{
		if (scope.owner is Module)
		{
			this.writeScopeNodes(writer, scope, context, -1);
		}
		else
		{
			//if (scope.nodes.Count <= 0) writer.Write(" {}");

			writer.Write(" {");
			if (scope.owner is FreeScope)
			{
				writer.WriteLine();
				writeTabs(writer, tabCount + 1);
				writer.Write("++");
				this.writePath(writer, Compiler.ezVar_freeDepth!);
				writer.Write(';');
			}

			//// Special constructor injection ---------------------------------------------------------------- //
			//if (scope.owner is FuncDefine funcDef && funcDef.keyToken.kind == Token.Kind.InitKeyword && funcDef.typeNode != null)
			//{
			//	var funcTypeName = funcDef.typeName;
			//	var funcTypeDefine = funcDef.typeDefine;
			//	if (funcTypeName != null && funcTypeDefine != null)
			//	{
			//		writer.WriteLine();
			//		writeTabs(writer, tabCount + 1);
			//		this.writeTypeName(writer, funcTypeName, context);

			//		switch (funcTypeDefine.keyToken.kind)
			//		{
			//			case Token.Kind.ObjectKeyword:
			//			case Token.Kind.EntityKeyword:
			//				writer.Write(" me = malloc(sizeof(struct ");
			//				this.writePath(writer, funcTypeDefine);
			//				writer.Write("));");
			//				break;

			//			default:
			//				writer.Write(" me;");
			//				break;
			//		}

			//		if (funcTypeDefine.keyToken.kind == Token.Kind.EntityKeyword)
			//		{
			//			writer.WriteLine();
			//			writeTabs(writer, tabCount + 1);
			//			writer.Write("// TODO: Add entity to entity list.");
			//		}

			//		this.writeScopeNodes(writer, scope, context, tabCount);

			//		writer.WriteLine();
			//		writeTabs(writer, tabCount + 1);
			//		writer.Write("return me;");
			//	}
			//	else
			//	{
			//		this.writeScopeNodes(writer, scope, context, tabCount);
			//	}
			//}
			//// ---------------------------------------------------------------------------------------------- //
			//else
			{
				this.writeScopeNodes(writer, scope, context, tabCount);
			}
			if (scope is CodeScope codeScope)
				this.writeScopeExitFrees(writer, codeScope.scopeExitFrees, tabCount + 1);
			if (scope.owner is FreeScope freeScope) this.writeFreeScopeExit(writer, freeScope, tabCount + 1);

			writer.WriteLine();
			writeTabs(writer, tabCount);
			writer.Write('}');
		}
	}

	// ---

	private void writeTypeDefineComment(StreamWriter writer, TypeDefine typeDefine)
	{
		writer.WriteLine();
		writer.Write("/* ");
		this.writeToken(writer, typeDefine.keyToken);
		writer.Write(' ');
		this.writeToken(writer, typeDefine.nameToken);

		var typeBaseDefine = typeDefine.getBaseDefine();
		if (typeBaseDefine != null)
		{
			writer.Write(' ');
			//writer.Write(" of ");
			this.writeToken(writer, typeBaseDefine.nameToken);
		}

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
			this.writeDefinition(writer, module.definition, module, DefineContext.Member, -1);
		}
	}

	private void writeTypeStart(StreamWriter writer, TypeDefine typeDefine)
	{
		switch (typeDefine.keyToken.kind)
		{
			case Token.Kind.EnumKeyword: writer.Write("enum "); break;
			case Token.Kind.UnionKeyword: writer.Write("union "); break;
			default: writer.Write("struct "); break;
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
			this.writeTypeDefineVars(writer, typeDefine, codeScope, 0);

			if (typeDefine.usesMemberTake)
			{
				this.writeMemberTakeHelper(writer, typeDefine);
			}
		}
	}

	private void writeMemberTakeHelper(StreamWriter writer, TypeDefine typeDefine)
	{
		void writeSlotPtrType()
		{
			var externAttr = typeDefine.getAttribute<ExternAttribute>();
			if (externAttr != null)
			{
				this.writeExtern(writer, externAttr);
			}
			else
			{
				this.writeTypeStart(writer, typeDefine);
			}
			writer.Write('*');
		}

		writer.Write("static ");
		writeSlotPtrType();
		writer.Write(' ');
		this.writePath(writer, typeDefine);
		writer.Write("__take(");
		writeSlotPtrType();
		writer.WriteLine("* slot) {");
		writeTabs(writer, 1);
		writeSlotPtrType();
		writer.WriteLine(" value = *slot;");
		writeTabs(writer, 1);
		writer.WriteLine("*slot = 0;");
		writeTabs(writer, 1);
		writer.WriteLine("return value;");
		writer.WriteLine("}");
	}

	public override void writeTypeDefine(StreamWriter writer, TypeDefine typeDefine, int tabCount)
	{
		if (typeDefine.definition is EnumScope enumScope)
		{
			// TODO: Handle extention function declarations here eventually..
		}
		else if (typeDefine.definition is CodeScope codeScope)
		{
			if (codeScope.funcDefines == null) return; // Don't write comments for types with no functions.

			if (typeDefine.isGeneric())
			{
				if (typeDefine.usedGenerics == null) return; // Don't emit uninstantiated generic type functions.

				foreach (var usedGeneric in typeDefine.usedGenerics)
				{
					var prevTypeDef = this.activeGenericTypeDefine;
					var prevGenerics = this.activeGenerics;
					this.activeGenericTypeDefine = typeDefine;
					this.activeGenerics = usedGeneric;

					this.writeTypeDefineComment(writer, typeDefine); // Header comment.
					this.writeScopeFuncDefines(writer, codeScope, tabCount);

					this.activeGenericTypeDefine = prevTypeDef;
					this.activeGenerics = prevGenerics;
				}
				return;
			}

			//writer.WriteLine();
			this.writeTypeDefineComment(writer, typeDefine); // Header comment.

			//var typeBaseDefine = typeDefine.getBaseDefine();
			//this.writeComment(writer, (typeBaseDefine == null) ? $"{typeDefine.nameToken.toText()}" : $"{typeDefine.nameToken.toText()} of {typeBaseDefine.nameToken.toText()}", 0);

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
			writeTabs(writer, tabCount);
			this.writePath(writer, valueDefine);
			writer.Write(',');
		}

		writer.WriteLine();
		writer.WriteLine("};");
	}

	private void writeTypeDefineVars(StreamWriter writer, TypeDefine typeDef, CodeScope codeScope, int tabCount)
	{
		var baseTypeName = typeDef.getBaseTypeName();
		var typeBaseDefine = typeDef.getBaseDefine();
		if (codeScope.varDefines == null && typeBaseDefine == null)
		{
			throw new Compiler.Error($"Failed to write TypeDefine variables: No variables");
		}

		writer.Write(" {");
		
		tabCount++;

		// Write inline base struct as first member.
		if (typeBaseDefine != null && baseTypeName != null)
		{
			writer.WriteLine();
			writeTabs(writer, tabCount);
			this.writeTypeName(writer, baseTypeName, DefineContext.Generic);
			writer.Write(' ');
			writer.Write(baseName);
			writer.Write(';');
		}

		// Write members of type.
		if (codeScope.varDefines != null)
		{
			foreach (var varDefine in codeScope.varDefines)
			{
				if (varDefine.meToken == null) continue;
				this.writeTypeDefineMemberVar(writer, varDefine, tabCount);
			}
		}

		writer.WriteLine();
		writer.WriteLine("};");
	}

	private void writeTypeDefineMemberVar(StreamWriter writer, VarDefine varDefine, int tabCount)
	{
		writer.WriteLine();
		writeTabs(writer, tabCount);
		this.writeNode(writer, varDefine, DefineContext.Member, tabCount);
		writer.Write(';');
	}

	private void writeTypeDefineGlobalVars(StreamWriter writer, CodeScope codeScope, int tabCount)
	{
		if (codeScope.varDefines == null) return;

		foreach (var varDefine in codeScope.varDefines)
		{
			if (varDefine.meToken != null) continue;
			if (varDefine.isDef()) continue;

			writer.WriteLine();
			this.writeNode(writer, varDefine, DefineContext.Member, tabCount);
			writer.Write(';');
		}
	}

	private void writeFuncName(StreamWriter writer, FuncDefine funcDef)
	{
		this.writePath(writer, funcDef);

		if (funcDef.parameters != null)
		{
			//writer.Write("__");

			for (int i = 0; i < funcDef.parameters.Length; ++i)
			{
				var paramTypeName = this.resolveActiveTypeName(funcDef.parameters[i].getTypeName());
				if (paramTypeName != null)
				{
					writer.Write("_");
					this.writeMangledTypePath(writer, paramTypeName);
				}
			}
		}
	}

	private bool inlineInitializer;

	private void writeInitializer(StreamWriter writer, FuncDefine function, TypeDefine owner, CodeScope body, int tabCount)
	{
		if (!function.isUsedByOtherModules) writer.Write("static ");
		writer.Write("void ");
		this.writeFuncName(writer, function);
		writer.Write("__init(");
		this.writeTypeName(writer, this.resolveActiveTypeName(function.getTypeName())!, DefineContext.Member);
		writer.Write(owner.isHeapType() ? " me" : "* me");
		foreach (var parameter in function.parameters ?? [])
		{
			writer.Write(", ");
			this.writeParamDefine(writer, parameter);
		}
		if (this.isHeader)
		{
			writer.WriteLine(");");
			writeTabs(writer, tabCount);
			return;
		}
		writer.Write(") {");
		this.inlineInitializer = !owner.isHeapType();
		try
		{
			foreach (var node in body.nodes)
				if (!function.constructorSetup.Contains(node)) this.writeStatement(writer, node, DefineContext.Function, tabCount + 1);
			this.writeScopeExitFrees(writer, body.scopeExitFrees, tabCount + 1);
		}
		finally { this.inlineInitializer = false; }
		writer.WriteLine();
		writeTabs(writer, tabCount);
		writer.WriteLine('}');
		writeTabs(writer, tabCount);
	}

	public override void writeFuncDefine(StreamWriter writer, FuncDefine funcDef, int tabCount)
	{
		// Skip if function is extern.
		if (funcDef.hasAttribute<ExternAttribute>()) return;
		var initOwner = funcDef.keyToken.kind == Token.Kind.InitKeyword ? funcDef.ownDefine as TypeDefine : null;
		if (initOwner?.isMemory() == true && initOwner != Compiler.ezType_Memory) initOwner = null;
		if (initOwner != null && funcDef.definition is CodeScope initBody)
			this.writeInitializer(writer, funcDef, initOwner, initBody, tabCount);

		// Static (C term - file local)
		if (!funcDef.isUsedByOtherModules) writer.Write("static ");

		// Type
		var funcTypeName = this.resolveActiveTypeName(funcDef.getTypeName());
		if (funcTypeName == null) writer.Write("void");
		else
		{
			this.writeTypeName(writer, funcTypeName, DefineContext.Member);
			if (funcDef.returnDefine != null && funcDef.returnDefine.isIndirectRef(funcTypeName)) writer.Write('*');
		}

		// Name
		writer.Write(' ');
		this.writeFuncName(writer, funcDef);

		// Parameters
		writer.Write('(');

		var wroteMe = false;
		var wroteParams = false;

		if (funcDef.meToken != null && funcDef.ownDefine != null)
		{
			if (funcDef.ownDefine is TypeDefine funcOwnTypeDef)
			{
				var ownExternAttr = funcOwnTypeDef.getAttribute<ExternAttribute>();
				if (ownExternAttr != null)
				{
					this.writeExtern(writer, ownExternAttr);
				}
				else
				{
					this.writeTypeStart(writer, funcOwnTypeDef);
				}

				if (funcOwnTypeDef.isPointerWhenPassed()) writer.Write('*');
			}
			else
			{
				writer.Write("struct ");
				this.writePath(writer, funcDef.ownDefine);
			}
			writer.Write(" me");
			wroteMe = true;
		}

		if (funcDef.parameters != null)
		{
			wroteParams = funcDef.parameters.Length > 0;
			for (int i = 0; i < funcDef.parameters.Length; ++i)
			{
				if (i != 0 || wroteMe) writer.Write(", ");
				this.writeParamDefine(writer, funcDef.parameters[i]);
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

			if (initOwner != null)
			{
				writer.Write(" {");
				foreach (var node in funcDef.constructorSetup)
					this.writeStatement(writer, node, DefineContext.Function, tabCount + 1);
				writer.WriteLine();
				writeTabs(writer, tabCount + 1);
				this.writeFuncName(writer, funcDef);
				writer.Write(initOwner.isHeapType() ? "__init(me" : "__init(&me");
				foreach (var parameter in funcDef.parameters ?? [])
				{
					writer.Write(", _");
					this.writeToken(writer, parameter.nameToken);
				}
				writer.WriteLine(");");
				writeTabs(writer, tabCount + 1);
				writer.WriteLine("return me;");
				writeTabs(writer, tabCount);
				writer.Write('}');
			}
			else this.writeDefinition(writer, funcDef.definition, funcDef, DefineContext.Function, tabCount);
		}
	}

	//private void writeScopeTypeDefines(StreamWriter writer, CodeScope ownScope, int tabCount)
	//{
	//	if (ownScope.typeDefines == null) return;
	//	
	//	foreach (var typeDefine in ownScope.typeDefines)
	//	{
	//		writer.WriteLine();
	//		writeTabs(writer, tabCount);
	//		this.writeNode(writer, typeDefine, default, tabCount);
	//	}
	//}

	private void writeScopeFuncDefines(StreamWriter writer, CodeScope ownScope, int tabCount)
	{
		if (ownScope.funcDefines != null)
		{
			foreach (var funcDefine in ownScope.funcDefines)
			{
				writer.WriteLine();
				writeTabs(writer, tabCount);
				this.writeNode(writer, funcDefine, default, tabCount);
			}
		}

		// Recursively write functions for nested types.
		if (ownScope.typeDefines != null)
		{
			foreach (var typeDefine in ownScope.typeDefines)
			{
				this.writeTypeDefine(writer, typeDefine, tabCount);
			}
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

	public override void writeVarDefine(StreamWriter writer, VarDefine varDef, DefineContext context, int tabCount)
	{
		if (varDef.isDef()) return;

		var varTypeName = varDef.getTypeName();
		if (varTypeName == null) throw new Compiler.Error($"VarDefine's TypeName is null: {varDef.nameToken.toError()}");

		this.writeTypeName(writer, varTypeName, DefineContext.Member);
		if (varDef.isIndirectRef()) writer.Write('*');
		writer.Write(' ');

		if (varDef.nameToken.kind == Token.Kind.MeKeyword)
		{
			writer.Write("me"); // Special case for injected `me` vars in `init` functions.
		}
		else if (varDef.meToken != null)
		{
			writer.Write('_');
			this.writeToken(writer, varDef.nameToken);
		}
		else
		{
			if (varDef.ownDefine is FuncDefine)
			{
				this.writeLocalName(writer, varDef);
			}
			else
			{
				this.writePath(writer, varDef);
			}
		}

		if (varDef.flexibleArrayToken != null) writer.Write("[]");
		if (varDef.assignment != null)
		{
			this.writeAssignment(writer, varDef.assignment, varDef, context);
		}
		else if (varDef.hasScopeExitCleanup && this.isScopeExitObject(varTypeName))
		{
			writer.Write(" = 0");
		}
	}

	private bool isScopeExitObject(TypeName type)
	{
		var typeDef = this.resolveActiveTypeName(type)?.getTypeDefine();
		return (typeDef?.getTypeDefine() ?? typeDef)?.isOwningHeapType() == true;
	}

	public override void writeParamDefine(StreamWriter writer, ParamDefine parameter)
	{
		var paramTypeName = this.resolveActiveTypeName(parameter.getTypeName());
		if (paramTypeName == null) throw new Compiler.Error($"Parameter's TypeName is null: {parameter.nameToken.toError()}");

		var paramContext = parameter.isIndirectRef(paramTypeName) ? DefineContext.Parameter : DefineContext.Member;
		this.writeTypeName(writer, paramTypeName, paramContext);
		var paramTypeDef = paramTypeName.getTypeDefine();
		if (parameter.isIndirectRef(paramTypeName) && (paramTypeDef == null || !paramTypeDef.isPointer(paramContext))) writer.Write('*');
		writer.Write(' ');

		writer.Write('_');
		this.writeToken(writer, parameter.nameToken);
	}

	// ---

	public override void writeParentheses(StreamWriter writer, Parentheses parentheses, DefineContext context)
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
			writer.Write(this.inlineInitializer ? "(*me)" : "me");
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
			if (nameVarDefine.isDef())
			{
				if (nameVarDefine.assignment != null)
				{
					this.writeNode(writer, nameVarDefine.assignment.node, DefineContext.Function);
				}
				else
				{
					throw new Compiler.Error($"Def constant has no assignment or extern: {name.token.toError()}");
				}
			}
			else if (!nameVarDefine.isGlobal())
			{
				this.writeLocalName(writer, nameVarDefine);
			}
			else
			{
				this.writePath(writer, nameVarDefine);
			}
		}
		else if (name.define is ParamDefine nameParamDefine)
		{
			writer.Write('_');
			this.writeToken(writer, name.define.nameToken);
		}
		else if (name.define is EnumValueDefine enumValueDef)
		{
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

	public override void writeTypeName(StreamWriter writer, TypeName typeName, DefineContext context)
	{
		var resolvedTypeName = this.resolveActiveTypeName(typeName)!;
		if (context != DefineContext.Generic && resolvedTypeName.isUnowned())
		{
			writer.Write("struct ");
			writer.Write(EzWeak_Type);
			return;
		}
		var typeDefine = resolvedTypeName.getTypeDefine(); // Get the actual type define (ie, handle aliases).
		if (typeDefine == null) throw new Compiler.Error($"TypeName's type define is null: {typeName.token.toError()}");

		if (resolvedTypeName.genericArgs != null)
		{
			var prevSuppress = this.suppressGenericPathSuffix;
			this.suppressGenericPathSuffix = true;
			this.writeName(writer, typeDefine.name!);
			this.suppressGenericPathSuffix = prevSuppress;

			if (resolvedTypeName.usedGenerics != null)
			{
				this.writeGenericsPath(writer, resolvedTypeName.usedGenerics);
			}
			else
			{
				for (int i = 0; i < resolvedTypeName.genericArgs.Length; ++i)
				{
					var genericTypeName = resolvedTypeName.genericArgs[i].typeName;
					if (genericTypeName != null)
					{
						writer.Write('_');
						this.writeMangledTypePath(writer, genericTypeName);
					}
				}
			}
		}
		else
		{
			this.writeName(writer, typeDefine.name!);
		}

		if (context != DefineContext.Generic)
		{
			if (typeDefine.isPointer(context)) writer.Write('*');

			var typeMarks = resolvedTypeName.typeMarks;
			if (typeMarks != null && typeMarks.marks != null)
			{
				foreach (var typeMark in typeMarks.marks)
				{
					if (typeMark.pointerToken != null) writer.Write('*');
				}
			}
		}
	}

	private static bool isNil(Node node) => TakeAction.unwrapParentheses(node) is Literal { token.kind: Token.Kind.NoneLiteral };

	private void writeWeakPointer(StreamWriter writer, Node node, DefineContext context)
	{
		writer.Write("((");
		this.writeTypeName(writer, node.getTypeName()!, DefineContext.Generic);
		writer.Write("*)");
		writer.Write(EzWeak_checkedPtrCall);
		writer.Write('(');
		this.writeNode(writer, node, context);
		writer.Write("))");
	}

	private bool writeWeakConversion(StreamWriter writer, Node node, TypeName? target, DefineContext context, bool global = false)
	{
		var source = this.resolveActiveTypeName(node.getTypeName());
		if (target?.isUnowned() == true)
		{
			if (isNil(node)) writer.Write(global ? "{0}" : $"(struct {EzWeak_Type}){{0}}");
			else if (source?.isUnowned() == true) this.writeNode(writer, node, context);
			else
			{
				writer.Write(EzWeak_initCall);
				writer.Write('(');
				this.writeNode(writer, node, context);
				writer.Write(')');
			}
			return true;
		}
		if (source?.isUnowned() != true) return false;
		this.writeWeakPointer(writer, node, context);
		return true;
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

	private void writePointerMarks(StreamWriter writer, TypeName argTypeName, int argPointerDepth, TypeName paramTypeName, int paramPointerDepth, bool allowDeref = true)
	{
		var argPointerCount = argPointerDepth;
		var paramPointerCount = paramPointerDepth;
		var pointerCountDiff = paramPointerCount - argPointerCount;

		if (pointerCountDiff > 0)
		{
			if (pointerCountDiff > 1) throw new Compiler.Error("Failed to write pointer address: Too much depth");
			writer.Write('&');
		}
		else if (pointerCountDiff < 0 && allowDeref)
		{
			for (int i = 0; i > pointerCountDiff; --i) writer.Write('*');
		}
	}

	private bool isTypeNamePointer(TypeName typeName, DefineContext context)
	{
		switch (context)
		{
			case DefineContext.Member:
				return typeName.isPointerWhenMember();

			case DefineContext.Function:
			case DefineContext.Parameter:
				return typeName.isPointerWhenPassed();
		}

		return false;
	}

	public override void writeCall(StreamWriter writer, Call call, DefineContext context)
	{
		if (call.funcDefine == null) throw new Compiler.Error($"Call has no function definition.");

		var callGenericContext = this.resolveActiveTypeName(call.getGenericContextTypeName());
		var allocatesMemory = call.baseInitOwner?.isMemory() == true;
		if (allocatesMemory)
		{
			writer.Write("me = (");
			this.writeTypeStart(writer, call.baseInitOwner!);
			writer.Write("*)");
		}
		this.writeSpecializedFuncName(writer, call.funcDefine, callGenericContext);
		if (call.baseInitOwner != null && !allocatesMemory) writer.Write("__init");
		writer.Write('(');

		this.writeCallArguments(writer, call, call.funcDefine, callGenericContext, context);
	}

	private void writeSpecializedFuncName(StreamWriter writer, FuncDefine funcDef, TypeName? callGenericContext)
	{
		if (funcDef.ownDefine is TypeDefine calleeOwnerTypeDef &&
			calleeOwnerTypeDef.isGeneric() &&
			callGenericContext != null &&
			callGenericContext.genericArgs != null)
		{
			var calleeGenerics = callGenericContext.usedGenerics;
			if (calleeGenerics == null)
			{
				var calleeTypeNames = new TypeName[callGenericContext.genericArgs.Length];
				var calleeTypeDefs = new TypeDefine[callGenericContext.genericArgs.Length];
				for (int i = 0; i < callGenericContext.genericArgs.Length; ++i)
				{
					var argName = this.resolveActiveTypeName(callGenericContext.genericArgs[i].typeName)!;
					calleeTypeNames[i] = argName;
					calleeTypeDefs[i] = argName.getTypeDefine()!;
				}
				calleeGenerics = new UsedGenerics(calleeTypeNames, calleeTypeDefs);
			}

			var prevTypeDef = this.activeGenericTypeDefine;
			var prevGenerics = this.activeGenerics;
			this.activeGenericTypeDefine = calleeOwnerTypeDef;
			this.activeGenerics = calleeGenerics;

			this.writeCallFuncName(writer, funcDef);

			this.activeGenericTypeDefine = prevTypeDef;
			this.activeGenerics = prevGenerics;
		}
		else
		{
			this.writeCallFuncName(writer, funcDef);
		}
	}

	private void writeCallArguments(StreamWriter writer, Call call, FuncDefine funcDef, TypeName? callGenericContext, DefineContext context)
	{
		// Me argument.
		var meNode = call.node.findMeNode();
		var hasBaseReceiver = call.baseInitOwner is { } owner && !owner.isMemory();
		if (hasBaseReceiver)
		{
			writer.Write("&me->");
			writer.Write(baseName);
		}
		else if (meNode != null)
		{
			this.writeMeArgument(writer, meNode, funcDef);
		}

		// Func arguments.
		if (call.arguments != null)
		{
			if (funcDef.parameters == null) throw new Compiler.Error($"Call's arguments do not match Functions - {call.openToken.toError()}");
			if (funcDef.parameters.Length != call.arguments.Length) throw new Compiler.Error($"Call's arguments do not match Functions - {call.openToken.toError()}");

			for (int i = 0; i < call.arguments.Length; ++i)
			{
				if (i != 0 || meNode != null || hasBaseReceiver) writer.Write(", ");

				var argument = call.arguments[i];
				var parameter = funcDef.parameters[i];
				var paramTypeName = this.resolveActiveTypeName(parameter.getTypeName()?.substituteGenerics(callGenericContext));

				if (paramTypeName!.define == Compiler.cType_Void && paramTypeName!.typeMarks == null)
				{
					// Special exception for C `Void` parameters WITHOUT `*` marks to map to C macros.
					if (argument.isTypeName())
					{
						this.writeTypeName(writer, argument.getTypeName()!, DefineContext.Generic);
					}
					else
					{
						this.writeNode(writer, argument, DefineContext.Generic);
					}
				}
				else
				{
					var paramTypeDef = paramTypeName.getTypeDefine();
					var paramContext = parameter.isIndirectRef(paramTypeName) ? DefineContext.Parameter : DefineContext.Member;
					if (this.writeWeakConversion(writer, argument, paramTypeName, DefineContext.Function)) continue;
					var paramBracketDepth = paramTypeName.getPointerDepth(paramContext, 0) +
						((parameter.isIndirectRef(paramTypeName) && (paramTypeDef == null || !paramTypeDef.isPointer(paramContext))) ? 1 : 0);

					if (context != DefineContext.Generic &&
						paramTypeDef != null &&
						this.writeUpcastNode(writer, argument, paramTypeDef, paramBracketDepth))
					{
						continue;
					}

					// Otherwise, we write pointer marks, then node like normal.
					var argTypeName = this.resolveActiveTypeName(argument.getTypeName());
					if (argTypeName != null && argument.hasMemoryAddress() && context != DefineContext.Generic)
					{
						var argBracketDepth = this.getResolvedPointerDepth(argument, context);
						this.writePointerMarks(writer, argTypeName, argBracketDepth, paramTypeName!, paramBracketDepth);
					}
					this.writeNode(writer, argument, DefineContext.Function);
				}
			}
		}
		
		writer.Write(')');
	}

	private void writeMeArgument(StreamWriter writer, Node meNode, FuncDefine funcDefine)
	{
		if (this.writeWeakConversion(writer, meNode, null, DefineContext.Function)) return;
		if (funcDefine.ownDefine is TypeDefine ownerTypeDef)
		{
			var expectedPtrDepth = ownerTypeDef.isPointerWhenPassed() ? 1 : 0;
			if (this.writeUpcastNode(writer, meNode, ownerTypeDef, expectedPtrDepth))
			{
				return;
			}

			var meTypeName = this.resolveActiveTypeName(meNode.getTypeName());
			if (meTypeName != null && meNode.hasMemoryAddress())
			{
				var mePtrDepth = this.getResolvedPointerDepth(meNode, DefineContext.Function);
				this.writePointerMarks(writer, meTypeName, mePtrDepth, meTypeName, expectedPtrDepth);
			}
		}

		this.writeNode(writer, meNode, DefineContext.Function);
	}

	private bool writeUpcastNode(StreamWriter writer, Node expr, TypeDefine targetTypeDef, int targetPointerDepth)
	{
		var exprTypeName = this.resolveActiveTypeName(expr.getTypeName());
		var exprTypeDef = exprTypeName?.getTypeDefine() ?? expr.getTypeDefine();
		if (exprTypeDef == null || exprTypeDef.isNumeric || targetTypeDef.isNumeric) return false;

		var baseDepth = exprTypeDef.getBaseDepth(targetTypeDef);
		if (baseDepth <= 0) return false;

		var exprPointerDepth = this.getResolvedPointerDepth(expr, DefineContext.Function);
		if (targetPointerDepth > 1) return false;

		if (targetPointerDepth == 1)
		{
			writer.Write('&');
		}

		if (exprPointerDepth > 1)
		{
			writer.Write('(');
			for (int i = 1; i < exprPointerDepth; ++i) writer.Write('*');
			this.writeNode(writer, expr, DefineContext.Function);
			writer.Write(')');
		}
		else if (expr is UnaryOperator || expr is BinaryOperator)
		{
			writer.Write('(');
			this.writeNode(writer, expr, DefineContext.Function);
			writer.Write(')');
		}
		else
		{
			this.writeNode(writer, expr, DefineContext.Function);
		}

		const string baseDot = "." + baseName;
		const string basePtr = "->" + baseName;
		writer.Write((exprPointerDepth >= 1) ? basePtr : baseDot);
		for (int d = 1; d < baseDepth; ++d)
		{
			writer.Write(baseDot);
		}

		return true;
	}

	private void writeUniaryOperatorCall(StreamWriter writer, UnaryOperator oper)
	{
		if (oper.funcDefine == null) throw new Compiler.Error($"Call operator has no function definition: {oper.token.toError()}");
		//if (oper.funcDefine.parameters != null) throw new Compiler.Error($"Call operator function has parameters: {oper.token.toError()}");

		var meNode = oper.node;

		this.writeCallFuncName(writer, oper.funcDefine);
		writer.Write('(');

		// Me argument (operator NodeA).
		this.writeMeArgument(writer, meNode, oper.funcDefine);

		writer.Write(')');
	}

	private void writeOperatorCall(StreamWriter writer, BinaryOperator oper, DefineContext context)
	{
		if (oper.funcDefine == null) throw new Compiler.Error($"Call operator has no function definition: {oper.token.toError()}");
		if (oper.funcDefine.parameters == null) throw new Compiler.Error($"Call operator function has not parameters: {oper.token.toError()}");
		if (oper.funcDefine.parameters.Length != 1) throw new Compiler.Error($"Call operator function incorrect parameters: {oper.token.toError()}");

		var meNode = oper.nodeA;

		this.writeCallFuncName(writer, oper.funcDefine);
		writer.Write('(');

		// Me argument (operator NodeA).
		this.writeMeArgument(writer, meNode, oper.funcDefine);

		writer.Write(", ");

		// Func argument (operator NodeB).
		var argument = oper.nodeB;
		var parameter = oper.funcDefine.parameters[0];
		var paramTypeName = this.resolveActiveTypeName(parameter.getTypeName());
		var paramTypeDef = paramTypeName?.getTypeDefine();
		var paramContext = parameter.isIndirectRef(paramTypeName) ? DefineContext.Parameter : DefineContext.Member;
		var paramBracketDepth = parameter.getPointerDepth(paramContext, 0);

		if (context != DefineContext.Generic &&
			paramTypeDef != null &&
			this.writeUpcastNode(writer, argument, paramTypeDef, paramBracketDepth))
		{
			writer.Write(')');
			return;
		}

		var argTypeName = this.resolveActiveTypeName(argument.getTypeName());
		if (argTypeName != null && argument.hasMemoryAddress() && context != DefineContext.Generic)
		{
			var argBracketDepth = this.getResolvedPointerDepth(argument, context);
			this.writePointerMarks(writer, argTypeName, argBracketDepth, paramTypeName!, paramBracketDepth);
		}
		this.writeNode(writer, argument, DefineContext.Function);

		writer.Write(')');
	}

	// ---

	public override void writeUnaryOperator(StreamWriter writer, UnaryOperator uniOper, DefineContext context)
	{
		if (uniOper.funcDefine != null)
		{
			this.writeUniaryOperatorCall(writer, uniOper);
		}
		else
		{
			this.writeToken(writer, uniOper.token);
			if (uniOper.node is Name uniName && uniName.define is DataDefine uniData && uniData.isIndirectRef())
			{
				writer.Write("(*");
				this.writeNode(writer, uniOper.node, context);
				writer.Write(')');
			}
			else
			{
				this.writeNode(writer, uniOper.node, context);
			}
		}
	}

	public override void writeBinaryOperator(StreamWriter writer, BinaryOperator oper, DefineContext context)
	{
		var leftType = this.resolveActiveTypeName(oper.nodeA.getTypeName());
		var rightType = this.resolveActiveTypeName(oper.nodeB.getTypeName());
		if (oper.token.kind == Token.Kind.EqualOperator && (leftType?.isUnowned() == true || rightType?.isUnowned() == true))
		{
			this.writeNode(writer, oper.nodeA, context);
			writer.Write(" = ");
			this.writeWeakConversion(writer, oper.nodeB, leftType, context);
			return;
		}
		if (oper.token.kind is Token.Kind.IsEqualOperator or Token.Kind.NotEqualOperator &&
			(leftType?.isUnowned() == true || rightType?.isUnowned() == true))
		{
			var leftNil = isNil(oper.nodeA);
			var rightNil = isNil(oper.nodeB);
			var nilComparison = leftNil || rightNil;
			writer.Write('(');
			if ((oper.token.kind == Token.Kind.IsEqualOperator) == nilComparison) writer.Write('!');
			if (nilComparison)
			{
				writer.Write(EzWeak_isValidCall);
				writer.Write('(');
				this.writeNode(writer, leftNil ? oper.nodeB : oper.nodeA, context);
			}
			else
			{
				writer.Write(EzWeak_isEqualCall);
				writer.Write('(');
				var weakType = leftType?.isUnowned() == true ? leftType : rightType;
				this.writeWeakConversion(writer, oper.nodeA, weakType, context);
				writer.Write(", ");
				this.writeWeakConversion(writer, oper.nodeB, weakType, context);
			}
			writer.Write("))");
			return;
		}
		if (oper.funcDefine != null)
		{
			this.writeOperatorCall(writer, oper, context);
		}
		else
		{
			var isEqualOp = oper.token.kind == Token.Kind.EqualOperator;
			var isCompareOp = oper.token.kind == Token.Kind.IsEqualOperator || oper.token.kind == Token.Kind.NotEqualOperator;
			var isNilComparison = isCompareOp &&
				((oper.nodeA is Literal litA && litA.token.kind == Token.Kind.NoneLiteral) ||
				 (oper.nodeB is Literal litB && litB.token.kind == Token.Kind.NoneLiteral));

			var nodeAIsIndirectRef = !isNilComparison && (oper.nodeA is Name nameA && nameA.define is DataDefine dataA && dataA.isIndirectRef());
			var nodeBIsIndirectRef = !isNilComparison && (oper.nodeB is Name nameB && nameB.define is DataDefine dataB && dataB.isIndirectRef());

			var nodeATypeName = this.resolveActiveTypeName(oper.nodeA.getTypeName());
			var nodeBTypeName = this.resolveActiveTypeName(oper.nodeB.getTypeName());
			var nodeATypeDef = nodeATypeName?.getTypeDefine();
			var nodeBTypeDef = nodeBTypeName?.getTypeDefine();
			var nodeAPointerDepth = this.getResolvedPointerDepth(oper.nodeA, context) - (nodeAIsIndirectRef ? 1 : 0);
			var nodeBPointerDepth = this.getResolvedPointerDepth(oper.nodeB, context) - (nodeBIsIndirectRef ? 1 : 0);
			var isRawPointerComparison = isCompareOp && nodeATypeName?.hasPointerMarks() == true && nodeBTypeName?.hasPointerMarks() == true &&
				TakeAction.unwrapParentheses(oper.nodeA) is not Bracket && TakeAction.unwrapParentheses(oper.nodeB) is not Bracket;

			if (isRawPointerComparison || !isCompareOp || nodeBTypeDef == null || context == DefineContext.Generic || !this.writeUpcastNode(writer, oper.nodeA, nodeBTypeDef, nodeBPointerDepth))
			{
				if (!isRawPointerComparison && nodeATypeName != null && oper.nodeA.hasMemoryAddress())
				{
					this.writePointerMarks(writer, nodeATypeName!, nodeAPointerDepth, nodeBTypeName!, nodeBPointerDepth, !isEqualOp);
				}
				if (nodeAIsIndirectRef) writer.Write('*');
				this.writeNode(writer, oper.nodeA, context);
			}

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

			if (isRawPointerComparison || (!isEqualOp && !isCompareOp) || nodeATypeDef == null || context == DefineContext.Generic || !this.writeUpcastNode(writer, oper.nodeB, nodeATypeDef, nodeAPointerDepth))
			{
				if (!isRawPointerComparison && nodeBTypeName != null && oper.nodeB.hasMemoryAddress() && context != DefineContext.Generic)
				{
					this.writePointerMarks(writer, nodeBTypeName, nodeBPointerDepth, nodeATypeName!, nodeAPointerDepth, !isEqualOp);
				}
				if (nodeBIsIndirectRef) writer.Write('*');
				this.writeNode(writer, oper.nodeB, context);
			}
		}
	}

	public override void writeDotOperator(StreamWriter writer, DotOperator oper, DefineContext context)
	{
		this.writeDotOperator(writer, oper, context, false);
	}

	private void writeDotOperator(StreamWriter writer, DotOperator oper, DefineContext context, bool writeDot)
	{
		if (!oper.nodeA.isTypeName())
		{
			if (this.resolveActiveTypeName(oper.nodeA.getTypeName())?.isUnowned() == true)
			{
				this.writeWeakPointer(writer, oper.nodeA, context);
				writer.Write("->");
			}
			else if (oper.nodeA is Name nodeAName)
			{
				this.writeName(writer, nodeAName);
				this.writeDotSymbol(writer, nodeAName, context);
			}
			else if (oper.nodeA is Call nodeACall)
			{
				this.writeCall(writer, nodeACall, context);
				this.writeDotSymbol(writer, nodeACall, context);
			}
			else if (oper.nodeA is Bracket nodeABracket)
			{
				this.writeNode(writer, nodeABracket, context);
				writer.Write('.'); // <----------------------------------------------------------------- HACK: Assume everything after a [] is NOT a pointer. TODO: Use "pointer depth" similar to the assingment to determine how dots should be written.
				//this.writeDotSymbol(writer, nodeABracket, context);
			}
			else if (oper.nodeA is Parentheses nodeAParen)
			{
				this.writeParentheses(writer, nodeAParen, context);
				this.writeDotSymbol(writer, nodeAParen, context);
			}
			else if (oper.nodeA is DotOperator nodeADotOper)
			{
				this.writeDotOperator(writer, nodeADotOper, context, true);
			}
			else if (oper.nodeA is CopyAction nodeACopy)
			{
				this.writeCopyAction(writer, nodeACopy, context);
				this.writeDotSymbol(writer, nodeACopy, context);
			}
			else if (oper.nodeA is TakeAction nodeATake)
			{
				this.writeTakeAction(writer, nodeATake, context);
				this.writeDotSymbol(writer, nodeATake, context);
			}
			else
			{
				throw new Compiler.Error($"Failed to write DotOperator - {oper.token.toError()}");
			}
		}

		if (oper.nodeB is Name nodeBName && nodeBName is not TypeName)
		{
			if (!oper.nodeA.isTypeName() &&
				nodeBName.define is VarDefine memberVar &&
				memberVar.isMember() &&
				memberVar.ownDefine is TypeDefine memberOwnerTypeDef)
			{
				var nodeATypeDef = this.resolveActiveTypeName(oper.nodeA.getTypeName())?.getTypeDefine() ?? oper.nodeA.getTypeDefine();
				if (nodeATypeDef != null)
				{
					var baseDepth = nodeATypeDef.getBaseDepth(memberOwnerTypeDef);
					for (int d = 0; d < baseDepth; ++d)
					{
						writer.Write(baseName);
						writer.Write('.');
					}
				}
			}

			this.writeName(writer, nodeBName);
			if (writeDot) this.writeDotSymbol(writer, oper, context);
		}
	}

	private void writeDotSymbol(StreamWriter writer, Node nodeA, DefineContext context)
	{
		var nodeATypeName = this.resolveActiveTypeName(nodeA.getTypeName());
		if (nodeATypeName == null) throw new Compiler.Error($"Node A has no TypeName.");

		var nodeAIsPointer = this.getResolvedPointerDepth(nodeA, context) > 0;
		writer.Write(nodeAIsPointer ? "->" : '.');
	}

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
			this.writeNode(writer, ifAction.condition, DefineContext.Function);
			writer.Write(')');
		}

		this.writeScope(writer, ifAction.definition, DefineContext.Function, tabCount);
	}

	public override void writeElseAction(StreamWriter writer, ElseAction elseAction, int tabCount)
	{
		writer.Write("else ");

		if (elseAction.condition != null)
		{
			writer.Write("if (");
			this.writeNode(writer, elseAction.condition, DefineContext.Function);
			writer.Write(')');
		}

		this.writeScope(writer, elseAction.definition, DefineContext.Function, tabCount);
	}

	public override void writeForAction(StreamWriter writer, ForAction forAction, int tabCount)
	{
		writer.Write("while (");
		if (forAction.condition != null)
		{
			this.writeNode(writer, forAction.condition, DefineContext.Function);
		}
		else
		{
			writer.Write('1');
		}
		writer.Write(')');

		this.writeScope(writer, forAction.definition, DefineContext.Function, tabCount);
	}

	public override void writeAllAction(StreamWriter writer, AllAction allAction, int tabCount)
	{
		this.writeComment(writer, "all", 0);
		//writer.Write("while (0)"); // TODO

		//foreach (var param in allAction.parameters)
		//{
		//	this.writeParameter(writer, param);
		//}

		this.writeScope(writer, allAction.definition, DefineContext.Function, tabCount);
	}

	private void writeLocalName(StreamWriter writer, VarDefine local)
	{
		// An exit can clean up both a local and an outer binding it shadows.
		if (local.hasScopeExitCleanup) writer.Write($"ez_local_{local.nameToken.last}_");
		else writer.Write('_');
		this.writeToken(writer, local.nameToken);
	}

	public override void writeFreeScope(StreamWriter writer, FreeScope scope, int tabCount) =>
		this.writeScope(writer, scope.definition, DefineContext.Function, tabCount);

	private void writeFreeScopeExit(StreamWriter writer, FreeScope scope, int tabCount)
	{
		writer.WriteLine();
		writeTabs(writer, tabCount);
		writer.Write("if (--");
		this.writePath(writer, Compiler.ezVar_freeDepth!);
		writer.Write(" == 0) {");
		var lostTypes = this.activeGenerics != null && scope.specializedLostTypes.TryGetValue(this.activeGenerics, out var specialized)
			? specialized : scope.lostTypes;
		foreach (var candidate in lostTypes)
		{
			var type = this.resolveActiveTypeName(candidate);
			var definition = type?.getTypeDefine();
			var owner = definition?.getTypeDefine() ?? definition;
			if (owner?.destroyFuncDefine is not { } destroy || owner.lostRoot is not { } root) continue;
			var previousType = this.activeGenericTypeDefine;
			var previousGenerics = this.activeGenerics;
			this.activeGenericTypeDefine = owner;
			this.activeGenerics = type!.usedGenerics;
			writer.WriteLine();
			writeTabs(writer, tabCount + 1);
			writer.Write("extern void *");
			this.writePath(writer, root);
			writer.WriteLine(';');
			writeTabs(writer, tabCount + 1);
			writer.Write("while (");
			this.writePath(writer, root);
			writer.Write(") { void *ez_lost = ");
			this.writePath(writer, root);
			writer.Write("; ");
			this.writePath(writer, root);
			writer.Write(" = ((");
			this.writeTypeStart(writer, owner.heapHeader()!);
			writer.Write(" *)ez_lost)->_next; ");
			this.writeFuncName(writer, destroy);
			writer.Write("(ez_lost); }");
			this.activeGenericTypeDefine = previousType;
			this.activeGenerics = previousGenerics;
		}
		writer.WriteLine();
		writeTabs(writer, tabCount);
		writer.Write('}');
	}

	private void writeScopeExitFrees(StreamWriter writer, VarDefine[]? frees, int tabCount, List<(int, FreeScope)>? exits = null)
	{
		var exitIndex = 0;
		for (var i = 0; i <= (frees?.Length ?? 0); ++i)
		{
			while (exits != null && exitIndex < exits.Count && exits[exitIndex].Item1 == i)
				this.writeFreeScopeExit(writer, exits[exitIndex++].Item2, tabCount);
			if (frees == null || i == frees.Length) break;
			var local = frees[i];
			var type = this.resolveActiveTypeName(local.getTypeName())!;
			var typeDef = type.getTypeDefine()!;
			var actualType = typeDef.getTypeDefine() ?? typeDef;
			var tuple = actualType.keyToken.kind == Token.Kind.TupleKeyword;
			if ((!tuple && !actualType.isOwningHeapType()) || actualType.hasAttribute<ExternAttribute>() || actualType.freeFuncDefine is not FuncDefine destructor)
				continue;
			writer.WriteLine();
			writeTabs(writer, tabCount);
			if (!tuple)
			{
				writer.Write("if (");
				this.writeLocalName(writer, local);
				writer.Write(" != 0) ");
			}
			this.writeSpecializedFuncName(writer, destructor, type);
			writer.Write('(');
			if (tuple) writer.Write('&');
			this.writeLocalName(writer, local);
			writer.Write(");");
		}
	}

	public override void writeBreakAction(StreamWriter writer, BreakAction breakAction, int tabCount)
	{
		if (breakAction.scopeExitFrees is { Length: > 0 } || breakAction.freeScopeExits.Count > 0)
		{
			this.writeScopeExitFrees(writer, breakAction.scopeExitFrees, tabCount, breakAction.freeScopeExits);
			writer.WriteLine();
			writeTabs(writer, tabCount);
		}
		writer.Write("break");
	}

	public override void writeReturnAction(StreamWriter writer, ReturnAction returnAction, int tabCount)
	{
		var returnsValue = returnAction.result != null && (returnAction.ownDefine?.keyToken.kind != Token.Kind.InitKeyword ||
			returnAction.ownDefine.ownDefine is TypeDefine owner && owner.isMemory() && owner != Compiler.ezType_Memory);
		if (returnAction.scopeExitFrees is { Length: > 0 } || returnAction.freeScopeExits.Count > 0)
		{
			writer.Write('{');
			if (returnsValue && returnAction.ownDefine is FuncDefine funcDef)
			{
				var type = this.resolveActiveTypeName(funcDef.getTypeName())!;
				writer.WriteLine();
				writeTabs(writer, tabCount + 1);
				this.writeTypeName(writer, type, DefineContext.Member);
				if (funcDef.returnDefine?.isIndirectRef(type) == true) writer.Write('*');
				writer.Write(" ez_return_value = ");
				this.writeReturnResult(writer, returnAction);
				writer.Write(';');
			}
			this.writeScopeExitFrees(writer, returnAction.scopeExitFrees, tabCount + 1, returnAction.freeScopeExits);
			writer.WriteLine();
			writeTabs(writer, tabCount + 1);
			writer.WriteLine(returnsValue ? "return ez_return_value;" : "return;");
			writeTabs(writer, tabCount);
			writer.Write('}');
			return;
		}
		writer.Write("return");
		if (returnsValue)
		{
			writer.Write(' ');
			this.writeReturnResult(writer, returnAction);
		}
	}

	private void writeReturnResult(StreamWriter writer, ReturnAction returnAction)
	{
		if (returnAction.result != null)
		{

			if (returnAction.ownDefine is FuncDefine retFuncDef)
			{
				var retTypeName = this.resolveActiveTypeName(retFuncDef.getTypeName());
				var retTypeDef = retTypeName?.getTypeDefine();
				if (retTypeDef != null)
				{
					var retPtrDepth = retTypeName!.getPointerDepth(DefineContext.Member, 0) +
						((retFuncDef.returnDefine != null && retFuncDef.returnDefine.isIndirectRef(retTypeName)) ? 1 : 0);
					if (this.writeUpcastNode(writer, returnAction.result, retTypeDef, retPtrDepth))
					{
						return;
					}

					var resultTypeName = this.resolveActiveTypeName(returnAction.result.getTypeName());
					if (resultTypeName != null && returnAction.result.hasMemoryAddress())
					{
						var resultPtrDepth = this.getResolvedPointerDepth(returnAction.result, DefineContext.Function);
						this.writePointerMarks(writer, resultTypeName, resultPtrDepth, retTypeName, retPtrDepth);
					}
				}
			}

			if (!this.writeWeakConversion(writer, returnAction.result, this.resolveActiveTypeName(returnAction.ownDefine?.getTypeName()), DefineContext.Function))
				this.writeNode(writer, returnAction.result, DefineContext.Function);
		}
	}

	// ---

	public override void writeCopyAction(StreamWriter writer, CopyAction copyAction, DefineContext context)
	{
		if (copyAction.call != null)
		{
			this.writeCall(writer, copyAction.call, context);
			return;
		}

		var resolvedTypeName = this.resolveActiveTypeName(copyAction.node.getTypeName());
		var actualTypeDef = resolvedTypeName?.getTypeDefine();
		if (actualTypeDef != null)
		{
			actualTypeDef = actualTypeDef.getTypeDefine() ?? actualTypeDef;
		}

		if (resolvedTypeName != null &&
			!resolvedTypeName.isUnowned() &&
			!resolvedTypeName.hasPointerMarks() &&
			actualTypeDef != null &&
			actualTypeDef.copyFuncDefine != null)
		{
			var copyFunc = actualTypeDef.copyFuncDefine;
			if (actualTypeDef.isGeneric() && resolvedTypeName.genericArgs != null)
			{
				var calleeGenerics = resolvedTypeName.usedGenerics;
				if (calleeGenerics == null)
				{
					var calleeTypeNames = new TypeName[resolvedTypeName.genericArgs.Length];
					var calleeTypeDefs = new TypeDefine[resolvedTypeName.genericArgs.Length];
					for (int i = 0; i < resolvedTypeName.genericArgs.Length; ++i)
					{
						var argName = this.resolveActiveTypeName(resolvedTypeName.genericArgs[i].typeName)!;
						calleeTypeNames[i] = argName;
						calleeTypeDefs[i] = argName.getTypeDefine()!;
					}
					calleeGenerics = new UsedGenerics(calleeTypeNames, calleeTypeDefs);
				}

				var prevTypeDef = this.activeGenericTypeDefine;
				var prevGenerics = this.activeGenerics;
				this.activeGenericTypeDefine = actualTypeDef;
				this.activeGenerics = calleeGenerics;

				this.writeCallFuncName(writer, copyFunc);

				this.activeGenericTypeDefine = prevTypeDef;
				this.activeGenerics = prevGenerics;
			}
			else
			{
				this.writeCallFuncName(writer, copyFunc);
			}

			writer.Write('(');
			this.writeMeArgument(writer, copyAction.node, copyFunc);
			writer.Write(')');
			return;
		}

		if (copyAction.node is Name copyName &&
			copyName.define is DataDefine copyData &&
			copyData.isIndirectRef(resolvedTypeName))
		{
			writer.Write("(*");
			this.writeNode(writer, copyAction.node, DefineContext.Function);
			writer.Write(')');
		}
		else
		{
			this.writeNode(writer, copyAction.node, DefineContext.Function);
		}
	}

	public override void writeTakeAction(StreamWriter writer, TakeAction takeAction, DefineContext context)
	{
		if (!takeAction.isNullingField)
		{
			this.writeNode(writer, takeAction.node, DefineContext.Function);
			return;
		}

		var resolvedTypeName = this.resolveActiveTypeName(takeAction.node.getTypeName());
		if (resolvedTypeName == null)
		{
			throw new Compiler.Error($"TakeAction's node has no TypeName: {takeAction.keyToken.toError()}");
		}

		this.writeMangledTypePath(writer, resolvedTypeName);
		writer.Write("__take(&");
		this.writeNode(writer, takeAction.node, DefineContext.Function);
		writer.Write(')');
	}

	public override void writeFreeAction(StreamWriter writer, FreeAction freeAction, int tabCount)
	{
		if (freeAction.node == null) throw new Compiler.Error("FreeAction's node is null");
		if (freeAction.call == null) throw new Compiler.Error("FreeAction's call is null");

		var nodeTypeName = freeAction.node.getTypeName();
		if (nodeTypeName == null) throw new Compiler.Error("FreeAction's node has no TypeName");

		if (nodeTypeName.isOptional())
		{
			writer.Write("if (");
			this.writeNode(writer, freeAction.node, DefineContext.Function);
			writer.Write(" != 0) ");
		}

		this.writeCall(writer, freeAction.call, DefineContext.Function);
	}
}
