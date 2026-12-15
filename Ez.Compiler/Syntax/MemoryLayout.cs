namespace Ez;

using System;
using System.Collections.Generic;

internal sealed record MemoryLayout(int size, int alignment)
{
	private static MemoryLayout pointer => new(RamLayout.addressSize, RamLayout.addressAlignment);
	private static MemoryLayout weak => new(2 * RamLayout.addressSize, RamLayout.addressAlignment);

	internal static MemoryLayout resolve(TypeName type)
	{
		if (!OperatingSystem.IsWindows() || System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture != System.Runtime.InteropServices.Architecture.X64)
			throw new Compiler.Error($"Memory layout queries currently require the Windows x64 target: {type.token.toError()}");
		
		return resolve(type, new HashSet<(TypeDefine, UsedGenerics?)>());
	}

	private static MemoryLayout resolve(TypeName type, HashSet<(TypeDefine, UsedGenerics?)> active)
	{
		if (type.pointerTokens != null) return pointer;
		if (type.isWeak()) return weak;
		if (type.define is TypeDefine alias && alias.aliasTargetTypeName != null)
			return resolve(alias.aliasTargetTypeName.substituteGenerics(type), active);
		
		var definition = type.getTypeDefine();
		if (definition == null || definition is GenericDefine)
			throw new Compiler.Error($"Memory layout requires a concrete type: {type.token.toError()}");
		
		var bindings = type.usedGenerics;
		if (definition.isGeneric() && bindings == null) bindings = findSpecialization(definition, type);
		if (definition.isGeneric() && bindings == null)
			throw new Compiler.Error($"Memory layout requires a concrete specialization: {type.token.toError()}");
		
		var key = (definition, bindings);
		if (!active.Add(key))
			throw new Compiler.Error($"Recursive by-value memory layout: {type.token.toError()}");
		
		try
		{
			if (bindings == null) return definition.memoryLayout ??= calculate(definition, null, active);
			return definition.specializedMemoryLayouts.GetOrAdd(bindings, _ => calculate(definition, bindings, active));
		}
		finally
		{
			active.Remove(key);
		}
	}

	// A type substituted during the build has no cached bindings; its specialization is already registered.
	private static UsedGenerics? findSpecialization(TypeDefine definition, TypeName type)
	{
		if (type.genericArgs == null || definition.usedGenerics == null) return null;
		foreach (var specialization in definition.usedGenerics)
		{
			if (specialization.arguments.Length != type.genericArgs.Length) continue;
			var isMatch = true;
			for (int i = 0; i < type.genericArgs.Length; ++i)
			{
				if (!UsedGenerics.argumentsMatch(type.genericArgs[i], specialization.arguments[i]))
				{
					isMatch = false;
					break;
				}
			}
			if (isMatch) return specialization;
		}
		return null;
	}

	private static MemoryLayout calculate(TypeDefine definition, UsedGenerics? bindings, HashSet<(TypeDefine, UsedGenerics?)> active)
	{
		var external = definition.getAttribute<ExternAttribute>();
		if (definition.externLayout is MemoryLayout cached) return cached;
		
		if (external != null)
		{
			if (external.sizeExpression != null && external.alignmentExpression != null)
			{
				var externSize = RamLayout.evaluate(external.sizeExpression, definition);
				var externAlignment = RamLayout.evaluate(external.alignmentExpression, definition);
				if (externSize <= 0 || externAlignment <= 0 || (externAlignment & (externAlignment - 1)) != 0 || externSize % externAlignment != 0)
					throw new Compiler.Error($"Invalid extern size or alignment: {definition.nameToken.toError()}");
				
				return new MemoryLayout(externSize, externAlignment);
			}
			
			throw new Compiler.Error($"Extern type requires explicit size and alignment: {definition.nameToken.toError()}");
		}
		
		if (definition.definition is EnumScope) return new MemoryLayout(RamLayout.intSize, RamLayout.intAlignment);
		if (definition.definition is not CodeScope scope) throw new Compiler.Error($"Type has no concrete memory layout: {definition.nameToken.toError()}");

		int size = 0;
		int alignment = 1;
		bool union = definition.keyToken.kind == Token.Kind.UnionKeyword;
		
		void add(MemoryLayout layout, bool flexible = false)
		{
			alignment = Math.Max(alignment, layout.alignment);
			if (union) size = Math.Max(size, layout.size);
			else size = checked(roundUp(size, layout.alignment) + (flexible ? 0 : layout.size));
		}
		
		var baseType = definition.getBaseTypeName();
		if (baseType != null) add(resolve(baseType.substituteGenerics(definition, bindings), active));
		
		if (scope.varDefines != null)
		{
			foreach (var field in scope.varDefines)
			{
				if (field.meToken == null || field.isDef() || field.isIteratorBinding) continue;
				var type = field.getTypeName()!.substituteGenerics(definition, bindings);
				var layout = type.isWeak() ? weak : field.isIndirectRef(type) || type.getTypeDefine()?.isPointerWhenMember() == true
					? pointer : resolve(type, active);
				add(layout, field.flexibleArrayToken != null);
			}
		}
		
		return new MemoryLayout(roundUp(size, alignment), alignment);
	}

	private static int roundUp(int size, int alignment) => checked(size + alignment - 1) & -alignment;
}
