namespace Ez.ISP;

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

// The Ez ISP: a server an editor starts and asks about Ez sources, over standard input and output in the
// Language Server Protocol. It is a thin shell: each question is passed to `ez`, which holds the compiler.
//
// It answers one question, `textDocument/definition`, and on `textDocument/didSave` it checks the program and
// shows its error. Files are read as they are saved: the server keeps no text of its own.
//
//   ez-isp [-ez <path>] [-noSearchFallback] [-noBuildSteps] [-noErrors]
static class Program
{
	internal static string ezPath = "ez";
	internal static int timeout = 30000; // Milliseconds one run of `ez` may take.
	internal static readonly List<string> defineOptions = new(); // Passed on to `ez define`.
	private static bool checkOnSave = true;
	private static string shownIn = ""; // The address of the file that has the error shown now, or "".

	static int Main(string[] args)
	{
		for (var i = 0; i < args.Length; ++i)
		{
			switch (args[i])
			{
				case "-ez":
					if (i + 1 < args.Length) ezPath = args[++i];
					break;
				case "-noSearchFallback": // A name that did not resolve gets no answer by its word.
				case "-noBuildSteps": // `ExecBeforeBuild` of the program's folder is not run first.
					defineOptions.Add(args[i]);
					break;
				case "-noErrors": // A saved file is not checked.
					checkOnSave = false;
					break;
				default:
					Console.Error.WriteLine($"ez-isp: no such option: {args[i]}");
					Console.Error.WriteLine("  ez-isp [-ez <path>] [-noSearchFallback] [-noBuildSteps] [-noErrors]");
					return 1;
			}
		}

		Protocol.log($"ez-isp started. ez = '{ezPath}'" + (defineOptions.Count == 0 ? "" : ", options: " + string.Join(" ", defineOptions)));
		var asked = false; // The editor has sent `shutdown`.
		while (true)
		{
			JsonDocument? message;
			try { message = Protocol.read(); }
			catch (Exception error)
			{
				Protocol.log($"A message could not be read: {error.Message}");
				return 1;
			}
			if (message == null) return asked ? 0 : 1;

			using (message)
			{
				var root = message.RootElement;
				var method = "";
				if (root.TryGetProperty("method", out var methodValue)) method = methodValue.GetString() ?? "";
				var isRequest = root.TryGetProperty("id", out var id);
				if (method.Length == 0) continue; // An answer to a request: this server sends none.

				try
				{
					switch (method)
					{
						case "initialize": initialize(id); break;
						case "textDocument/definition": definition(id, root); break;
						case "textDocument/didSave": if (checkOnSave) saved(root); break;
						case "shutdown":
							asked = true;
							Protocol.send(writer => { Protocol.writeId(writer, id); writer.WriteNull("result"); });
							break;
						case "exit": return asked ? 0 : 1;
						default:
							// A notification this server has no use for is dropped; a request gets an answer.
							if (isRequest) Protocol.sendError(id, -32601, $"Method not found: {method}");
							break;
					}
				}
				catch (Exception error)
				{
					Protocol.log($"{method} failed: {error.Message}");
					if (isRequest) Protocol.sendError(id, -32603, error.Message);
				}
			}
		}
	}

	// What this server can do: definitions. It asks for no text of open files, since it reads what is saved.
	private static void initialize(JsonElement id)
	{
		Protocol.send(writer =>
		{
			Protocol.writeId(writer, id);
			writer.WriteStartObject("result");
			writer.WriteStartObject("capabilities");
			// No text of an open file is wanted, only the word that one was saved.
			writer.WriteStartObject("textDocumentSync");
			writer.WriteBoolean("openClose", false);
			writer.WriteNumber("change", 0);
			writer.WriteBoolean("save", checkOnSave);
			writer.WriteEndObject();
			writer.WriteBoolean("definitionProvider", true);
			writer.WriteEndObject();
			writer.WriteStartObject("serverInfo");
			writer.WriteString("name", "ez-isp");
			writer.WriteEndObject();
			writer.WriteEndObject();
		});
	}

	// A file was saved: its program is checked, and the error is shown where it is, which may be another file.
	// The error shown before is taken away.
	private static void saved(JsonElement root)
	{
		var uri = root.GetProperty("params").GetProperty("textDocument").GetProperty("uri").GetString() ?? "";
		var file = new Uri(uri);
		if (!file.IsFile) return;
		var problems = Definition.check(pathOf(file));

		var address = "";
		if (problems.Count != 0) address = new Uri(problems[0].path).AbsoluteUri;
		if (shownIn.Length != 0 && shownIn != address) publish(shownIn, new List<Definition.Problem>());
		if (address.Length != 0) publish(address, problems);
		shownIn = address;
	}

	private static void publish(string address, List<Definition.Problem> problems)
	{
		Protocol.send(writer =>
		{
			writer.WriteString("method", "textDocument/publishDiagnostics");
			writer.WriteStartObject("params");
			writer.WriteString("uri", address);
			writer.WriteStartArray("diagnostics");
			foreach (var problem in problems)
			{
				writer.WriteStartObject();
				writer.WriteStartObject("range");
				writer.WriteStartObject("start");
				writer.WriteNumber("line", problem.line - 1);
				writer.WriteNumber("character", problem.column - 1);
				writer.WriteEndObject();
				writer.WriteStartObject("end");
				writer.WriteNumber("line", problem.line - 1);
				writer.WriteNumber("character", problem.column - 1 + problem.length);
				writer.WriteEndObject();
				writer.WriteEndObject();
				writer.WriteNumber("severity", 1);
				writer.WriteString("source", "ez");
				writer.WriteString("message", problem.message);
				writer.WriteEndObject();
			}
			writer.WriteEndArray();
			writer.WriteEndObject();
		});
	}

	// The path of a `file:` address. An editor may write the `:` of a drive as `%3A`, which leaves `/d:/folder`.
	private static string pathOf(Uri file)
	{
		var path = Uri.UnescapeDataString(file.AbsolutePath);
		if (path.Length >= 3 && path[0] == '/' && char.IsLetter(path[1]) && path[2] == ':') path = path.Substring(1);
		if (file.Host.Length != 0) path = "//" + file.Host + path; // A file of another machine.
		return Path.GetFullPath(path);
	}

	private static void definition(JsonElement id, JsonElement root)
	{
		var parameters = root.GetProperty("params");
		var uri = parameters.GetProperty("textDocument").GetProperty("uri").GetString() ?? "";
		var position = parameters.GetProperty("position");
		var line = position.GetProperty("line").GetInt32();
		var character = position.GetProperty("character").GetInt32();

		// The protocol counts lines and characters from 0, `ez` from 1.
		var places = new List<Definition.Place>();
		var file = new Uri(uri);
		if (file.IsFile) places = Definition.find(pathOf(file), line + 1, character + 1);

		Protocol.send(writer =>
		{
			Protocol.writeId(writer, id);
			writer.WriteStartArray("result");
			foreach (var place in places)
			{
				writer.WriteStartObject();
				writer.WriteString("uri", new Uri(place.path).AbsoluteUri);
				writer.WriteStartObject("range");
				writer.WriteStartObject("start");
				writer.WriteNumber("line", place.line - 1);
				writer.WriteNumber("character", place.column - 1);
				writer.WriteEndObject();
				writer.WriteStartObject("end");
				writer.WriteNumber("line", place.line - 1);
				writer.WriteNumber("character", place.column - 1 + place.length);
				writer.WriteEndObject();
				writer.WriteEndObject();
				writer.WriteEndObject();
			}
			writer.WriteEndArray();
		});
	}
}
