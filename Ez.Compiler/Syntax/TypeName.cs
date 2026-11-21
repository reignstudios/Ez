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
		this.typeName = this.typeNode.getTypeName();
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
	public UsedGenerics? usedGenerics;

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

		this.validateGenericArity();
		this.validateTypeMarks();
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

		if (this.typeDefine == null)
		{
			this.typeDefine = this.define?.getTypeDefine();
		}

		this.validateGenericArity();
		this.validateTypeMarks();
	}

	internal void validateTypeMarks()
	{
		if (!this.isUnowned()) return;

		var actualTypeDef = this.getTypeDefine();
		if (actualTypeDef == null || actualTypeDef is GenericDefine) return;

		actualTypeDef = actualTypeDef.getTypeDefine() ?? actualTypeDef;
		if (this.hasPointerMarks() ||
			(actualTypeDef.keyToken.kind != Token.Kind.ObjectKeyword && actualTypeDef.keyToken.kind != Token.Kind.EntityKeyword))
		{
			throw new Compiler.Error($"Weak `!` binding is only valid on `object` and `entity` types: {this.token.toError()}");
		}
	}

	private void validateGenericArity()
	{
		var actualTypeDef = this.getTypeDefine();
		if (actualTypeDef == null || actualTypeDef is GenericDefine) return;

		if (actualTypeDef.isGeneric())
		{
			var expectedCount = actualTypeDef.genericDefines!.Length;
			var actualCount = (this.genericArgs != null) ? this.genericArgs.Length : 0;
			if (actualCount != expectedCount)
			{
				throw new Compiler.Error($"Expected {expectedCount} generic argument(s) for `{actualTypeDef.nameToken.toText()}`, got {actualCount}: {this.token.toError()}");
			}
		}
		else if (this.genericArgs != null && this.genericArgs.Length > 0)
		{
			throw new Compiler.Error($"Type `{actualTypeDef.nameToken.toText()}` is not generic: {this.token.toError()}");
		}
	}

	public bool hasConcreteGenericArgs()
	{
		if (this.genericArgs == null || this.genericArgs.Length == 0) return false;

		foreach (var arg in this.genericArgs)
		{
			if (arg.typeName == null) return false;
			if (arg.typeName.getTypeDefine() is GenericDefine) return false;
			if (arg.typeName.genericArgs != null && !arg.typeName.hasConcreteGenericArgs()) return false;
		}

		return true;
	}

	public TypeName substituteGenerics(TypeName? contextTypeName)
	{
		if (contextTypeName == null || contextTypeName.genericArgs == null) return this;

		if (this.define is GenericDefine genDef)
		{
			TypeName? argTypeName = null;
			if (contextTypeName.usedGenerics != null && genDef.index < contextTypeName.usedGenerics.typeNames.Length)
			{
				argTypeName = contextTypeName.usedGenerics.typeNames[genDef.index];
			}
			else if (genDef.index < contextTypeName.genericArgs.Length)
			{
				argTypeName = contextTypeName.genericArgs[genDef.index].typeName;
			}

			if (argTypeName != null)
			{
				if (this.typeMarks == null) return argTypeName;

				var combinedMarks = combineTypeMarks(argTypeName.typeMarks, this.typeMarks);
				var combinedTypeName = new TypeName(argTypeName.token, argTypeName.genericArgs, combinedMarks)
				{
					define = argTypeName.define,
					typeDefine = argTypeName.typeDefine,
					usedGenerics = argTypeName.usedGenerics
				};
				combinedTypeName.validateTypeMarks();
				return combinedTypeName;
			}

			return this;
		}

		if (this.genericArgs != null)
		{
			// Fast-path: when substituting a type's own self TypeName (e.g. `init` returning `Box<T>`)
			// with a concrete context TypeName of the same type (`Box<Int>`) and no extra marks, reuse `contextTypeName` directly!
			if (this.typeMarks == null &&
				contextTypeName.typeMarks == null &&
				this.getTypeDefine() == contextTypeName.getTypeDefine() &&
				this.genericArgs.Length == contextTypeName.genericArgs.Length)
			{
				var isDirectIdentityMap = true;
				for (int i = 0; i < this.genericArgs.Length; ++i)
				{
					if (this.genericArgs[i].typeName?.define is not GenericDefine gd || gd.index != i)
					{
						isDirectIdentityMap = false;
						break;
					}
				}
				if (isDirectIdentityMap) return contextTypeName;
			}

			var changed = false;
			var newArgs = new Generic[this.genericArgs.Length];

			for (int i = 0; i < this.genericArgs.Length; ++i)
			{
				var origArgName = this.genericArgs[i].typeName;
				var subArgName = origArgName?.substituteGenerics(contextTypeName);
				if (subArgName != null && subArgName != origArgName)
				{
					changed = true;
					newArgs[i] = new Generic(subArgName) { typeName = subArgName };
				}
				else
				{
					newArgs[i] = this.genericArgs[i];
				}
			}

			if (changed)
			{
				var substituted = new TypeName(this.token, newArgs, this.typeMarks)
				{
					define = this.define,
					typeDefine = this.typeDefine
				};

				var actualTypeDef = substituted.getTypeDefine();
				if (actualTypeDef != null && substituted.hasConcreteGenericArgs())
				{
					actualTypeDef.findOrAddGenerics(substituted);
				}

				return substituted;
			}
		}

		return this;
	}

	internal static TypeMarks? combineTypeMarks(TypeMarks? innerMarks, TypeMarks? outerMarks)
	{
		if (innerMarks == null) return outerMarks;
		if (outerMarks == null) return innerMarks;

		var optionToken = outerMarks.optionToken ?? innerMarks.optionToken;
		var marks = innerMarks.marks;

		if (outerMarks.marks != null)
		{
			if (marks == null)
			{
				marks = outerMarks.marks;
			}
			else
			{
				foreach (var m in outerMarks.marks)
				{
					marks = marks.Add(m);
				}
			}
		}

		return new TypeMarks(optionToken, marks);
	}

	public override TypeName? getTypeName()
	{
		return this; // Return this TypeName directly.
	}

	public override bool isTypeName()
	{
		return true;
	}

	public override bool hasMemoryAddress()
	{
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

	public bool hasQuestionMark()
	{
		return (this.typeMarks != null && this.typeMarks.optionToken?.kind == Token.Kind.QuestionMark);
	}

	public bool hasPointerMarks()
	{
		return (this.typeMarks != null && this.typeMarks.marks != null && this.typeMarks.marks.Length > 0);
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