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
			case BuildMode.O1: options += " /O1"; break;
			case BuildMode.O2:
			case BuildMode.O3: options += " /O2"; break;
			case BuildMode.fast: options += " /O2 /fp:fast"; break;
			case BuildMode.debug: options += " /Od /Z7"; break;
		}
		
		return options;
	}
}
