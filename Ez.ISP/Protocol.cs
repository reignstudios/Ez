namespace Ez.ISP;

using System;
using System.IO;
using System.Text;
using System.Text.Json;

// The wire format of the Language Server Protocol: a `Content-Length` header, an empty line, then that many
// bytes of JSON. And the few JSON shapes this server writes.
static class Protocol
{
	private static readonly Stream input = Console.OpenStandardInput();
	private static readonly Stream output = Console.OpenStandardOutput();

	// The next message, or null when the editor closed the stream.
	internal static JsonDocument? read()
	{
		var length = -1;
		while (true)
		{
			var line = readLine();
			if (line == null) return null;
			if (line.Length == 0) break;
			var at = line.IndexOf(':');
			if (at < 0) continue;
			if (string.Equals(line.Substring(0, at).Trim(), "Content-Length", StringComparison.OrdinalIgnoreCase)) int.TryParse(line.Substring(at + 1).Trim(), out length);
		}
		if (length < 0) return null;

		var bytes = new byte[length];
		var have = 0;
		while (have < length)
		{
			var count = input.Read(bytes, have, length - have);
			if (count <= 0) return null;
			have += count;
		}
		return JsonDocument.Parse(bytes);
	}

	// One header line, without its line end.
	private static string? readLine()
	{
		var text = new StringBuilder();
		while (true)
		{
			var value = input.ReadByte();
			if (value < 0) return null;
			if (value == '\n') break;
			if (value != '\r') text.Append((char)value);
		}
		return text.ToString();
	}

	// Sends the message that `write` writes the members of. `jsonrpc` is written here.
	internal static void send(Action<Utf8JsonWriter> write)
	{
		var buffer = new MemoryStream();
		var writer = new Utf8JsonWriter(buffer);
		writer.WriteStartObject();
		writer.WriteString("jsonrpc", "2.0");
		write(writer);
		writer.WriteEndObject();
		writer.Flush();

		var header = Encoding.ASCII.GetBytes($"Content-Length: {buffer.Length}\r\n\r\n");
		output.Write(header, 0, header.Length);
		output.Write(buffer.GetBuffer(), 0, (int)buffer.Length);
		output.Flush();
	}

	// The `id` of a request, written back as it came: a number or a text.
	internal static void writeId(Utf8JsonWriter writer, JsonElement id)
	{
		writer.WritePropertyName("id");
		id.WriteTo(writer);
	}

	internal static void sendError(JsonElement id, int code, string message)
	{
		send(writer =>
		{
			writeId(writer, id);
			writer.WriteStartObject("error");
			writer.WriteNumber("code", code);
			writer.WriteString("message", message);
			writer.WriteEndObject();
		});
	}

	// What goes to the editor's log: the extension shows standard error in its output channel.
	internal static void log(string text)
	{
		Console.Error.WriteLine(text);
	}
}
