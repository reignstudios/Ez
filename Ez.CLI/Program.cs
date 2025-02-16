namespace Ez;

using System;
//using Ez.Compiler_OLD.Compiler;

static class Program
{
	static void Main(string[] args)
	{
		// Print help if there's no arguments.
		if (args.Length == 0)
		{
			Console.WriteLine("Ez Compiler - v0.1");
			Console.WriteLine("");
			Console.WriteLine("Usage Example:");
			Console.WriteLine(" $ Ez <Module> <Arguments>");
			Console.WriteLine("");
			Console.WriteLine("Available Arguments:");
			Console.WriteLine(" -Run		Run after compile.");
			Console.WriteLine(" -Debug		Compile for debug.");
			Console.WriteLine(" -Publish	Compile for release.");
			Console.WriteLine(" -Optimize	Optimize build (default on publish).");
			Console.WriteLine("");
			return;
		}

		// Get command-line arguments for Ez source name.
		var mainModuleName = args[0];
		Console.WriteLine($"Main Module Name: '{mainModuleName}'");

		// Compile from current direction with main-module name.
		Compiler.compile(mainModuleName);
		Compiler.parse();
		Compiler.resolve();
		Compiler.print(); // TEST
	}

	//static void Main(string[] args)
	//{
	//	foreach (var arg in args) Console.WriteLine(arg);

	//	if (args.Length == 0)
	//	{
	//		Console.WriteLine("Ez Compiler - v0.1");
	//		Console.WriteLine("");
	//		Console.WriteLine("Usage Example:");
	//		Console.WriteLine(" $ Ez <Module> <Arguments>");
	//		Console.WriteLine("");
	//		Console.WriteLine("Available Arguments:");
	//		Console.WriteLine(" -Run			Run after compile");
	//		Console.WriteLine(" -Debug		Compile for debugging");
	//		Console.WriteLine(" -Publish		Compile for release");
	//		Console.WriteLine(" -Optimize	Optimize build (default on publish)");
	//		Console.WriteLine("");
	//		return;
	//	}

	//	var mainModulePath = args[0];
	//	Console.WriteLine($"Compile: {mainModulePath}");

	//	Compiler.parseMainModule(mainModulePath);
	//	//Compiler.PrintMainModule();
	//	Compiler.printAllModules();
	//}
}