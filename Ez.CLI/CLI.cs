namespace Ez.CLI;

using System;
using Ez.Compiler;
//using Ez.Compiler_OLD.Compiler;

static class CLI
{
	static void Main(string[] args)
	{
		// Get command-line arguments for Ez source name.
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

		var argPath = args[0];
		Console.WriteLine($"Name - {argPath}");
		Compiler.compile(argPath);
		Compiler.parse();
		Compiler.print();
	}

	//static void Main(string[] args)
	//{
	//	foreach (var arg in args) Console.WriteLine(arg);

	//	if (args.Length == 0)
	//	{
	//		Console.WriteLine("Ez Compiler CLI - v1.0");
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