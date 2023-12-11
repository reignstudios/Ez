namespace Ez.Console
{
	using Compiler;

	class Ez
	{
		static public Compiler compiler;

		static void Main(string[] args)
		{
			if (args.Length == 0)
			{
				System.Console.WriteLine("Ez Compiler CLI frontend version 1.0");
				System.Console.WriteLine("");
				System.Console.WriteLine("Usage Example:");
				System.Console.WriteLine(" $ Ez <Module> <Arguments>");
				System.Console.WriteLine("");
				System.Console.WriteLine("Available Arguments:");
				System.Console.WriteLine(" -Run			Run after compile");
				System.Console.WriteLine(" -Debug		Compile for debugging");
				System.Console.WriteLine(" -Publish		Compile for release");
				System.Console.WriteLine(" -Optimize	Optimize build (default on publish)");
				System.Console.WriteLine("");
				return;
			}

			var mainModulePath = args[0];
			System.Console.WriteLine($"Compile: {mainModulePath}");
			
			compiler = new Compiler();
			compiler.ParseMainModule(mainModulePath);
			compiler.PrintMainModule();
		}
	}
}
