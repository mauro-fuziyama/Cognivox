using Cognivox.Application.Operacoes.Uteis;
using Cognivox.Application.Operacoes;
using Cognivox.Application.Tools;
using Cognivox.Domain.Entities;
using Cognivox.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Cognivox.Application;

/// <summary>Recebe a mídia de uma chamada, confere a correlação e abre a conversa com o modelo.</summary>
public sealed class VoiceCallHandler(
    ICallSessionRegistry sessionRegistry,
    IVoiceModel voiceModel,
    IOperacaoFactory operacaoFactory,
    ICallControl callControl,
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
            var operacao = operacaoFactory.Criar(session.DialedNumber);
            var ferramentas = operacao.Ferramentas;
            var settings = new ConversationSettings(
                operacao.Instrucoes, CallToolCatalog.Build(operacao.Filas, ferramentas),
                operacao.Voz, operacao.PromptDeTranscricao);
            await using var modelSession = await voiceModel.ConnectAsync(settings, cancellationToken);
            using var callEnd = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            await CreateConversation(session, operacao, ferramentas, audioChannel, modelSession, callEnd).RunAsync();
        }
        finally
        {
            sessionRegistry.Remove(sessionId);
            _logger.LogInformation("Sessão {SessionId} encerrada", sessionId);
        }
    }

    private VoiceConversation CreateConversation(
        CallSession session, IOperacao operacao, IReadOnlyCollection<Ferramenta> ferramentas,
        IAudioChannel audioChannel, IVoiceModelSession modelSession, CancellationTokenSource callEnd)
    {
        var logger = loggerFactory.CreateLogger<VoiceConversation>();
        var playback = new PlaybackBuffer();
        var atendimento = new Atendimento(session, operacao.Filas, callControl, modelSession, playback, callEnd.Token);
        var dispatcher = new OperacaoDispatcher(operacao, atendimento, logger);
        var toolExecutor = new CallToolExecutor(dispatcher, atendimento, ferramentas, logger);
        return new VoiceConversation(
            session, audioChannel, modelSession, playback, dispatcher, toolExecutor, callEnd, logger);
    }
}
