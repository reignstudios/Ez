namespace Ez;

using System;
using System.Collections.Generic;

internal sealed record MemoryLayout(int size, int alignment)
{
	private static MemoryLayout pointer => new(RamLayout.addressSize, RamLayout.addressAlignment);
	private static MemoryLayout weak => new(2 * RamLayout.addressSize, RamLayout.addressAlignment);
	// A binding of a trait is the instance and the table of its type (`EzTrait`); a weak one adds the generation.
	private static MemoryLayout trait => new(2 * RamLayout.addressSize, RamLayout.addressAlignment);
	private static MemoryLayout traitWeak => new(3 * RamLayout.addressSize, RamLayout.addressAlignment);

	private static bool isTraitBinding(TypeName type)
	{
		var define = type.getTypeDefine();
		define = define?.getTypeDefine() ?? define;
		return define != null && define is not GenericDefine && define.isTrait();
	}

	internal static MemoryLayout resolve(TypeName type)
	{
		return resolve(type, new HashSet<(TypeDefine, UsedGenerics?)>());
	}

	private static MemoryLayout resolve(TypeName type, HashSet<(TypeDefine, UsedGenerics?)> active)
	{
		if (type.pointerTokens != null) return pointer;
		if (isTraitBinding(type)) return type.isWeak() ? traitWeak : trait;
		if (type.isWeak()) return weak;
		if (type.define is TypeDefine alias && alias.aliasTargetTypeName != null)
			return resolve(alias.aliasTargetTypeName.substituteGenerics(type), active);
		
		var definition = type.getTypeDefine();
		if (definition == null || definition is GenericDefine)
			throw new Compiler.Error($"Memory layout requires a concrete type: {type.token.toError()}" + Compiler.guide("layout"));
		
		var bindings = type.usedGenerics;
		if (definition.isGeneric() && bindings == null) bindings = findSpecialization(definition, type);
		if (definition.isGeneric() && bindings == null)
			throw new Compiler.Error($"Memory layout requires a concrete specialization: {type.token.toError()}" + Compiler.guide("layout"));
		
		var key = (definition, bindings);
		if (!active.Add(key))
			throw new Compiler.Error($"Recursive by-value memory layout: {type.token.toError()}" + Compiler.guide("layout"));
		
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

	// The layout of a type as the C backend writes it: `bindings` is the specialization, for a generic type.
	// Null when the compiler has no layout for it.
	internal static MemoryLayout? tryOf(TypeDefine definition, UsedGenerics? bindings)
	{
		try
		{
			if (bindings == null) return definition.memoryLayout ??= calculate(definition, null, new HashSet<(TypeDefine, UsedGenerics?)>());
			return definition.specializedMemoryLayouts.GetOrAdd(bindings, _ => calculate(definition, bindings, new HashSet<(TypeDefine, UsedGenerics?)>()));
		}
		catch (Compiler.Error)
		{
			return null;
		}
	}

	private static MemoryLayout calculate(TypeDefine definition, UsedGenerics? bindings, HashSet<(TypeDefine, UsedGenerics?)> active)
	{
		var external = definition.getAttribute<CAttribute>();
		if (definition.externLayout is MemoryLayout cached) return cached;
		
		if (external != null)
		{
			if (external.sizeExpression != null && external.alignmentExpression != null)
			{
				var externSize = RamLayout.evaluate(external.sizeExpression, definition);
				var externAlignment = RamLayout.evaluate(external.alignmentExpression, definition);
				if (externSize <= 0 || externAlignment <= 0 || (externAlignment & (externAlignment - 1)) != 0 || externSize % externAlignment != 0)
					throw new Compiler.Error($"Invalid extern size or alignment: {definition.nameToken.toError()}" + Compiler.guide("layout"));
				
				return new MemoryLayout(externSize, externAlignment);
			}
			
			throw new Compiler.Error($"Extern type requires explicit size and alignment: {definition.nameToken.toError()}" + Compiler.guide("layout"));
		}
		
		if (definition.isFlags()) return new MemoryLayout(Flags.sizeOf(definition), Flags.sizeOf(definition));
		if (definition.definition is EnumScope) return new MemoryLayout(RamLayout.intSize, RamLayout.intAlignment);
		if (definition.definition is not CodeScope scope) throw new Compiler.Error($"Type has no concrete memory layout: {definition.nameToken.toError()}" + Compiler.guide("layout"));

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
				// A pointer mark comes first: `Item[]` with a weak `Item` is one pointer, not a weak reference.
				MemoryLayout layout;
				if (type.pointerTokens != null) layout = pointer;
				else if (isTraitBinding(type)) layout = type.isWeak() ? traitWeak : trait;
				else if (type.isWeak()) layout = weak;
				else if (field.isIndirectRef(type) || type.getTypeDefine()?.isPointerWhenMember() == true) layout = pointer;
				else layout = resolve(type, active);
				add(layout, field.flexibleArrayToken != null);
			}
		}
		
		return new MemoryLayout(roundUp(size, alignment), alignment);
	}

	private static int roundUp(int size, int alignment) => checked(size + alignment - 1) & -alignment;
}
