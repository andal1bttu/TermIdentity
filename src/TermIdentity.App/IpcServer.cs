using System;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using TermIdentity.Core;

namespace TermIdentity.App;

/// <summary>Named pipe (Unix socket on Mac). One JSON line in, one JSON line out, per connection.</summary>
public sealed class IpcServer(IdentityManager manager)
{
    readonly CancellationTokenSource _cts = new();

    public void Start() => Task.Run(Loop);
    public void Stop() => _cts.Cancel();

    async Task Loop()
    {
        while (!_cts.IsCancellationRequested)
        {
            try
            {
                var pipe = new NamedPipeServerStream(Paths.PipeName, PipeDirection.InOut,
                    NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
                await pipe.WaitForConnectionAsync(_cts.Token);
                _ = Task.Run(() => Serve(pipe));
            }
            catch (OperationCanceledException) { return; }
            catch (Exception ex) { Log.Write("pipe: " + ex.Message); await Task.Delay(500); }
        }
    }

    async Task Serve(NamedPipeServerStream pipe)
    {
        await using var _ = pipe;
        try
        {
            using var r = new StreamReader(pipe, Encoding.UTF8, leaveOpen: true);
            await using var w = new StreamWriter(pipe, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };
            var line = await r.ReadLineAsync();
            if (line == null) return;
            Response res;
            try
            {
                var req = JsonSerializer.Deserialize<Request>(line, Json.Opts) ?? new Request();
                res = await Dispatcher.UIThread.InvokeAsync(() => manager.Handle(req));
            }
            catch (Exception ex) { res = Response.Fail(ex.Message); Log.Write("request: " + ex); }
            await w.WriteLineAsync(JsonSerializer.Serialize(res, Json.Opts));
        }
        catch (IOException) { /* client hung up */ }
    }
}
