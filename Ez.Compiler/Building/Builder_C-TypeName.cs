namespace Ez;

using System.IO;
using System.Reflection;

public partial class Builder_C
{
	public override void writeTypeName(StreamWriter writer, TypeName typeName, DefineContext context)
	{
		var resolvedTypeName = this.getBoundTypeName(typeName);
		
		if (context != DefineContext.Generic && resolvedTypeName.isConst())
		{
			writer.Write("const ");
		}

		if (context != DefineContext.Generic && resolvedTypeName.isWeak())
		{
			var weakDefine = resolvedTypeName.getTypeDefine();
			weakDefine = weakDefine?.getTypeDefine() ?? weakDefine;
			writer.Write("struct ");
			writer.Write(weakDefine != null && weakDefine.isTrait() ? "EzTraitWeak" : "EzWeak");
			this.writeTypePointers(writer, resolvedTypeName);
			return;
		}

		var typeDefine = resolvedTypeName.getTypeDefine(); // Get the actual type define (ie, handle aliases).
		if (typeDefine == null) throw new Compiler.Error($"TypeName's type define is null: {typeName.token.toError()}");

		// A binding of trait type is the instance and the function table of its type.
		if (context != DefineContext.Generic && (typeDefine.getTypeDefine() ?? typeDefine).isTrait())
		{
			writer.Write("struct EzTrait");
			this.writeTypePointers(writer, resolvedTypeName);
			return;
		}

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
					if (resolvedTypeName.genericArgs[i].value is SpecializationValue value)
					{
						writer.Write('_');
						writer.Write(value.getSuffix());
					}
					else if (genericTypeName != null)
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
			if (typeDefine.isPointer(context) && !resolvedTypeName.isAspectArray())
			{
				writeConstPointer(writer, typeName);
			}

			this.writeTypePointers(writer, resolvedTypeName);
		}
	}

	// ---

	private void writeConstPointer(StreamWriter writer, TypeName typeName)
	{
		// `const` protects what is pointed to; the pointer itself can be rebound.
		writer.Write("*");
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
		var resolved = this.getBoundTypeName(typeName);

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
				if (arg.value != null)
				{
					writer.Write('_');
					writer.Write(arg.value.getSuffix());
				}
				else if (arg.typeName != null)
				{
					writer.Write('_');
					this.writeMangledTypePath(writer, arg.typeName);
				}
			}
		}
	}

	// ---

	private TypeName getBoundTypeName(TypeName typeName)
	{
		if (this.activeGenerics != null && this.activeGenericTypeDefine != null)
			typeName = this.activeGenerics.getBoundType(this.activeGenericTypeDefine, typeName);
		if (this.activeValueFunction != null && this.activeFunctionBindings != null)
			typeName = this.activeFunctionBindings.getBoundType(this.activeValueFunction, typeName);
		return typeName;
	}
}
