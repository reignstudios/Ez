namespace Ez;

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

// What a build is for: a system, an architecture, a C compiler, and the options the user turned on.
// Each is an option: an UpperCase name that is on or off for the build. A section of a configuration file names
// the options it is for after its own name (`[C.Linux.X64]`), and applies when all of them are on.
public static class Target
{
	private static readonly string[] systems = ["Windows", "Linux", "MacOS"];
	private static readonly string[] architectures = ["X64", "X86", "ARM64", "ARM32", "RV64", "RV32"];
	private static readonly string[] compilers = ["GCC", "Clang", "MSVC"];

	public static string system { get; private set; } = hostSystem();
	public static string architecture { get; private set; } = hostArchitecture();
	private static string compiler = "GCC";

	// The options of the program itself. A name is declared with `Options = ...` in `[Ez]` of a configuration file,
	// and turned on with `-with Name`.
	private static readonly HashSet<string> enabled = new(StringComparer.Ordinal);
	private static readonly HashSet<string> declared = new(StringComparer.Ordinal);

	// Every option a section header named, with the file it is in, to report a name that nothing declares.
	private static readonly List<(string option, string where)> named = new();

	// The profile of the target: `targets/<System>.<Architecture>.ini` in the library package.
	private static ConfigFile? profile;
	private static string profilePath = "";
	private static string returns = "Primitives";

	public static string name => system + "." + architecture;
	public static bool isHost => system == hostSystem() && architecture == hostArchitecture();

	private static string hostSystem()
	{
		if (OperatingSystem.IsWindows()) return "Windows";
		if (OperatingSystem.IsMacOS()) return "MacOS";
		return "Linux";
	}

	private static string hostArchitecture()
	{
		switch (RuntimeInformation.ProcessArchitecture.ToString())
		{
			case "X64": return "X64";
			case "X86": return "X86";
			case "Arm64": return "ARM64";
			case "Arm": return "ARM32";
			case "Armv6": return "ARM32";
			case "RiscV64": return "RV64";
			default: return "X64";
		}
	}

	// `text` is what follows `-target`: a system and an architecture with a `.` between them, in either order.
	public static void set(string text)
	{
		string? newSystem = null;
		string? newArchitecture = null;
		foreach (var part in text.Split('.'))
		{
			if (Array.IndexOf(systems, part) >= 0 && newSystem == null) newSystem = part;
			else if (Array.IndexOf(architectures, part) >= 0 && newArchitecture == null) newArchitecture = part;
			else throw new Exception($"-target `{text}`: `{part}` is not a system ({string.Join(", ", systems)}) or an architecture ({string.Join(", ", architectures)}), or is given twice.");
		}
		if (newSystem == null || newArchitecture == null)
			throw new Exception($"-target `{text}` names a system and an architecture, as in `Linux.X64`.");

		system = newSystem;
		architecture = newArchitecture;
	}

	public static void setCompiler(CCompiler cCompiler)
	{
		switch (cCompiler)
		{
			case CCompiler.Clang: compiler = "Clang"; break;
			case CCompiler.MSVC: compiler = "MSVC"; break;
			default: compiler = "GCC"; break;
		}
	}

	// Reads the profile of the target from the library folder. The target and the C compiler are set before this.
	public static void loadProfile(string libraryDirectory)
	{
		profilePath = System.IO.Path.Combine(libraryDirectory, "targets", name + ".ini");
		if (!System.IO.File.Exists(profilePath))
			throw new Exception($"No profile for the target {name}: '{profilePath}' is missing. Run the probe (Ez.Utils/Probe) on the target and save what it prints there.");

		profile = new ConfigFile(System.IO.File.ReadAllLines(profilePath), System.IO.Path.GetDirectoryName(profilePath)!, profilePath);

		returns = profile.getValue("ABI", "Returns") ?? "Primitives";
		// Compiler development: the rule is a speed choice, so the tests must pass under each of them on any machine.
		var forced = Environment.GetEnvironmentVariable("EZ_RETURNS");
		if (!string.IsNullOrEmpty(forced)) returns = forced;
		if (returns != "Windows64" && returns != "Registers16" && returns != "Primitives")
			throw new Exception($"`Returns = {returns}` in '{profilePath}': the rule is `Windows64`, `Registers16` or `Primitives`.");
	}

	// A size or alignment of the profile, in bytes: `layout("Long", "Size")`.
	internal static int layout(string type, string what)
	{
		if (profile == null) throw new Compiler.Error("No target profile is loaded.");
		var key = type + what;
		var text = profile.getValue("Layout", key);
		if (text == null || !int.TryParse(text, out var value) || value <= 0)
			throw new Compiler.Error($"The target profile '{profilePath}' has no valid `{key}` in `[Layout]`.");
		return value;
	}

	internal static string profileFile => profilePath;

	// The value of `name` in `[Defs]` of the profile, or null: what `$Name` stands for when no module gives it.
	internal static string? def(string name)
	{
		if (profile == null) return null;
		return profile.getValue("Defs", name);
	}

	internal static string executableSuffix()
	{
		if (profile == null) return system == "Windows" ? ".exe" : "";
		return profile.getValue("Build", "ExecutableSuffix") ?? "";
	}

	// True when a `struct` or `union` of `size` bytes is returned by value. Otherwise the caller passes a destination.
	// Either is correct C on every target; this chooses the one that costs no copy.
	internal static bool returnsByValue(int size)
	{
		switch (returns)
		{
			case "Windows64": return size == 1 || size == 2 || size == 4 || size == 8;
			case "Registers16": return size <= 16;
			default: return false;
		}
	}

	// True when a value and its status are returned together by value, as `{ item, status }`.
	internal static bool resultByValue(int size, int alignment)
	{
		switch (returns)
		{
			case "Windows64": return size <= 4;
			case "Registers16":
				// The pair is the value, one byte of status, and the padding up to the alignment of the value.
				var pairSize = size + 1;
				if (alignment > 1) pairSize = (pairSize + alignment - 1) / alignment * alignment;
				return pairSize <= 16;
			default: return false;
		}
	}

	// `-with Name`.
	public static void enable(string option)
	{
		if (!isOptionName(option)) throw new Exception($"-with `{option}`: an option is an UpperCase word.");
		if (isBuiltIn(option)) throw new Exception($"-with `{option}`: `{option}` is set by the target or the C compiler, not with `-with`.");
		enabled.Add(option);
	}

	internal static bool isOn(string option)
	{
		return option == system || option == architecture || option == compiler || enabled.Contains(option);
	}

	internal static bool isBuiltIn(string option)
	{
		return Array.IndexOf(systems, option) >= 0 || Array.IndexOf(architectures, option) >= 0 || Array.IndexOf(compilers, option) >= 0;
	}

	// True for the name of a system or an architecture.
	public static bool isMachineOption(string option)
	{
		return Array.IndexOf(systems, option) >= 0 || Array.IndexOf(architectures, option) >= 0;
	}

	internal static bool isOptionName(string text)
	{
		if (text.Length == 0 || text[0] < 'A' || text[0] > 'Z') return false;
		foreach (var letter in text)
		{
			var isLetter = (letter >= 'A' && letter <= 'Z') || (letter >= 'a' && letter <= 'z');
			if (!isLetter && (letter < '0' || letter > '9') && letter != '_') return false;
		}
		return true;
	}

	// `Options = Name, ...` in `[Ez]` of the file `where`.
	internal static void declare(string option, string where)
	{
		if (!isOptionName(option)) throw new Compiler.Error($"`Options` in '{where}' names `{option}`: an option is an UpperCase word.");
		if (isBuiltIn(option)) throw new Compiler.Error($"`Options` in '{where}' names `{option}`, which is an option of the target or the C compiler already.");
		declared.Add(option);
	}

	// A section header in the file `where` named `option`.
	internal static void note(string option, string where)
	{
		if (isBuiltIn(option)) return;
		named.Add((option, where));
	}

	// Called once everything is loaded: an option that nothing declares is most likely a misspelled one,
	// and a section for it would never apply without a word said.
	internal static void validate()
	{
		foreach (var (option, where) in named)
		{
			if (!declared.Contains(option))
				throw new Compiler.Error($"A section in '{where}' is for the option `{option}`, which is not an option of the target ({string.Join(", ", systems)}; {string.Join(", ", architectures)}), a C compiler ({string.Join(", ", compilers)}) or declared with `Options = {option}` in `[Ez]` of a configuration file.");
		}
		foreach (var option in enabled)
		{
			if (!declared.Contains(option))
				throw new Compiler.Error($"-with `{option}`: no configuration file declares the option. Add `Options = {option}` to `[Ez]` of the entry module's `.ini`.");
		}
	}
}
