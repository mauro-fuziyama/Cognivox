using System.Net;
using System.Net.Sockets;
using System.Threading.Channels;
using Cognivox.Adapters.Ami;

namespace Cognivox.Tests;

/// <summary>Servidor AMI de teste: aceita qualquer ação, registra e responde Success.</summary>
public sealed class FakeAsterisk : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly Channel<AmiMessage> _actions = Channel.CreateUnbounded<AmiMessage>();
    private StreamWriter? _writer;

    public FakeAsterisk()
    {
        _listener.Start();
        _ = ServeAsync();
    }

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    public async Task<AmiMessage> WaitForActionAsync(string actionName, CancellationToken cancellationToken)
    {
        await foreach (var action in _actions.Reader.ReadAllAsync(cancellationToken))
        {
            if (action["Action"] == actionName)
                return action;
        }

        throw new InvalidOperationException($"Ação não recebida: {actionName}");
    }

    public Task RaiseEventAsync(string eventText) => _writer!.WriteAsync(eventText.ReplaceLineEndings("\r\n") + "\r\n\r\n");

    public void Dispose() => _listener.Dispose();

    private async Task ServeAsync()
    {
        using var tcpClient = await _listener.AcceptTcpClientAsync();
        using var reader = new StreamReader(tcpClient.GetStream());
        _writer = new StreamWriter(tcpClient.GetStream()) { AutoFlush = true };
        await _writer.WriteAsync("Asterisk Call Manager/9.0.0\r\n");

        while (await AmiMessage.ReadAsync(reader, CancellationToken.None) is { } action)
        {
            await _writer.WriteAsync($"Response: Success\r\nActionID: {action["ActionID"]}\r\n\r\n");
            _actions.Writer.TryWrite(action);
        }
    }
}
