namespace Ez;

using System;
using System.IO;
//using Ez.Compiler_OLD.Compiler;

static class Program
{
	static void printHelp()
	{
		Console.WriteLine("");
		Console.WriteLine("Ez Compiler - v0.1");
		Console.WriteLine("");
		Console.WriteLine("  Usage:");
		Console.WriteLine("   $ Ez <Backend> <Module> <Arguments>");
		Console.WriteLine("");
		Console.WriteLine("  Backends:");
		Console.WriteLine("   c          Build to C");
		Console.WriteLine("   ez         Build to Ez");
		Console.WriteLine("");
		Console.WriteLine("  Arguments:");
		Console.WriteLine("   -Run       Run after compile.");
		Console.WriteLine("   -Debug     Compile for debug.");
		Console.WriteLine("   -Publish   Compile for release.");
		Console.WriteLine("   -Optimize  Optimize build (default on publish).");
		Console.WriteLine("");
	}

	static void Main(string[] args)
	{
		// Print help if there's no arguments.
		if (args.Length == 0)
		{
			printHelp();
			return;
		}

		// Get backend from first argument.
		int mainModuleIndex = 0;
		//Builder builder;
		if (args.Length > 1)
		{
			switch (args[0])
			{
				case "c":
					//builder = new Builder_C();
					mainModuleIndex++;
					break;

				//case "cc":
				//case "cpp":
				//case "c++":
				//	backend = new Backend_Cpp();
				//	mainModuleIndex++;
				//	break;

				case "ez":
					//builder = new Builder_Ez();
					mainModuleIndex++;
					break;

				default:
					//builder = new Builder_Ez();
					break;
			}
		}
		else
		{
			//builder = new Builder_Ez();
		}

		// Get command-line arguments for Ez source name.
		if (mainModuleIndex >= args.Length)
		{
			Console.WriteLine("ERROR - No main module name specified.");
			printHelp();
			return;
		}

		var workingDir = Directory.GetCurrentDirectory();
		//Console.WriteLine($"Working directory: '{workingDir}'");

		var mainModuleName = args[mainModuleIndex];
		Console.WriteLine($"Main Module Name: '{mainModuleName}'");

		// Compile from current direction with main-module name.
		var compiler = new Compiler(workingDir);
		compiler.compile(mainModuleName);
		compiler.build();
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