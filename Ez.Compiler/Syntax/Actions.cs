namespace Ez;

// ---

public abstract class KeyAction : ScopedNode
{
	public Token keyToken;

	public KeyAction(
		Module? ownModule,
		KeyDefine? ownDefine,
		CodeScope? ownScope,
		Token keyToken
	) : base(
		ownModule,
		ownDefine,
		ownScope
	) {
		this.keyToken = keyToken;
	}
}
