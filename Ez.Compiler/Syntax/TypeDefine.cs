namespace Ez;

using System.Collections.Generic;

public class TypeDefine : KeyDefine
{
	//public TypeName typeName;
	public bool isNumeric;

	public TypeDefine(
		Module? ownModule,
		KeyDefine? ownDefine,
		CodeScope? ownScope,
		Token keyToken,
		Token? meToken,
		Token nameToken,
		List<Token>? genericTokens,
		List<Attribute>? attributes
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		keyToken,
		meToken,
		nameToken,
		genericTokens,
		attributes
	)
	{
		// Create a new TypeName associated with TypeDefine.
		this.typeName = new TypeName(nameToken, null, null, null); // TODO: How to handle generics?
		this.typeName.define = this;
		this.typeName.typeDefine = this;

		if (this.hasAttribute<NumericAttribute>())
		{
			this.isNumeric = true;
		}
	}

	//public override TypeName? getTypeName() { return this.typeName; }
	public override TypeDefine? getTypeDefine() { return this; } // Override NamedDefine's function to get this Type directly!

	public bool isPointerWhenMember()
	{
		switch (this.keyToken.kind)
		{
			case Token.Kind.ObjectKeyword:
			case Token.Kind.EntityKeyword: return true;
		}

		return false;
	}

	public bool isPointerWhenPassed()
	{
		switch (this.keyToken.kind)
		{
			case Token.Kind.AspectKeyword:
			case Token.Kind.ObjectKeyword:
			case Token.Kind.EntityKeyword: return true;
		}

		return false;
	}
}

public class FuncDefine : KeyDefine
{
	public List<Parameter>? parameters;
	public Node? typeNode;

	internal bool isUsedByOtherModules;

	public FuncDefine(
		Module? ownModule,
		KeyDefine? ownDefine,
		CodeScope? ownScope,
		Token keyToken,
		Token? meToken,
		Token nameToken,
		List<Token>? genericTokens,
		List<Parameter>? parameters,
		List<Attribute>? attributes,
		Node? typeNode
	) : base(
		ownModule,
		ownDefine,
		ownScope,
		keyToken,
		meToken,
		nameToken,
		genericTokens,
		attributes
	)
	{
		this.parameters = parameters;
		this.typeNode = typeNode;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context)
	{
		if (this.parameters != null)
		{
			foreach (var param in this.parameters)
			{
				param.resolveStructure(ownModule, ownScope, null);
			}
		}

		if (this.typeNode != null)
		{
			this.typeNode.resolveStructure(ownModule, ownScope, null);

			this.typeName = this.typeNode.getTypeName();
			this.typeDefine = this.typeName!.getTypeDefine();
		}

		base.resolveStructure(ownModule, ownScope, null);
	}

	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller)
	{
		if (this.parameters != null)
		{
			foreach (var param in this.parameters)
			{
				param.resolveStatements(ownModule, ownScope, null, caller);
			}
		}

		this.typeNode?.resolveStatements(ownModule, ownScope, null, caller);

		base.resolveStatements(ownModule, ownScope, null, caller);
	}

	// ---

	public bool hasMatchingMeParameter(TypeDefine typeDef)
	{
		if (this.meToken == null) return false;
		if (this.ownDefine == null) return false;
		if (this.ownDefine is not TypeDefine ownTypeDef) return false;

		if (ownTypeDef.isNumeric && typeDef.isNumeric) return true; // NOTE: Special exception - We ALWAYS match Numeric types (regardless of Int or Num).
		if (ownTypeDef != typeDef) return false;

		return true; // Match!
	}

	public bool hasMatchingParameter(int index, TypeDefine typeDef)
	{
		if (this.parameters == null) return false;
		if (this.parameters.Count != 1) return false;

		var param = this.parameters[index];
		var paramType = param.typeDefine;
		if (paramType == null) return false;

		if (paramType.isNumeric && typeDef.isNumeric) return true; // NOTE: Special exception - We ALWAYS match Numeric types (regardless of Int or Num).
		if (paramType != typeDef) return false;

		return true; // Match!
	}

	public bool hasMatchingMeParameters(TypeDefine typeDefA, TypeDefine typeDefB)
	{
		if (!this.hasMatchingMeParameter(typeDefA)) return false;
		if (!this.hasMatchingParameter(0, typeDefB)) return false;

		return true; // Match!
	}

	public bool hasMatchingParameters(Call call)
	{
		//Console.WriteLine($"> MATCHING: {call.openToken.toError()}");

		if (this.parameters == null && call.arguments != null) return false;
		if (this.parameters != null && call.arguments == null) return false;

		if (this.parameters == null && call.arguments == null) return true; // Match!

		if (this.parameters != null && call.arguments != null)
		{
			if (this.parameters.Count != call.arguments.Count) return false;

			for (int i = 0; i < this.parameters.Count; ++i)
			{
				var param = this.parameters[i];
				var paramTypeDef = param.typeDefine;
				if (paramTypeDef == null)
				{
					//Console.WriteLine($"> MATCH FAIL: PARAM TYPE NULL [{i}]");
					throw new Compiler.Error("Failed to Match parameters: Parameter TypeDefine is null.");
				}

				// NOTE: Special Exception - We ALWAYS match Void parameters to ANY argument.
				if (paramTypeDef == Compiler.literalType_C_Void)
				{
					continue;
				}

				var arg = call.arguments[i];
				var argTypeDef = arg.getTypeDefine();

				var paramTypeName = param.typeName;

				if (argTypeDef == null)
				{
					//Console.WriteLine($"> MATCH FAIL: ARG TYPE NULL [{i}]");
					throw new Compiler.Error("Failed to Match parameters: Argument TypeDefine is null.");
				}

				// NOTE: Special exception - We ALWAYS match Numeric types (regardless of Int or Num).
				if (paramTypeDef.isNumeric && argTypeDef.isNumeric)
				{
					continue;
				}

				var argTypeName = argTypeDef.typeName;

				// NOTE: Special Exception - We Make a special exception for matching Ez Text to C Char*.
				if (paramTypeName!.isTextual() && argTypeName!.isTextual())
				{
					continue;
				}
				//if (paramType == Compiler.literalType_C_Char)
				//{
				//	var paramTypeName = this.parameters[i].typeName;
				//	if (paramTypeName!.typeMarks != null)
				//	{
				//		continue;
				//	}
				//}

				// NOTE: Special Exception - We allow `nil` to be passed to any
				if (paramTypeName!.isNilable() && argTypeName!.isNilable())
				{
					continue;
				}
				//if (paramType.typeName!.optionToken != null || paramType.typeName!.typeMarks != null)
				//{
				//	if (arg is Literal argLit && argLit.token.kind == Token.Kind.NoneLiteral)
				//	{
				//		continue;
				//	}
				//}

				if (argTypeDef != paramTypeDef)
				{
					return false;
				}
			}
		}

		return true; // Match!
	}
}