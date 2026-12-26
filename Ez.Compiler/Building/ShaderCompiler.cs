namespace Ez;

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

// Keeps the stages of the program's shader modules as GLSL in the cache, and has `glslangValidator` turn each into SPIR-V.
internal static class ShaderCompiler
{
	// The tool, by name on the PATH, or as the path `EZ_GLSLANG` gives.
	private static string executableName()
	{
		var named = Environment.GetEnvironmentVariable("EZ_GLSLANG");
		return string.IsNullOrWhiteSpace(named) ? "glslangValidator" : named;
	}

	internal static void writeStages(List<Module> shaders, string sourcePath, string outputPath, bool build, bool rebuild)
	{
		if (shaders.Count == 0 && !Directory.Exists(sourcePath)) return;
		Directory.CreateDirectory(sourcePath);
		if (build) Directory.CreateDirectory(outputPath);

		// A stage the program no longer has leaves its text here, written by an earlier build. On a build that text goes,
		// and the compiled file made from it with it. A compiled file that did not come from here is never touched.
		if (build)
		{
			var kept = new HashSet<string>();
			foreach (var shader in shaders)
			{
				foreach (var stage in shader.shaderStages) kept.Add(stage.fileName);
			}
			foreach (var file in Directory.GetFiles(sourcePath))
			{
				var name = Path.GetFileName(file);
				if (kept.Contains(name)) continue;
				File.Delete(file);
				var compiled = Path.Combine(outputPath, name + ".spv");
				if (File.Exists(compiled)) File.Delete(compiled);
				Console.WriteLine($"║ ║ -Removed: {name}");
			}
		}

		foreach (var shader in shaders)
		{
			foreach (var stage in shader.shaderStages)
			{
				// glslangValidator reads the stage from the file's ending.
				var source = Path.Combine(sourcePath, stage.fileName);
				var output = Path.Combine(outputPath, stage.fileName + ".spv");

				// The text is the whole stage, so a stage is compiled again exactly when its text differs.
				var isSame = !rebuild && File.Exists(source) && File.ReadAllText(source) == stage.text;
				if (!isSame) File.WriteAllText(source, stage.text);
				if (!build) continue;
				if (isSame && File.Exists(output))
				{
					Console.WriteLine($"║ ║ -Cached: {stage.fileName}");
					continue;
				}

				Console.WriteLine($"║ ║ -Shader: {stage.fileName}");
				run(stage, source, output);
			}
		}
	}

	private static void run(ShaderStage stage, string source, string output)
	{
		var executable = executableName();
		using var process = new Process
		{
			StartInfo = new ProcessStartInfo
			{
				FileName = executable,
				Arguments = $"-V \"{source}\" -o \"{output}\"",
				UseShellExecute = false,
				RedirectStandardOutput = true,
				RedirectStandardError = true,
				CreateNoWindow = true
			}
		};

		try { process.Start(); }
		catch (System.ComponentModel.Win32Exception)
		{
			throw new Compiler.Error($"The shader `{stage.name()}` needs `{executable}` to be built, and it could not be started. It comes with the Vulkan SDK and with the `glslang` package; put it on the PATH, or its path in `EZ_GLSLANG`.");
		}

		var errors = process.StandardError.ReadToEndAsync();
		var messages = process.StandardOutput.ReadToEnd();
		process.WaitForExit();

		if (process.ExitCode != 0)
		{
			if (File.Exists(output)) File.Delete(output);
			Console.WriteLine(messages);
			Console.WriteLine(errors.Result);
			throw new Compiler.Error($"The GLSL written for the shader `{stage.name()}` was refused, which is a fault of the Ez compiler. The text is in '{source}': {stage.token.toError()}");
		}
	}
}
