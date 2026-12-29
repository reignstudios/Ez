namespace Ez;

public abstract class Attribute
{
	// Base type for all Attributes.
}

public class CAttribute : Attribute
{
	public Literal nameLiteral;
	internal Node? sizeExpression;
	internal Node? alignmentExpression;

	public CAttribute(Literal name)
	{
		this.nameLiteral = name;
	}
}

// `@GLSL("name")`: what a type or a function is in a shader, where the shader language has its own.
public class GLSLAttribute : Attribute
{
	public Literal nameLiteral;

	public GLSLAttribute(Literal name)
	{
		this.nameLiteral = name;
	}

	internal string name()
	{
		return this.nameLiteral.token.toText();
	}
}

public class UnsetAttribute : Attribute { }
public class UnsafeAttribute : Attribute {}

// The member passed in place of a value of the type in a C variadic (`...`) position.
public sealed class ToParamAttribute : Attribute { }

// A constructor that is called implicitly to convert its one parameter. See `AutoInit`.
public sealed class AutoInitAttribute : Attribute { }

// A type whose values are copied without `copy` being written. See `AutoCopy`.
public sealed class AutoCopyAttribute : Attribute { }

// Field access, see `AccessAnalysis`.
public sealed class HiddenAttribute : Attribute { }

// On a module-level `var`: shared between threads, and used only inside a `lock` of it. See `ThreadAnalysis`.
public sealed class SharedAttribute : Attribute { }

// On a type. `@sends`: it may move to another thread although it holds a raw pointer, when its type arguments may.
// `@stays`: it must stay on its thread although its fields could move.
// `@flags` on an `enum`: each value is one bit, and a variable holds a set of them. See `Flags`.
public sealed class FlagsAttribute : Attribute { }

// `@mode` on an `enum`: a field of it in the root of a host sorts the rows of the host type by value. See `Mode`.
public sealed class ModeAttribute : Attribute { }

public sealed class SendsAttribute : Attribute { }
public sealed class StaysAttribute : Attribute { }

// On a function: its text arguments are taken as written, so a formatted text literal is refused (a `printf` format).
public sealed class NoFormatAttribute : Attribute { }

// On a function: every call of it is replaced by its body, where the C compiler can do that. See `InlineAttribute.validate`.
public sealed class InlineAttribute : Attribute
{
	internal static void validate(FuncDefine function)
	{
		if (!function.hasAttribute<InlineAttribute>()) return;
		var name = function.nameToken.toText();
		if (function.hasAttribute<CAttribute>())
			throw new Compiler.Error($"`@inline` is for a function written in Ez, and `{name}` is a C function: {function.nameToken.toError()}" + Compiler.guide("inline"));
		if (function.keyToken.kind == Token.Kind.IterKeyword)
			throw new Compiler.Error($"`@inline` is not written on an iterator, which is always part of the loop that uses it: {function.nameToken.toError()}" + Compiler.guide("inline"));
		if (function.isDeclaration || function.definition is not CodeScope)
			throw new Compiler.Error($"`@inline` needs a function with a body, and `{name}` has none: {function.nameToken.toError()}" + Compiler.guide("inline"));
	}
}
public sealed class PrivateAttribute : Attribute { }
public sealed class PublicAttribute : Attribute { }

// `@needs(Type)` on a type: a value of it is destroyed before the `Type` it was made from. See `Needs`.
public sealed class NeedsAttribute(Node target) : Attribute
{
	public readonly Node target = target;
}

public sealed class AutoCastAttribute(Node target) : Attribute
{
	public readonly Node target = target;

	internal static bool allows(TypeName? source, TypeName? destination)
	{
		var attributes = source?.getTypeDefine()?.attributes;
		if (source == null || attributes == null || destination == null || source.hasPointerMarks()) return false;
		
		foreach (var attribute in attributes)
		{
			if (attribute is not AutoCastAttribute conversion) continue;
			var target = conversion.target.getTypeName()?.substituteGenerics(source);
			if (target != null && UsedGenerics.typeNamesMatch(target, destination)) return true;
		}
		
		return false;
	}
}

public sealed class IntegerAttribute(bool signed) : Attribute
{
	public readonly bool signed = signed;
	public TypeDefine? typeDefine { get; internal set; }
}

public sealed class DecimalAttribute : Attribute { }

// A truth value: stored like a small integer, but not a number. See `BoolRules`.
public sealed class BooleanAttribute : Attribute { }
