namespace Ez;

using System.IO;
using System.Reflection;

public partial class Builder_C
{
	public override void writeTypeName(StreamWriter writer, TypeName typeName, DefineContext context)
	{
		var resolvedTypeName = this.resolveActiveTypeName(typeName)!;
		
		if (context != DefineContext.Generic && resolvedTypeName.isConst())
		{
			writer.Write("const ");
		}

		if (context != DefineContext.Generic && resolvedTypeName.isUnowned())
		{
			writer.Write("struct ");
			writer.Write(EzWeak_Type);
			this.writeTypePointers(writer, resolvedTypeName);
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
			if (typeDefine.isPointer(context))
			{
				writeConstPointer(writer, typeName);
			}

			this.writeTypePointers(writer, resolvedTypeName);
		}
	}

	// ---

	private void writeConstPointer(StreamWriter writer, TypeName typeName)
	{
		if (typeName.isConst())
		{
			writer.Write("* const ");
		}
		else
		{
			writer.Write("*");
		}
	}

	private void writeTypePointers(StreamWriter writer, TypeName typeName)
	{
		if (typeName.pointerTokens == null) return;

		foreach (var pointer in typeName.pointerTokens)
		{
			writeConstPointer(writer, typeName);
		}
	}

	// ---

	private void writeMangledTypePath(StreamWriter writer, TypeName typeName, bool includeDecorations = true)
	{
		var resolved = this.resolveActiveTypeName(typeName)!;

		if (includeDecorations)
		{
			if (resolved.isConst())
			{
				writer.Write("qconst_");
			}

			switch (resolved.markToken?.kind)
			{
				case Token.Kind.QuestionMark: writer.Write("qoptional_"); break;
				case Token.Kind.ExclamationMark: writer.Write("qweak_"); break;
			}
			
			if (resolved.pointerTokens != null)
			{
				foreach (var pointer in resolved.pointerTokens)
				{
					switch (pointer.kind)
					{
						case Token.Kind.MultiplyOperator: writer.Write("qptr_"); break;
						case Token.Kind.ArrayPtr: writer.Write("qarray_"); break;
					}
				}
			}
		}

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

	// ---

	private bool isScopeExitObject(TypeName typeName)
	{
		var typeDef = this.resolveActiveTypeName(typeName)?.getTypeDefine();
		return (typeDef?.getTypeDefine() ?? typeDef)?.isOwningHeapType() == true;
	}

	// ---

	// TODO: This function is used in a LOT of places and it seems very heavy.
	// It generated new heap-allocated TypeName objects. Lets try to improve this
	// by instead keeping cleaner copies of TypeName's accessable so code doesn't
	// need to invoke an allocating function in the Builder multiple places.

	private TypeName? resolveActiveTypeName(TypeName? typeName)
	{
		return typeName?.substituteGenerics(this.activeGenericTypeDefine, this.activeGenerics);
	}
}
