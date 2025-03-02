namespace Ez;

public class Package : Module
{
	public string path;
	//public Module module;

	public Package(Token nameToken, string path/*, Module module*/) : base(null, null, null, null, null, nameToken, null, null)
	{
		this.path = path;
		//this.module = module;
	}
}
