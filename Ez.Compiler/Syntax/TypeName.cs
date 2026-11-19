namespace Ez;

// ---

public class TypeMarks
{
	public Token? optionToken;
	public TypeMark[]? marks;

	public TypeMarks(Token? optionToken, TypeMark[]? marks)
	{
		this.optionToken = optionToken;
		this.marks = marks;
	}
}

public struct TypeMark
{
	public Token? pointerToken;
	public Token? optionToken;

	public TypeMark(Token? pointerToken, Token? optionToken)
	{
		this.pointerToken = pointerToken;
		this.optionToken = optionToken;
	}
}

// ---

public class Generic
{
	public Node typeNode;
	public TypeName? typeName;

	public Generic(Node typeNode)
	{
		this.typeNode = typeNode;
	}

	public void resolveStructure(Module? ownModule, Scope? ownScope)
	{
		this.typeNode.resolveStructure(ownModule, ownScope, null);
	}

	public void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		this.typeNode.resolveStatements(ownModule, ownScope, null, caller);
		this.typeName = this.typeNode.getTypeName();
	}
}

// ---

public class TypeName : Name
{
	public Generic[]? genericArgs;
	public TypeMarks? typeMarks;
	public TypeDefine? typeDefine;

	public TypeName(Token token, Generic[]? genericArgs, TypeMarks? typeMarks) : base(token)
	{
		this.typeMarks = typeMarks;
		this.genericArgs = genericArgs;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		// Resolve generic arguments.
		if (this.genericArgs != null)
		{
			foreach (var generic in this.genericArgs)
			{
				generic.resolveStructure(ownModule, ownScope);
			}
		}

		//// Resolve name structure.
		//base.resolveStructure(ownModule, ownScope);

		// Resolve type-name defines during structure pass.
		this.resolveDefine(ownModule, ownScope, context, null);

		if (this.define is TypeDefine typeDef)
		{
			this.typeDefine = typeDef;
		}
		else if (this.define is DefDefine defDef && defDef.isTypeAlias)
		{
			if (defDef.getTypeDefine() == null)
			{
				defDef.resolveStructure(defDef.ownModule, defDef.ownScope, null);
			}
			this.typeDefine = defDef.getTypeDefine();
		}
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		// Resolve generic arguments.
		if (this.genericArgs != null)
		{
			foreach (var generic in this.genericArgs)
			{
				generic.resolveStatements(ownModule, ownScope, context, caller);
			}
		}

		// Resolve name statements.
		base.resolveStatements(ownModule, ownScope, context, caller);
	}

	public override TypeName? getTypeName()
	{
		if (this.isEnum()) return base.getTypeName();
		return this; // Return this TypeName directly.
	}

	public override bool isTypeName()
	{
		//if (this.isEnum()) return false;
		//if (this.isModule()) return false;
		return true;
	}

	public override bool hasMemoryAddress()
	{
		if (this.isEnum()) return base.hasMemoryAddress();
		return false; // Override Name's virtual cause TypeNames never hold Memory.
	}

	public override int getPointerDepth(DefineContext context, int depth)
	{
		var defaultCount = (this.typeDefine != null && this.typeDefine.isPointer(context)) ? 1 : 0;
		var typeMarksCount = (this.typeMarks != null && this.typeMarks.marks != null) ? this.typeMarks.marks.Length : 0;
		return depth + defaultCount + typeMarksCount;
	}

	public bool isOptional()
	{
		return (this.typeMarks != null);
	}

	public bool isPointerWhenMember()
	{
		if (this.typeDefine == null) throw new Compiler.Error($"TypeName's TypeDefine is null: {this.token.toText()}");
		if (this.typeDefine.isPointerWhenMember()) return true;
		return this.isOptional();
	}

	public bool isPointerWhenPassed()
	{
		if (this.typeDefine == null) throw new Compiler.Error($"TypeName's TypeDefine is null: {this.token.toText()}");
		if (this.typeDefine.isPointerWhenPassed()) return true;
		return this.isOptional();
	}

	public bool isEnum()
	{
		return (this.typeDefine != null && this.typeDefine.isEnum());
	}

	public bool isTextual()
	{
		if (this.typeDefine == Compiler.literalType_Text) return true;
		if (this.typeDefine == Compiler.literalType_C_Char && this.typeMarks != null) return true;
		return false;
	}

	public bool isNilable()
	{
		if (this.typeDefine == Compiler.literalType_C_Void) return true; // NOTE: `nil` literal sets TypeDefine as `void`.. might want to make a special `Nil` type for this in the future.
		return this.isOptional();
	}

	public bool isUnowned()
	{
		if (this.typeMarks == null) return false;
		if (this.typeMarks.optionToken == null) return false;

		var optionToken = (Token)this.typeMarks.optionToken;
		return (optionToken.kind == Token.Kind.ExclamationMark);
	}
}