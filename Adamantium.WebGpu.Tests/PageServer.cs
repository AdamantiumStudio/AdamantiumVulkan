using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;

namespace Adamantium.WebGpu.Tests;

/// <summary>Serves a folder on this machine alone and collects what its page reports.</summary>
internal sealed class PageServer : IDisposable
{
    private static readonly Dictionary<string, string> Types = new()
    {
        [".html"] = "text/html",
        [".js"] = "text/javascript",
        [".wasm"] = "application/wasm",
        [".json"] = "application/json"
    };

    private readonly HttpListener _listener = new();
    private readonly string _folder;
    private readonly TaskCompletionSource _ended = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public PageServer(string folder)
    {
        _folder = Path.GetFullPath(folder);
        Address = $"http://localhost:{FreePort()}/";
        _listener.Prefixes.Add(Address);
        _listener.Start();
        _ = ServeAsync();
    }

    public string Address { get; }

    public ConcurrentDictionary<string, string> Reports { get; } = new();

    public Task Ended => _ended.Task;

    public void Dispose() => _listener.Close();

    private static int FreePort()
    {
        using var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        return ((IPEndPoint)probe.LocalEndpoint).Port;
    }

    private async Task ServeAsync()
    {
        try
        {
            while (true)
            {
                var context = await _listener.GetContextAsync();
                await AnswerAsync(context);
                context.Response.Close();
            }
        }
        catch (Exception) when (!_listener.IsListening)
        {
        }
        catch (Exception error)
        {
            _ended.TrySetException(error);
        }
    }

    private async Task AnswerAsync(HttpListenerContext context)
    {
        const string report = "report/";
        var path = Uri.UnescapeDataString(context.Request.Url!.AbsolutePath.TrimStart('/'));
        if (context.Request.HttpMethod == "POST" && path.StartsWith(report))
        {
            using var reader = new StreamReader(context.Request.InputStream);
            Reports[path[report.Length..]] = await reader.ReadToEndAsync();
            if (path == report + "End") _ended.TrySetResult();
            return;
        }

        var file = Path.GetFullPath(Path.Combine(_folder, path.Length == 0 ? "index.html" : path));
        if (!file.StartsWith(_folder) || !File.Exists(file))
        {
            context.Response.StatusCode = (int)HttpStatusCode.NotFound;
            return;
        }

        if (Types.TryGetValue(Path.GetExtension(file), out var type)) context.Response.ContentType = type;
        await context.Response.OutputStream.WriteAsync(await File.ReadAllBytesAsync(file));
    }
}
