namespace Ez;

public class Package : Module
{
	public string path;

	public Package(Token keyToken, Token nameToken, string path) : base(null, null, null, null, keyToken, null, nameToken, null, null)
	{
		this.path = path;
	}
}
