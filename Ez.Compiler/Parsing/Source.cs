namespace Ez;

using System.IO;

public class Source
{
	public readonly string text;

	public Source(string text)
	{
		this.text = text;
	}
}

public class SourceFile : Source
{
	public readonly string path;
	public readonly string name;
	public readonly System.DateTime lastWriteUtc;

	public readonly SourceScope scope; // !

	public SourceFile(string path, string text, SourceScope scope, System.DateTime lastWriteUtc = default) : base(text)
	{
		this.path = path;
		this.name = Path.GetFileName(path);
		this.lastWriteUtc = lastWriteUtc;
		//this.text = File.ReadAllText(path);
		this.scope = scope;
	}
}
