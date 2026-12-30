namespace Ez;

using System.Collections.Generic;

// The strict rules: what a module must write out that the compiler would otherwise do for it.
//   Text: no automatic copy of a `Text` (`Strict = Text`, `-strictText`).
//   Copy: no automatic copy of any `@autoCopy` type, `Text` included (`Strict = Copy`, `-strictCopy`).
//   Move: no implied `take` (`Strict = Move`, `-strictMove`).
// A rule is set for a module with `Strict` or `Relax` in `[Ez]` of its `.ini`, and holds for the modules in it
// until one of them says otherwise. A module of the program that nothing sets takes what the driver was given.
public static class Strict
{
	public enum Rule { Text, Copy, Move }
	private const int ruleCount = 3;

	// What the driver was given, for the modules of the program: `-strict`, `-relaxText` and so on, in their order.
	private static readonly bool[] programDefault = new bool[ruleCount];
	// For each module asked: one answer per rule.
	private static readonly Dictionary<Module, bool[]> known = new();

	// Reads one driver argument. False when it is not one of these.
	public static bool tryArgument(string argument)
	{
		bool on;
		string name;
		if (argument.StartsWith("-strict")) { on = true; name = argument.Substring(7); }
		else if (argument.StartsWith("-relax")) { on = false; name = argument.Substring(6); }
		else return false;

		switch (name)
		{
			case "":
				for (int i = 0; i < ruleCount; ++i) programDefault[i] = on;
				break;
			case "Text": programDefault[(int)Rule.Text] = on; break;
			case "Copy":
				programDefault[(int)Rule.Copy] = on;
				programDefault[(int)Rule.Text] = on;
				break;
			case "Move": programDefault[(int)Rule.Move] = on; break;
			default: return false;
		}
		lock (known) known.Clear();
		return true;
	}

	internal static bool isOn(Rule rule, Module? module)
	{
		if (module == null) return false;
		lock (known)
		{
			if (!known.TryGetValue(module, out var answers))
			{
				answers = resolve(module);
				known[module] = answers;
			}
			return answers[(int)rule];
		}
	}

	// An automatic copy of `value` for an owner of the type `target`, written at `where` in `module`.
	// A literal is exempt: its copy does nothing.
	internal static void checkCopy(Node value, TypeName? target, Module? module, Token where)
	{
		var plain = TakeAction.unwrapParentheses(value);
		if (plain is TextLiteral || plain is BinaryOperator { foldedLiteral: not null }) return;

		var define = target?.getTypeDefine();
		define = define?.getTypeDefine() ?? define;
		var isText = define != null && define == Compiler.ezType_Text?.getTypeDefine();
		var rule = isText ? Rule.Text : Rule.Copy;
		if (!isOn(rule, module)) return;

		var type = define == null ? "value" : $"`{define.nameToken.toText()}`";
		throw new Compiler.Error($"This {type} keeps its owner and would be copied for the new one, which the strict rule `{rule}` refuses in the module `{moduleName(module)}` ({setBy(rule, module)}). Write `copy` to make the copy, or hand over an owner so that none is made (an `in` parameter, an `out` local): {where.toError()}" + Compiler.guide("strict"));
	}

	// An implied `take` written at `where` in `module`.
	internal static void checkMove(Module? module, Token where)
	{
		if (where.isGenerated() || where.line < 0) return;
		if (!isOn(Rule.Move, module)) return;
		throw new Compiler.Error($"This value is moved to another owner without `take`, which the strict rule `Move` refuses in the module `{moduleName(module)}` ({setBy(Rule.Move, module)}). Write `take` before it: {where.toError()}" + Compiler.guide("strict"));
	}

	// Where a rule that is on for `module` was set, for a message: the `.ini` that names it, or the driver argument.
	private static string setBy(Rule rule, Module? module)
	{
		for (var at = module; at != null; at = at.ownModule)
		{
			var set = readModule(at);
			if (set == null || set[(int)rule] == null) continue;
			foreach (var config in at.configFiles!)
			{
				if (config.getValue("Ez", "Strict") != null) return $"set by `Strict` in `[Ez]` of '{config.where}'";
			}
		}
		return "set by a `-strict` argument";
	}

	private static bool[] resolve(Module module)
	{
		var answers = new bool[ruleCount];
		var found = new bool[ruleCount];
		for (var at = module; at != null; at = at.ownModule)
		{
			var set = readModule(at);
			if (set == null) continue;
			for (int i = 0; i < ruleCount; ++i)
			{
				if (found[i] || set[i] == null) continue;
				found[i] = true;
				answers[i] = set[i] == true;
			}
		}

		// The driver's arguments are for the program. A package says for itself what it holds its code to.
		var package = module.ownPackage;
		for (var at = module; package == null && at != null; at = at.ownModule) package = at.ownPackage;
		if (package != null && package == Compiler.mainPackage)
		{
			for (int i = 0; i < ruleCount; ++i)
			{
				if (!found[i]) answers[i] = programDefault[i];
			}
		}
		return answers;
	}

	internal static void validate(Module module)
	{
		readModule(module);
	}

	// What the configuration files of one module say about each rule: on, off, or nothing (null).
	private static bool?[]? readModule(Module module)
	{
		if (module.configFiles == null) return null;
		bool?[]? result = null;
		// A rule named by itself comes before one named through `Copy` or `All`, so `Strict = All` with `Relax = Text` is all but `Text`.
		var rank = new int[ruleCount];
		foreach (var config in module.configFiles)
		{
			for (int pass = 0; pass < 2; ++pass)
			{
				var key = pass == 0 ? "Strict" : "Relax";
				var names = config.getValueList("Ez", key);
				if (names == null) continue;
				result ??= new bool?[ruleCount];
				foreach (var name in names)
				{
					switch (name)
					{
						case "Text": set(result, rank, Rule.Text, pass == 0, 3, key, name, config); break;
						case "Move": set(result, rank, Rule.Move, pass == 0, 3, key, name, config); break;
						case "Copy":
							set(result, rank, Rule.Copy, pass == 0, 3, key, name, config);
							set(result, rank, Rule.Text, pass == 0, 2, key, name, config);
							break;
						case "All":
							set(result, rank, Rule.Text, pass == 0, 1, key, name, config);
							set(result, rank, Rule.Copy, pass == 0, 1, key, name, config);
							set(result, rank, Rule.Move, pass == 0, 1, key, name, config);
							break;
						default:
							throw new Compiler.Error($"`{key} = {name}` in `[Ez]` of '{config.where}': a rule is `Text`, `Copy`, `Move` or `All`." + Compiler.guide("strict"));
					}
				}
			}
		}
		return result;
	}

	private static void set(bool?[] result, int[] rank, Rule rule, bool on, int newRank, string key, string name, ConfigFile config)
	{
		int i = (int)rule;
		if (newRank < rank[i]) return;
		if (newRank == rank[i] && result[i] != on)
			throw new Compiler.Error($"`{name}` is named by `Strict` and by `Relax` in `[Ez]` of '{config.where}': a rule is one or the other for a module." + Compiler.guide("strict"));
		rank[i] = newRank;
		result[i] = on;
	}

	// The module a message names.
	internal static string moduleName(Module? module)
	{
		return module == null ? "" : module.shownPath();
	}
}
