using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json.Nodes;

namespace Cognivox.Tests;

/// <summary>Servidor WebSocket de teste no lugar da OpenAI.</summary>
public sealed class FakeRealtimeApi : IDisposable
{
    private readonly HttpListener _listener = new();
    private WebSocket? _webSocket;

    public FakeRealtimeApi()
    {
        var port = FindFreePort();
        _listener.Prefixes.Add($"http://localhost:{port}/");
        _listener.Start();
        Endpoint = $"ws://localhost:{port}/v1/realtime";
    }

    public string Endpoint { get; }

    public async Task AcceptAsync()
    {
        var context = await _listener.GetContextAsync();
        _webSocket = (await context.AcceptWebSocketAsync(null)).WebSocket;
    }

    public Task SendAsync(string json, CancellationToken cancellationToken) =>
        _webSocket!.SendAsync(Encoding.UTF8.GetBytes(json), WebSocketMessageType.Text, true, cancellationToken);

    public async Task<JsonNode> WaitForEventAsync(string eventType, CancellationToken cancellationToken)
    {
        var buffer = new byte[64 * 1024];
        while (true)
        {
            var received = await _webSocket!.ReceiveAsync(buffer, cancellationToken);
            var clientEvent = JsonNode.Parse(buffer.AsSpan(0, received.Count))!;
            if ((string?)clientEvent["type"] == eventType)
                return clientEvent;
        }
    }

    public void Dispose() => _listener.Close();

    private static int FindFreePort()
    {
        using var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        return ((IPEndPoint)probe.LocalEndpoint).Port;
    }
}
