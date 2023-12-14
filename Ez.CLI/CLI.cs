using EzCompiler = Ez.Compiler.Compiler;

namespace Ez.Terminal
{
	static class CLI
	{
		static void Main(string[] args)
		{
			foreach (var arg in args) Console.WriteLine(arg);

			if (args.Length == 0)
			{
				Console.WriteLine("Ez Compiler CLI - v1.0");
				Console.WriteLine("");
				Console.WriteLine("Usage Example:");
				Console.WriteLine(" $ Ez <Module> <Arguments>");
				Console.WriteLine("");
				Console.WriteLine("Available Arguments:");
				Console.WriteLine(" -Run			Run after compile");
				Console.WriteLine(" -Debug		Compile for debugging");
				Console.WriteLine(" -Publish		Compile for release");
				Console.WriteLine(" -Optimize	Optimize build (default on publish)");
				Console.WriteLine("");
				return;
			}

			var mainModulePath = args[0];
			Console.WriteLine($"Compile: {mainModulePath}");

			EzCompiler.parseMainModule(mainModulePath);
			//EzCompiler.PrintMainModule();
			EzCompiler.printAllModules();
		}
	}
}
