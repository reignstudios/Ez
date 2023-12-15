using System;
using System.IO;
using System.Collections.Generic;
using Ez.Compiler.Parsing;
using Ez.Compiler.Syntax;

namespace Ez.Compiler
{
	public static class Compiler
	{
		public static Module mainModule { get; private set; }

		public static List<string> importPaths { get; private set; } = new List<string>();
		public const string librariesDirectory = "C:/Users/witte/Work/ReignStudios/Ez/Ez.Library"; // TODO: Get from configuration.

		public static void parseMainModule(string modulePath)
		{
			var moduleDir = Path.GetDirectoryName(modulePath);
			if (string.IsNullOrEmpty(moduleDir)) throw new Exception("Failed to get main module director");

			importPaths.Add(moduleDir); // Include main module directory first.
			importPaths.Add(librariesDirectory); // Include Ez Libraries second.

			mainModule = new Module(modulePath);
			mainModule.resolve();
		}

		public static void printMainModule()
		{
			if (mainModule == null)
			{
				Console.WriteLine("Failed to print main module: is null");
				return;
			}

			Console.WriteLine("=====================================================================================");
			Console.WriteLine($"Main Module: {mainModule.path}");
			mainModule.print(0);
		}

		public static void printAllModules()
		{
			foreach (var module in Module.all)
			{
				Console.WriteLine("-------------------------------------------------------------------------------------");
				Console.WriteLine($"Module: {module.path}");
				module.print(0);
			}
		}
	}
}
