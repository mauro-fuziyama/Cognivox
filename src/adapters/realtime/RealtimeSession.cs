using System.Net.WebSockets;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cognivox.Domain.Entities;
using Cognivox.Domain.Interfaces;

namespace Cognivox.Adapters.Realtime;

public sealed class RealtimeSession(WebSocket webSocket, string initialInstructions) : IVoiceModelSession
{
    private const int ReceiveBufferBytes = 16 * 1024;
    private static readonly TimeSpan CloseTimeout = TimeSpan.FromSeconds(2);

    // O WebSocket aceita só um envio por vez.
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private readonly ResponseQueue _responses = new();
    private volatile string _instructions = initialInstructions;

    public bool IsResponding => _responses.IsBusy;

    public async IAsyncEnumerable<VoiceModelEvent> ReadEventsAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var receiveBuffer = new byte[ReceiveBufferBytes];
        using var message = new MemoryStream();

        while (await ReceiveMessageAsync(receiveBuffer, message, cancellationToken))
        {
            var serverEvent = JsonNode.Parse(message.GetBuffer().AsSpan(0, (int)message.Length))!;
            await AdvanceResponsesAsync(serverEvent, cancellationToken);
            if (RealtimeProtocol.Parse(serverEvent) is { } modelEvent)
                yield return modelEvent;
        }
    }

    public Task SendAudioAsync(ReadOnlyMemory<byte> muLawAudio, CancellationToken cancellationToken) =>
        SendAsync(RealtimeProtocol.AppendAudio(muLawAudio.Span), cancellationToken);

    public Task TruncateAsync(PlaybackInterruption interruption, CancellationToken cancellationToken) =>
        SendAsync(RealtimeProtocol.Truncate(interruption), cancellationToken);

    public Task SendToolResultAsync(string callId, string resultJson, CancellationToken cancellationToken) =>
        SendAsync(RealtimeProtocol.ToolResult(callId, resultJson), cancellationToken);

    public Task UpdateInstructionsAsync(string instructions, CancellationToken cancellationToken)
    {
        _instructions = instructions;
        return SendAsync(RealtimeProtocol.InstructionsUpdate(instructions), cancellationToken);
    }

    public Task AddContextAsync(string information, CancellationToken cancellationToken) =>
        SendAsync(RealtimeProtocol.SystemMessage(information), cancellationToken);

    public Task SetAutomaticResponseAsync(bool enabled, CancellationToken cancellationToken) =>
        SendAsync(RealtimeProtocol.TurnDetectionUpdate(enabled), cancellationToken);

    public Task RequestResponseAsync(string? guidance, CancellationToken cancellationToken)
    {
        // As instruções de uma resposta substituem as da sessão, por isso vão juntas.
        var instructions = guidance is null ? null : $"{_instructions}\n\nNesta resposta: {guidance}";
        return SendIfAnyAsync(_responses.Request(RealtimeProtocol.CreateResponse(instructions)), cancellationToken);
    }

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

    private Task AdvanceResponsesAsync(JsonNode serverEvent, CancellationToken cancellationToken)
    {
        switch ((string?)serverEvent["type"])
        {
            case "response.created":
                _responses.OnCreated();
                return Task.CompletedTask;
            case "response.done":
                return SendIfAnyAsync(_responses.OnFinished(), cancellationToken);
            case "error":
                var rejectedEventId = (string?)serverEvent["error"]?["event_id"];
                return SendIfAnyAsync(_responses.OnRejected(rejectedEventId), cancellationToken);
            default:
                return Task.CompletedTask;
        }
    }

    private Task SendIfAnyAsync(JsonObject? clientEvent, CancellationToken cancellationToken) =>
        clientEvent is null ? Task.CompletedTask : SendAsync(clientEvent, cancellationToken);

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
