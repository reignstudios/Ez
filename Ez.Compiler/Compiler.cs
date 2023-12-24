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

		public static List<Package> packages { get; private set; } = new List<Package>();
		public static List<string> importPaths { get; private set; } = new List<string>();
		public const string ezLibraryDirectory = "C:/Users/witte/Work/ReignStudios/Ez/Ez.Library"; // TODO: Get from configuration.

		public static void parseMainModule(string modulePath)
		{
			var moduleDirectory = Path.GetDirectoryName(modulePath);
			if (string.IsNullOrEmpty(moduleDirectory)) throw new Exception("Failed to get main module director");

			importPaths.Add(moduleDirectory); // Include main module directory first.
			importPaths.Add(ezLibraryDirectory); // Include Ez Libraries second.

			mainModule = new Module(modulePath);
			mainModule.resolveTypeDefinitions();
			mainModule.resolveFuncDefinitions();
			mainModule.resolveVarDefinitions();
			mainModule.resolveExpressions();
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
