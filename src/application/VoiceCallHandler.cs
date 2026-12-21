using Cognivox.Application.Tools;
using Cognivox.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Cognivox.Application;

/// <summary>Recebe a mídia de uma chamada, confere a correlação e abre a conversa com o modelo.</summary>
public sealed class VoiceCallHandler(
    ICallSessionRegistry sessionRegistry,
    IVoiceModel voiceModel,
    ICallControl callControl,
    CallToolExecutor toolExecutor,
    ILoggerFactory loggerFactory) : ICallHandler
{
    private static readonly TimeSpan CorrelationTimeout = TimeSpan.FromSeconds(3);
    private readonly ILogger _logger = loggerFactory.CreateLogger<VoiceCallHandler>();

    public async Task HandleAsync(IAudioChannel audioChannel, CancellationToken cancellationToken)
    {
        var sessionId = audioChannel.SessionId;
        var session = await sessionRegistry.WaitForAsync(sessionId, CorrelationTimeout, cancellationToken);
        if (session is null)
        {
            _logger.LogWarning("Mídia recusada: UUID {SessionId} não foi visto no AMI", sessionId);
            return;
        }

        _logger.LogInformation("Sessão {SessionId} iniciada: Uniqueid {UniqueId}, Linkedid {LinkedId}",
            sessionId, session.UniqueId, session.LinkedId);
        try
        {
            var tools = CallToolCatalog.Build(callControl.QueueNames);
            await using var modelSession = await voiceModel.ConnectAsync(tools, cancellationToken);
            var conversation = new VoiceConversation(
                session, audioChannel, modelSession, toolExecutor, loggerFactory.CreateLogger<VoiceConversation>());
            await conversation.RunAsync(cancellationToken);
        }
        finally
        {
            sessionRegistry.Remove(sessionId);
            _logger.LogInformation("Sessão {SessionId} encerrada", sessionId);
        }
    }
}
