using System.Net.WebSockets;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cognivox.Domain.Entities;
using Cognivox.Domain.Interfaces;

namespace Cognivox.Adapters.Realtime;

public sealed class RealtimeSession(WebSocket webSocket) : IVoiceModelSession
{
    private const int ReceiveBufferBytes = 16 * 1024;
    private static readonly TimeSpan CloseTimeout = TimeSpan.FromSeconds(2);

    // O WebSocket aceita só um envio por vez.
    private readonly SemaphoreSlim _sendLock = new(1, 1);

    public async IAsyncEnumerable<VoiceModelEvent> ReadEventsAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var receiveBuffer = new byte[ReceiveBufferBytes];
        using var message = new MemoryStream();

        while (await ReceiveMessageAsync(receiveBuffer, message, cancellationToken))
        {
            if (RealtimeProtocol.Parse(message.GetBuffer().AsSpan(0, (int)message.Length)) is { } modelEvent)
                yield return modelEvent;
        }
    }

    public Task SendAudioAsync(ReadOnlyMemory<byte> muLawAudio, CancellationToken cancellationToken) =>
        SendAsync(RealtimeProtocol.AppendAudio(muLawAudio.Span), cancellationToken);

    public Task TruncateAsync(PlaybackInterruption interruption, CancellationToken cancellationToken) =>
        SendAsync(RealtimeProtocol.Truncate(interruption), cancellationToken);

    public Task SendToolResultAsync(string callId, string resultJson, CancellationToken cancellationToken) =>
        SendAsync(RealtimeProtocol.ToolResult(callId, resultJson), cancellationToken);

    public Task RequestResponseAsync(CancellationToken cancellationToken) =>
        SendAsync(RealtimeProtocol.CreateResponse(), cancellationToken);

    public async Task SendAsync(JsonObject clientEvent, CancellationToken cancellationToken)
    {
        var payload = JsonSerializer.SerializeToUtf8Bytes(clientEvent);
        await _sendLock.WaitAsync(cancellationToken);
        try
        {
            await webSocket.SendAsync(payload, WebSocketMessageType.Text, endOfMessage: true, cancellationToken);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            using var closeDeadline = new CancellationTokenSource(CloseTimeout);
            if (webSocket.State is WebSocketState.Open or WebSocketState.CloseReceived)
                await webSocket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, closeDeadline.Token);
        }
        catch (Exception exception) when (exception is WebSocketException or OperationCanceledException)
        {
            // A conexão já caiu: não há o que fechar.
        }

        webSocket.Dispose();
    }

    /// <summary>Monta uma mensagem completa. Devolve false quando o servidor fecha a conexão.</summary>
    private async Task<bool> ReceiveMessageAsync(
        byte[] receiveBuffer, MemoryStream message, CancellationToken cancellationToken)
    {
        message.SetLength(0);
        while (true)
        {
            var received = await webSocket.ReceiveAsync(receiveBuffer.AsMemory(), cancellationToken);
            if (received.MessageType == WebSocketMessageType.Close)
                return false;

            message.Write(receiveBuffer, 0, received.Count);
            if (received.EndOfMessage)
                return true;
        }
    }
}
