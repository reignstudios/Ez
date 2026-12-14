namespace Ez;

using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;

internal sealed class CBuildCache : IDisposable
{
	private readonly string path;
	private readonly FileStream buildLock;
	private readonly ConfigFile previous;
	private readonly ConcurrentDictionary<string, string> current = new();
	internal readonly bool rebuild;

	internal CBuildCache(string directory, bool rebuild, bool buildFiles)
	{
		this.path = Path.Combine(directory, "build.ini");
		this.buildLock = File.Open(this.path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
		this.rebuild = rebuild;
		try
		{
			this.previous = new ConfigFile(File.Exists(this.path) ? File.ReadAllLines(this.path) : [], directory);
			// A failed build may already have replaced objects. Do not leave their old commands on disk.
			if (buildFiles) File.Delete(this.path);
		}
		catch
		{
			this.buildLock.Dispose();
			throw;
		}
	}

	internal bool matches(string key, string command) => !this.rebuild && this.previous.getValue("last", key) == command;
	internal void record(string key, string command) => this.current[key] = command;
	internal static string command(string executable, string arguments) =>
		"\"" + (executable + " " + arguments).Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n") + "\"";

	internal void save()
	{
		var temporary = this.path + ".tmp";
		using (var writer = new StreamWriter(temporary))
		{
			writer.WriteLine("[last]");
			foreach (var item in this.current.OrderBy(item => item.Key, StringComparer.Ordinal))
				writer.WriteLine($"{item.Key}={item.Value}");
		}
		File.Move(temporary, this.path, true);
	}

	public void Dispose() => this.buildLock.Dispose();
}
