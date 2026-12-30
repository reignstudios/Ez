namespace Ez;

// What goes when a value of a type goes: the type itself, and what it owns through its fields and its type
// arguments (`List<Crate>` owns crates), once those arguments are known.
//
// One walk, used by every analysis that asks it. Each says what it does with what the walk finds:
//   the check of weak references (`TakeAction`): which types a statement destroys.
//   the `all` loop and row checks (`AllLoopAnalysis`): which types with rows lose them.
//
// A weak reference, a pointer and a `ref` field own nothing. A `union` never destructs and holds no owner.
internal abstract class OwnedWalk
{
	internal const int depthLimit = 16;

	// A type that goes with the value. `hasArguments`: it was named with its type arguments, which are walked too.
	// False when its fields need no walk: it was seen before, or a value of it is never owned.
	protected abstract bool enter(TypeDefine type, bool hasArguments);

	// A value of a type parameter, where the walk has no argument for it: in a function of a generic type.
	protected abstract void parameter(GenericDefine parameter);

	// An owned value of a trait type, which may hold any type that implements the trait.
	protected abstract void traitValue(TypeDefine trait, int depth);

	// Something the walk cannot follow: a type with no definition, nested too deep, or a generic base.
	protected abstract void unknown();

	internal void walk(TypeName? typeName, int depth = 0, bool viaField = false)
	{
		if (typeName == null || typeName.isWeak()) return;
		if (depth > depthLimit)
		{
			this.unknown();
			return;
		}
		if (typeName.genericArgs != null)
		{
			foreach (var generic in typeName.genericArgs) this.walk(generic.typeName, depth + 1, viaField);
		}
		if (typeName.hasPointerMarks()) return;
		var define = typeName.getTypeDefine();
		define = define?.getTypeDefine() ?? define;
		if (define == null)
		{
			this.unknown(); // A tuple or another type with no definition to walk.
			return;
		}
		// A field whose type is a parameter of its own type is covered by the type arguments of the value.
		if (viaField && define is GenericDefine) return;
		var hasArguments = typeName.genericArgs != null && define.genericDefines != null && typeName.genericArgs.Length == define.genericDefines.Length;
		this.walkType(define, depth, hasArguments);
	}

	internal void walkType(TypeDefine type, int depth = 0, bool hasArguments = false)
	{
		if (type is GenericDefine generic)
		{
			if (generic.valueType == null) this.parameter(generic);
			return;
		}
		if (type.isUnion()) return;
		if (type.isTrait())
		{
			this.traitValue(type, depth);
			return;
		}
		if (!this.enter(type, hasArguments)) return;
		this.walkFields(type, depth);
	}

	// The owning fields of a type and of its bases.
	internal void walkFields(TypeDefine type, int depth = 0)
	{
		TypeDefine? current = type;
		while (current != null)
		{
			if (current != type && current.isGeneric()) this.unknown(); // The arguments of a base are not walked.
			if (current.definition is CodeScope { varDefines: not null } code)
			{
				foreach (var field in code.varDefines)
				{
					if (!field.isMember() || field.isRef()) continue;
					this.walk(field.getTypeName(), depth + 1, true);
				}
			}
			current = current.getBaseDefine();
		}
	}

	// The type a call is made on: `names` in `names.clear()`, and the type itself in `List<Text>()`.
	internal static TypeName? receiverOf(Call? call)
	{
		if (call == null) return null;
		if (call.node is DotOperator dot) return dot.nodeA.getTypeName();
		if (call.node is TypeName constructed) return constructed;
		return null;
	}

	// The argument `receiver` has for a parameter of its type: `Text` for `Item` in `List<Text>`.
	// Null when the receiver is another type than the parameter's, or is named without its arguments.
	internal static TypeName? argumentOf(TypeName? receiver, GenericDefine parameter)
	{
		if (receiver == null || receiver.genericArgs == null || parameter.index >= receiver.genericArgs.Length) return null;
		var define = receiver.getTypeDefine();
		define = define?.getTypeDefine() ?? define;
		if (define == null || parameter.ownDefine != define) return null;
		return receiver.genericArgs[parameter.index].typeName;
	}
}
