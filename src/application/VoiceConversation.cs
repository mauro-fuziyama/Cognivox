using Cognivox.Application.Tools;
using Cognivox.Domain.Entities;
using Cognivox.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Cognivox.Application;

/// <summary>Conduz uma conversa: áudio nos dois sentidos, barge-in e tools.</summary>
public sealed class VoiceConversation(
    CallSession session,
    IAudioChannel audioChannel,
    IVoiceModelSession modelSession,
    CallToolExecutor toolExecutor,
    ILogger<VoiceConversation> logger)
{
    private static readonly TimeSpan MaxPlaybackWait = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan PlaybackPollInterval = TimeSpan.FromMilliseconds(20);
    private readonly PlaybackBuffer _playback = new();
    private Task _runningTools = Task.CompletedTask;

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        using var conversationEnd = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var token = conversationEnd.Token;

        await modelSession.RequestResponseAsync(token);
        Task[] activities =
        [
            ForwardCallerAudioAsync(token),
            FramePacer.RunAsync(() => audioChannel.WriteAudioAsync(_playback.DequeueFrame(), token), token),
            ProcessModelEventsAsync(token)
        ];

        var firstFinished = await Task.WhenAny(activities);
        await conversationEnd.CancelAsync();
        await Task.WhenAll([.. activities, _runningTools]).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

        if (firstFinished.Exception is { } failure)
            logger.LogWarning(failure.InnerException, "Conversa {SessionId} terminou com falha", session.SessionId);
    }

    private async Task ForwardCallerAudioAsync(CancellationToken cancellationToken)
    {
        await foreach (var muLawAudio in audioChannel.ReadAudioAsync(cancellationToken))
            await modelSession.SendAudioAsync(muLawAudio, cancellationToken);
    }

    private async Task ProcessModelEventsAsync(CancellationToken cancellationToken)
    {
        await foreach (var modelEvent in modelSession.ReadEventsAsync(cancellationToken))
            await ProcessModelEventAsync(modelEvent, cancellationToken);
    }

    private async Task ProcessModelEventAsync(VoiceModelEvent modelEvent, CancellationToken cancellationToken)
    {
        switch (modelEvent)
        {
            case ModelAudioReceived audio:
                _playback.Enqueue(audio.ItemId, audio.MuLawAudio);
                break;
            case CallerSpeechStarted:
                await InterruptPlaybackAsync(cancellationToken);
                break;
            case ToolCallsRequested request:
                // Em segundo plano: a leitura de eventos precisa continuar para o barge-in funcionar.
                _runningTools = RunToolsAfterAsync(_runningTools, request.ToolCalls, cancellationToken);
                break;
            case ModelErrorReported error:
                logger.LogWarning("Erro do modelo na sessão {SessionId}: {Message}", session.SessionId, error.Message);
                break;
        }
    }

    private async Task InterruptPlaybackAsync(CancellationToken cancellationToken)
    {
        foreach (var interruption in _playback.Interrupt())
            await modelSession.TruncateAsync(interruption, cancellationToken);
    }

    private async Task RunToolsAfterAsync(
        Task previousTools, IReadOnlyList<ToolCall> toolCalls, CancellationToken cancellationToken)
    {
        await previousTools;
        try
        {
            await RunToolsAsync(toolCalls, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Falha ao executar tools da sessão {SessionId}", session.SessionId);
        }
    }

    private async Task RunToolsAsync(IReadOnlyList<ToolCall> toolCalls, CancellationToken cancellationToken)
    {
        var conversationContinues = true;
        foreach (var toolCall in toolCalls)
        {
            var outcome = await toolExecutor.ExecuteAsync(
                toolCall, session, () => WaitForPlaybackAsync(cancellationToken), cancellationToken);
            await modelSession.SendToolResultAsync(toolCall.CallId, outcome.ResultJson, cancellationToken);
            conversationContinues &= outcome.ConversationContinues;
        }

        if (conversationContinues)
            await modelSession.RequestResponseAsync(cancellationToken);
    }

    /// <summary>Deixa a despedida terminar de tocar antes de transferir ou encerrar.</summary>
    private async Task WaitForPlaybackAsync(CancellationToken cancellationToken)
    {
        var deadline = DateTime.UtcNow + MaxPlaybackWait;
        while (!_playback.IsDrained && DateTime.UtcNow < deadline)
            await Task.Delay(PlaybackPollInterval, cancellationToken);
    }
}
