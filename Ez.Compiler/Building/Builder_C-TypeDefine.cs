namespace Ez;

using System.IO;

public partial class Builder_C
{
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
			if (typeDefine.isError() && typeDefine != Compiler.ezType_Error && typeDefine.freeFuncDefine != null)
				this.writeErrorKind(writer, typeDefine);
			this.writeTraitTables(writer, typeDefine);
		}
	}

	// One table per trait the type implements, itself or through a base type: its destructors, then the functions
	// that implement the trait's, in the order the trait declares them.
	private void writeTraitTables(StreamWriter writer, TypeDefine typeDefine)
	{
		if (this.isHeader) return;
		foreach (var impl in TraitImpl.tablesOf(typeDefine))
		{
			writer.WriteLine();
			writer.Write("EzTraitFunction* const ");
			writer.Write(Lowering.tableName(this.pathText(typeDefine), this.pathText(impl.trait)));
			writer.WriteLine("[] = {");
			// A node is never destroyed through a trait reference: it goes with its host.
			if (typeDefine.isStoreHeap())
			{
				this.writeTraitTableEntry(writer, typeDefine.freeFuncDefine!);
				this.writeTraitTableEntry(writer, typeDefine.killFuncDefine ?? typeDefine.freeFuncDefine!);
			}
			else
			{
				writer.WriteLine("\t0,");
				writer.WriteLine("\t0,");
			}
			foreach (var declared in impl.trait.traitFunctions()) this.writeTraitTableEntry(writer, impl.functions[declared]);
			writer.WriteLine("};");
		}
	}

	private void writeTraitTableEntry(StreamWriter writer, FuncDefine function)
	{
		writer.Write("\t(EzTraitFunction*)");
		this.writeFuncName(writer, function);
		writer.WriteLine(",");
	}

	private string pathText(NamedDefine define)
	{
		var text = new MemoryStream();
		var pathWriter = new StreamWriter(text);
		this.writePath(pathWriter, define);
		pathWriter.Flush();
		return System.Text.Encoding.UTF8.GetString(text.ToArray());
	}

	// The descriptor `!!` clauses compare against; it also lets the runtime destroy an error of unknown type.
	private void writeErrorKind(StreamWriter writer, TypeDefine typeDefine)
	{
		writer.WriteLine();
		writer.Write("struct EzErrorKind ");
		this.writePath(writer, typeDefine);
		writer.Write("__kind = { \"");
		writer.Write(typeDefine.nameToken.toText());
		writer.Write("\", (void (*)(void*))");
		this.writeFuncName(writer, typeDefine.freeFuncDefine!);
		writer.Write(", ");

		// Where the `Text` field `message` is, of the type or of a base: a fault that reaches the entry point prints it.
		var path = messagePath(typeDefine);
		if (path == null) writer.Write("0");
		else
		{
			writer.Write("offsetof(struct ");
			this.writePath(writer, typeDefine);
			writer.Write(", ");
			writer.Write(path);
			writer.Write(")");
		}
		writer.WriteLine(" };");
	}

	// The C member of the `message` field of an error, as `base._message` for one its base declares, or null.
	private static string? messagePath(TypeDefine typeDefine)
	{
		var prefix = "";
		for (var type = typeDefine; type != null; type = type.getBaseDefine())
		{
			if (type.definition is CodeScope code && code.varDefines != null)
			{
				foreach (var field in code.varDefines)
				{
					if (!field.isMember() || field.nameToken.toText() != "message") continue;
					if (!BinaryOperator.isPlainText(field.getTypeName())) return null;
					return prefix + "_message";
				}
			}
			prefix += "base.";
		}
		return null;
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

	// ---

	private void writeTypeStart(StreamWriter writer, TypeDefine typeDefine)
	{
		if (typeDefine.isFlags())
		{
			// A set of flags is an integer under the name of its type.
			this.writePath(writer, typeDefine);
			return;
		}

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
		if (typeDefine.isFlags() && typeDefine.definition is EnumScope flagsScope)
		{
			this.writeFlagsDefine(writer, typeDefine, flagsScope);
		}
		else if (typeDefine.definition is EnumScope enumScope)
		{
			this.writeTypeStart(writer, typeDefine);
			this.writeEnumDefineValues(writer, enumScope, 0);
		}
		else if (typeDefine.definition is CodeScope codeScope)
		{
			this.writeTypeStart(writer, typeDefine);
			this.writeTypeDefineVars(writer, typeDefine, codeScope, 0);
			this.writeLayoutCheck(writer, typeDefine, usedGenerics);

			if (typeDefine.usesMemberTake)
			{
				this.writeMemberTakeHelper(writer, typeDefine);
			}
		}
	}

	// `enum Name @flags`: the type is the smallest unsigned integer with a bit for every value, and each value is its bit.
	private void writeFlagsDefine(StreamWriter writer, TypeDefine typeDefine, EnumScope scope)
	{
		writer.Write("typedef uint");
		writer.Write(Flags.sizeOf(typeDefine) * 8);
		writer.Write("_t ");
		this.writePath(writer, typeDefine);
		writer.WriteLine(";");
		if (scope.valueDefines == null) return;
		for (int i = 0; i < scope.valueDefines.Length; ++i)
		{
			writer.Write("#define ");
			this.writePath(writer, scope.valueDefines[i]);
			writer.Write(" ((");
			this.writePath(writer, typeDefine);
			writer.Write(")(UINT64_C(1) << ");
			writer.Write(i);
			writer.WriteLine("))");
		}
	}

	// Has the C compiler confirm the size and alignment the compiler computed for the type, from the target profile.
	// A profile that is wrong for the machine then fails when the C is compiled, with the name of the type.
	private void writeLayoutCheck(StreamWriter writer, TypeDefine typeDefine, UsedGenerics? usedGenerics)
	{
		var layout = MemoryLayout.tryOf(typeDefine, usedGenerics);
		if (layout == null) return;

		writer.Write("EZ_LAYOUT(");
		this.writeTypeStart(writer, typeDefine);
		writer.Write(", ");
		this.writePath(writer, typeDefine);
		writer.Write(", ");
		writer.Write(layout.size);
		writer.Write(", ");
		writer.Write(layout.alignment);
		writer.WriteLine(");");
	}

	private void writeMemberTakeHelper(StreamWriter writer, TypeDefine typeDefine)
	{
		void writeSlotPtrType(CAttribute? externAttr)
		{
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

		var externAttr = typeDefine.getAttribute<CAttribute>();

		writer.Write("static ");
		writeSlotPtrType(externAttr);
		writer.Write(' ');
		this.writePath(writer, typeDefine);
		writer.Write("__take(");
		writeSlotPtrType(externAttr);
		writer.WriteLine("* slot) {");
		
		writeTabs(writer, 1);
		writeSlotPtrType(externAttr);
		writer.WriteLine(" value = *slot;");
		
		writeTabs(writer, 1);
		writer.WriteLine("*slot = 0;");
		
		writeTabs(writer, 1);
		writer.WriteLine("return value;");
		
		writer.WriteLine("}");
	}

	// ---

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
			if (varDefine.extensionScope != null) continue;
			if (varDefine.meToken != null) continue;
			if (varDefine.isDef()) continue;

			writer.WriteLine();
			this.writeNode(writer, varDefine, DefineContext.Member, tabCount);
			writer.Write(';');
		}
	}
}
