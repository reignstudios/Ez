namespace Ez;

using System;
using System.Collections.Generic;

// ---

public class Package : HasModules
{
	public string name;
	public List<Module> modules { get; set; }

	public Package(string name)
	{
		this.name = name;
		this.modules = new List<Module>();
	}

	public void addNode(Node node)
	{
		if (node is Module module)
		{
			this.modules.Add(module);
		}
		else
		{
			Console.WriteLine("ERROR - Failed to add node to Package: Must be a Module.");
		}
	}
}

// ---

public interface HasModules
{
	public List<Module>? modules { get; } // !

	public void addNode(Node node);
}
