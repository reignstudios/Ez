namespace Ez;

internal static class Builder_C_MSVC
{
	internal static string compileOptions(CStandard standard, BuildMode mode)
	{
		var options = "/nologo /TC";
		switch (standard)
		{
			case CStandard.Default:
			case CStandard.C11: options += " /std:c11"; break;
			case CStandard.C17: options += " /std:c17"; break;
			default: throw new Compiler.Error("MSVC supports -C11 and -C17 for Ez builds.");
		}

		switch (mode)
		{
			case BuildMode.O0: options += " /Od"; break;
			case BuildMode.O1: options += " /O1 /GL"; break;
			case BuildMode.O2: options += " /O2 /GL"; break;
			case BuildMode.O3: options += " /O2 /Ob3 /GL"; break; // MSVC has no level above /O2: /Ob3 is its wider inlining.
			case BuildMode.fast: options += " /O2 /Ob3 /GL /fp:fast"; break;
			case BuildMode.debug: options += " /Od /Z7"; break;
		}
		
		return options;
	}

	// The options of the linker. The optimized modes compile with `/GL`, which leaves the code generation
	// to the linker, so that a function of one module is inlined into another: the link then needs `/LTCG`.
	internal static string linkOptions(BuildMode mode)
	{
		switch (mode)
		{
			case BuildMode.O1:
			case BuildMode.O2:
			case BuildMode.O3:
			case BuildMode.fast: return " /LTCG";
			default: return "";
		}
	}
}
