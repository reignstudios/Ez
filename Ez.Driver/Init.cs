namespace Ez;

using System;
using System.IO;

// `ez init`: writes an `AGENTS.md` that tells an agent to use `ez guide`.
//
// A file that is already there is never changed: the block is printed, to be added by hand or compared with.
static class Init
{
	// The one definition of the block. `ez guide -check` compares the `AGENTS.md` of the Ez repository with it.
	internal const string block =
		"<!-- ez:begin -->\n" +
		"# Ez guide\n" +
		"\n" +
		"Ez looks up its own rules. Run `ez guide` first, in place of a search of the design files:\n" +
		"\n" +
		"- `ez guide <term> -text` prints the rules of a term: the sections of the specification that hold them, word for word, so no file needs to be read or searched. Above them it names the page that explains the term (`Docs`), each section with its lines (`Spec`) and where the compiler handles it (`Code`). Without `-text` it prints only those references.\n" +
		"- A term is a plain word: `ez guide struct -text`, `ez guide weak -text`, `ez guide autoCast`. Never type a symbol or an `@`, since a shell changes them. `ez guide` alone lists every term beside the symbol it stands for (`weak` is `T!`, `handleFail` is `!?`).\n" +
		"- `Invalid Term` means there is no such term. The `Near` line under it names the closest ones.\n" +
		"- A compiler error may end with a line `GUIDE: ez guide <term>`. Run that command before you change the code: it leads to the rule that was broken.\n" +
		"- `Spec` holds the rule and is final. `Docs` explains it with one example that compiles.\n" +
		"<!-- ez:end -->\n";

	internal static int run(string[] args)
	{
		for (var i = 1; i < args.Length; ++i)
		{
			switch (args[i])
			{
				case "-h":
				case "-help":
					Console.WriteLine();
					Console.WriteLine("  Writes `AGENTS.md` in this folder: how an agent uses `ez guide`.");
					Console.WriteLine("  When the file is already there it is left as it is, and the text to add is printed.");
					Console.WriteLine();
					return 0;
				default:
					throw new Exception($"`{args[i]}` is not an argument of `ez init`.");
			}
		}

		var path = Path.Combine(Directory.GetCurrentDirectory(), "AGENTS.md");
		if (!File.Exists(path))
		{
			File.WriteAllText(path, block);
			Console.WriteLine("Wrote AGENTS.md.");
			return 0;
		}

		if (File.ReadAllText(path).Replace("\r\n", "\n").Contains(block))
		{
			Console.WriteLine("AGENTS.md is already here and holds the current block. Nothing was written.");
			return 0;
		}

		Console.WriteLine("AGENTS.md is already here and was not changed. Add this to it, in place of an older `ez:begin` block if it has one:");
		Console.WriteLine();
		Console.Write(block);
		return 0;
	}
}
