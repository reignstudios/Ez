namespace Ez;

public struct Package
{
	public string path;
	public Module module;

	public Package(string path, Module module)
	{
		this.path = path;
		this.module = module;
	}
}
