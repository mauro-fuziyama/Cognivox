using System.Net.WebSockets;
using Cognivox.Domain.Entities;
using Cognivox.Domain.Interfaces;
using Microsoft.Extensions.Options;

namespace Cognivox.Adapters.Realtime;

public sealed class RealtimeVoiceModel(IOptions<RealtimeOptions> options) : IVoiceModel
{
    public async Task<IVoiceModelSession> ConnectAsync(
        ConversationSettings settings, CancellationToken cancellationToken)
    {
        var realtimeOptions = options.Value;
        var webSocket = new ClientWebSocket();
        webSocket.Options.SetRequestHeader("Authorization", $"Bearer {realtimeOptions.ApiKey}");
        var session = new RealtimeSession(webSocket, settings.Instructions);
        try
        {
            var endpoint = new Uri($"{realtimeOptions.Endpoint}?model={Uri.EscapeDataString(realtimeOptions.Model)}");
            await webSocket.ConnectAsync(endpoint, cancellationToken);
            await session.SendAsync(RealtimeProtocol.SessionUpdate(realtimeOptions, settings), cancellationToken);
            return session;
        }
        catch
        {
            await session.DisposeAsync();
            throw;
        }
    }
}
