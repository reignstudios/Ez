namespace Ez;

public class Package : Module
{
	public string path;
	internal System.Collections.Generic.HashSet<string> rootNames = new(); // The top-level module names its root folder can give.

	public Package(Token keyToken, Token nameToken, string path) : base(null, null, null, null, keyToken, null, nameToken, null)
	{
		this.path = path;
	}
}
