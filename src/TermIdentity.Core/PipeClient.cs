using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace TermIdentity.Core;

public static class PipeClient
{
    public static Response? Send(Request req, int timeoutMs = 1500)
    {
        try
        {
            using var pipe = new NamedPipeClientStream(".", Paths.PipeName, PipeDirection.InOut);
            pipe.Connect(timeoutMs);
            using var w = new StreamWriter(pipe, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };
            using var r = new StreamReader(pipe, Encoding.UTF8, leaveOpen: true);
            w.WriteLine(JsonSerializer.Serialize(req, Json.Opts));
            var line = r.ReadLine();
            return line is null ? null : JsonSerializer.Deserialize<Response>(line, Json.Opts);
        }
        catch (TimeoutException) { return null; }
        catch (IOException) { return null; }
    }
}
