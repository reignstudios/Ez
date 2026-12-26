namespace Ez;

using System.Collections.Generic;

// `$Name` in the source: a value looked up in `[Defs]` of a configuration file.
internal static class Defs
{
	internal struct Value
	{
		public string text;
		public string where; // The section and file the value was read from, for an error.
	}

	// The value of `name` for the source of `module`: from the configuration files of the module, and when none of
	// them gives it, from the profile of the target.
	internal static Value find(Module? module, string name, string whereUsed)
	{
		var looked = new List<string>();
		string? text = null;
		var where = "";

		if (module != null && module.configFiles != null)
		{
			foreach (var config in module.configFiles)
			{
				looked.Add($"'{config.where}'");
				var found = config.getValue("Defs", name);
				if (found == null) continue;
				if (text != null)
					throw new Compiler.Error($"`{name}` is given in `[Defs]` of two configuration files of `{module.textPath()}`: {where} and '{config.where}'.");
				text = found;
				where = $"'{config.where}'";
			}
		}

		if (text == null)
		{
			text = Target.def(name);
			where = $"the target profile '{Target.profileFile}'";
			looked.Add(where);
		}

		if (text == null)
			throw new Compiler.Error($"`${name}` has no value for the target {Target.name}: looked in `[Defs]`, and its sections for options, of {string.Join(", ", looked)} {whereUsed}");

		return new Value { text = text.Trim(), where = where };
	}

	// True for one literal, or one name that may be a path: `8`, `-8`, `"text"`, `true`, `Int8`, `Ez.Math.Vec3D`.
	internal static bool isOneValue(List<Token> tokens)
	{
		if (tokens.Count == 0) return false;

		if (tokens.Count == 1 && isLiteral(tokens[0].kind)) return true;
		if (tokens.Count == 2 && tokens[0].kind == Token.Kind.MinusOperator && isNumber(tokens[1].kind)) return true;

		// `Name`, or `Name.Name.name`: words with one `.` between each two.
		if (tokens.Count % 2 == 0) return false;
		for (var i = 0; i < tokens.Count; ++i)
		{
			var kind = tokens[i].kind;
			if (i % 2 == 1)
			{
				if (kind != Token.Kind.DotOperator) return false;
			}
			else if (kind != Token.Kind.UpperCaseWord && kind != Token.Kind.LowerCaseWord) return false;
		}
		return true;
	}

	private static bool isNumber(Token.Kind kind)
	{
		switch (kind)
		{
			case Token.Kind.Int8: case Token.Kind.UInt8: case Token.Kind.Int16: case Token.Kind.UInt16:
			case Token.Kind.Int32: case Token.Kind.UInt32: case Token.Kind.Int64: case Token.Kind.UInt64:
			case Token.Kind.Num32: case Token.Kind.Num64:
				return true;
			default:
				return false;
		}
	}

	private static bool isLiteral(Token.Kind kind)
	{
		if (isNumber(kind)) return true;
		switch (kind)
		{
			case Token.Kind.TrueLiteral: case Token.Kind.FalseLiteral:
			case Token.Kind.CharLiteral: case Token.Kind.TextLiteral: case Token.Kind.RawTextLiteral:
				return true;
			default:
				return false;
		}
	}
}
