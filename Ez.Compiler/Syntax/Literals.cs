namespace Ez;

public class Literal : Node
{
	public Token token;

	public Literal(Token token) : base()
	{
		this.token = token;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context) { }
	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller) { }

	public override TypeName? getTypeName()
	{
		return this.getTypeDefine()?.getTypeName();
	}

	public override TypeDefine? getTypeDefine()
	{
		TypeDefine? litType;
		switch (this.token.kind)
		{
			case Token.Kind.NoneLiteral: return Compiler.literalType_C_Void; // return null;

			case Token.Kind.TrueLiteral:
			case Token.Kind.FalseLiteral: litType = Compiler.literalType_Bool; break;

			case Token.Kind.IntLiteral: litType = Compiler.literalType_Int; break;
			case Token.Kind.IntegerLiteral: litType = Compiler.literalType_Integer; break;

			case Token.Kind.NumLiteral: litType = Compiler.literalType_Num; break;
			case Token.Kind.NumberLiteral: litType = Compiler.literalType_Number; break;

			case Token.Kind.CharLiteral: litType = Compiler.literalType_Char; break;
			case Token.Kind.TextLiteral: litType = Compiler.literalType_Text; break;

			default: throw new Compiler.Error($"Failed to get Literal type: {this.token.toError()} - {this.token.kind.ToString()}");
		}

		return litType;
	}

	public override int getPointerDepth(DefineContext context, int depth)
	{
		switch (this.token.kind)
		{
			case Token.Kind.NoneLiteral:
				return depth + 1; // Increment as `nil` is a pointer.

			default:
				var typeDef = this.getTypeDefine();
				if (typeDef == null) return depth;
				return typeDef.isPointer(context) ? depth + 1 : depth;
		}
	}
}
