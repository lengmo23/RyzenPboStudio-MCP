using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace RyzenPboStudio.Mcp;

/// <summary>An error reply from the program, or a connection problem reported in the same form.</summary>
public sealed class StudioException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

/// <summary>Client of the program's MCP control pipe (protocol 1, see docs/ai-control.md in the program's repository).
/// Keeps one connection open and reconnects after the program restarts.</summary>
public sealed class StudioClient(string pipeName) : IDisposable
{
    public const int Protocol = 1;
    public const string DefaultPipeName = "RyzenPboStudio.Control";
    private const int ConnectTimeoutMs = 2000;
    private const int MaxRequestBytes = 64 * 1024;   // Includes the terminating newline.
    private static readonly TimeSpan ReplyTimeout = TimeSpan.FromSeconds(120);   // A CO write under load takes many seconds.

    public static readonly string ClientVersion = typeof(StudioClient).Assembly.GetName().Version!.ToString(3);

    private readonly SemaphoreSlim _lock = new(1);
    private NamedPipeClientStream? _pipe;
    private StreamReader? _reader;
    private int _lastId;

    /// <summary>Runs one method and returns its result as JSON text.</summary>
    /// <param name="readOnly">A read-only request is repeated when the connection turns out to be dead; others never are.</param>
    public async Task<string> CallAsync(string method, JsonObject? args, bool readOnly, CancellationToken ct)
    {
        await _lock.WaitAsync(ct);
        try
        {
            // The program may have restarted since the last call. Find out with a harmless request, not with a write.
            if (_pipe != null)
            {
                try
                {
                    if (readOnly) return await RequestAsync(method, args, ct);
                    await RequestAsync("get_log", StudioJson.Args(("limit", 1)), ct);
                }
                catch (IOException) { Close(); }
            }
            if (_pipe == null) await ConnectAsync(ct);
            try { return await RequestAsync(method, args, ct); }
            catch (IOException)
            {
                throw new StudioException("connection_lost", readOnly
                    ? "The program closed the connection."
                    : $"The connection closed before {method} replied. Check get_status and the affected settings or task before retrying.");
            }
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task ConnectAsync(CancellationToken ct)
    {
        var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        try { await pipe.ConnectAsync(ConnectTimeoutMs, ct); }
        catch (Exception e)
        {
            pipe.Dispose();
            throw e switch
            {
                TimeoutException => new StudioException("not_connected",
                    "AMD Ryzen PBO Studio cannot be reached. It must be running and past startup, with MCP control switched on in its Settings."),
                UnauthorizedAccessException => new StudioException("not_connected",
                    "Access to AMD Ryzen PBO Studio was denied. It must run under the same Windows user as this MCP server."),
                _ => e,
            };
        }
        (_pipe, _reader) = (pipe, new StreamReader(pipe, new UTF8Encoding(false)));
        try { await RequestAsync("hello", StudioJson.Args(("protocol", Protocol), ("client", $"ryzen-pbo-studio-mcp {ClientVersion}")), ct); }
        catch (IOException)
        {
            throw new StudioException("not_connected", "The program closed the connection during the handshake.");
        }
        catch (StudioException)
        {
            Close();
            throw;
        }
    }

    /// <summary>Sends one request and waits for its reply. Any failure but an error reply leaves the connection closed.</summary>
    private async Task<string> RequestAsync(string method, JsonObject? args, CancellationToken ct)
    {
        int id = ++_lastId;
        var message = new JsonObject { ["id"] = id, ["method"] = method };
        if (args != null) message["params"] = args.DeepClone();   // A request may be repeated, and a node has only one parent.
        byte[] request = StudioJson.Write(w => message.WriteTo(w));
        if (request.Length >= MaxRequestBytes)
            throw new StudioException("invalid_params", "The complete request exceeds the 64 KiB pipe limit.");

        string line;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(ReplyTimeout);
        try
        {
            await _pipe!.WriteAsync(request.Append((byte)'\n').ToArray(), timeout.Token);
            line = await _reader!.ReadLineAsync(timeout.Token) ?? throw new IOException("The program closed the connection.");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            Close();
            throw new StudioException("timeout", $"No reply within {ReplyTimeout.TotalSeconds:F0} seconds. Check get_status before trying again.");
        }
        catch
        {
            Close();   // A late reply must not be taken for the answer to the next request.
            throw;
        }

        try
        {
            using var doc = JsonDocument.Parse(line);
            var reply = doc.RootElement;
            if (!reply.GetProperty("id").TryGetInt32(out int replyId) || replyId != id) throw new JsonException();
            if (reply.GetProperty("ok").GetBoolean()) return reply.GetProperty("result").GetRawText();
            var error = reply.GetProperty("error");
            throw new StudioException(error.GetProperty("code").GetString() ?? throw new JsonException(),
                error.GetProperty("message").GetString() ?? throw new JsonException());
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            Close();
            throw new StudioException("invalid_reply", $"Invalid or mismatched reply to {method}. Check get_status and the affected settings or task before retrying.");
        }
    }

    private void Close()
    {
        _pipe?.Dispose();
        (_pipe, _reader) = (null, null);
    }

    public void Dispose() => Close();
}
