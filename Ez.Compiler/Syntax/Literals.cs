namespace Ez;

public class Literal : Node
{
	public Token token;

	public Literal(Token token) : base()
	{
		this.token = token;
	}

	public override void resolveStructure(Module? ownModule, Scope? ownScope, Node? context) { }
	public override bool isCompileTimeValue() { return true; }
	public override void resolveStatements(Module? ownModule, Scope? ownScope, Node? context, Call? caller) { }

	public override TypeName? getTypeName()
	{
		return this.getTypeDefine()?.getTypeName();
	}

	public override TypeDefine? getTypeDefine()
	{
		switch (this.token.kind)
		{
			case Token.Kind.NoneLiteral: return Compiler.cType_Void;

			case Token.Kind.TrueLiteral:
			case Token.Kind.FalseLiteral: return Compiler.ezType_Bool;

			case Token.Kind.IntLiteral: return Compiler.ezType_Int;
			case Token.Kind.IntegerLiteral: return Compiler.ezType_Integer;

			case Token.Kind.NumLiteral: return Compiler.ezType_Num;
			case Token.Kind.NumberLiteral: return Compiler.ezType_Number;

			case Token.Kind.CharLiteral: return Compiler.ezType_Char;
			case Token.Kind.TextLiteral: return Compiler.ezType_Text;

			default: throw new Compiler.Error($"Failed to get Literal type: {this.token.toError()} - {this.token.kind.ToString()}");
		}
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
