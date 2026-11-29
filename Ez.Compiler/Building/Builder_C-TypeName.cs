namespace Ez;

using System.IO;

public partial class Builder_C
{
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

	// ---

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

	// ---

	private bool isScopeExitObject(TypeName type)
	{
		var typeDef = this.resolveActiveTypeName(type)?.getTypeDefine();
		return (typeDef?.getTypeDefine() ?? typeDef)?.isOwningHeapType() == true;
	}

	// ---

	// TODO: This function is used in a LOT of places and it seems very heavy.
	// It generated new heap-allocated TypeName objects. Lets try to improve this
	// by instead keeping cleaner copies of TypeName's accessable so code doesn't
	// need to invoke an allocating function in the Builder multiple places.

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
}