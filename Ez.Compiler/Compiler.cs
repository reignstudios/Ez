using System;
using Ez.Compiler.Parsing;
using Ez.Compiler.Syntax;

namespace Ez.Compiler
{
    public class Compiler
    {
        private Module mainModule;

        public void ParseMainModule(string modulePath)
        {
            var parser = new Parser();

			mainModule = new Module(null, modulePath);
            mainModule.Parse(mainModule.code, ref parser);
        }

        public void PrintMainModule()
        {
            if (mainModule == null)
            {
                Console.WriteLine("Failed to print main module: is null");
                return;
            }

			Console.WriteLine("-------------------------------------------------------------------------------------");
            mainModule.Print(0);
			Console.WriteLine("-------------------------------------------------------------------------------------");
			Console.WriteLine($"Main Module - Name: {mainModule.name}");
			Console.WriteLine($"Main Module - Path: {mainModule.path}");
			Console.WriteLine("Main Module - File:");
			Console.WriteLine("```");
			Console.WriteLine(mainModule.code);
			Console.WriteLine("```");
			Console.WriteLine("-------------------------------------------------------------------------------------");
		}
    }
}
