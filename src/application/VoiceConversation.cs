using Cognivox.Application.Operacoes;
using Cognivox.Application.Tools;
using Cognivox.Domain.Entities;
using Cognivox.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Cognivox.Application;

/// <summary>Conduz uma conversa: áudio nos dois sentidos, barge-in, tools e eventos da operação.</summary>
public sealed class VoiceConversation(
    CallSession session,
    IAudioChannel audioChannel,
    IVoiceModelSession modelSession,
    PlaybackBuffer playback,
    OperacaoDispatcher operacaoDispatcher,
    CallToolExecutor toolExecutor,
    CancellationTokenSource callEnd,
    ILogger logger)
{
    private Task _runningTools = Task.CompletedTask;

    public async Task RunAsync()
    {
        operacaoDispatcher.Iniciar();
        try
        {
            await ConverseAsync(callEnd.Token);
        }
        finally
        {
            await callEnd.CancelAsync();
            // Primeiro libera a chamada, para o cliente não esperar a operação terminar.
            await audioChannel.EndAsync();
            await operacaoDispatcher.FinalizarAsync();
        }
    }

    private async Task ConverseAsync(CancellationToken token)
    {
        await modelSession.RequestResponseAsync(guidance: null, token);
        Task[] activities =
        [
            ForwardCallerAudioAsync(token),
            FramePacer.RunAsync(() => audioChannel.WriteAudioAsync(playback.DequeueFrame(), token), token),
            ProcessModelEventsAsync(token)
        ];

        var firstFinished = await Task.WhenAny(activities);
        await callEnd.CancelAsync();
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
                playback.Enqueue(audio.ItemId, audio.MuLawAudio);
                break;
            case CallerSpeechStarted:
                await InterruptPlaybackAsync(cancellationToken);
                operacaoDispatcher.Publicar(new ClienteComecouAFalar());
                break;
            case CallerTranscribed transcription:
                logger.LogDebug("Cliente: {Texto}", transcription.Text);
                operacaoDispatcher.Publicar(new FalaDoCliente(transcription.Text));
                break;
            case ModelTranscribed transcription:
                logger.LogDebug("Modelo: {Texto}", transcription.Text);
                operacaoDispatcher.Publicar(new FalaDoModelo(transcription.Text));
                break;
            case ModelResponseFinished response:
                FinishResponse(response, cancellationToken);
                break;
            case ModelErrorReported error:
                ReportModelError(error.Message);
                break;
        }
    }

    private void FinishResponse(ModelResponseFinished response, CancellationToken cancellationToken)
    {
        if (response.FailureDetail is { } failureDetail)
            ReportModelError(failureDetail);

        operacaoDispatcher.Publicar(new RespostaEncerrada(response.Situacao));

        // Em segundo plano: a leitura de eventos precisa continuar para o barge-in funcionar.
        if (response.ToolCalls.Count > 0)
            _runningTools = RunToolsAfterAsync(_runningTools, response.ToolCalls, cancellationToken);
    }

    private void ReportModelError(string message)
    {
        logger.LogWarning("Erro do modelo na sessão {SessionId}: {Message}", session.SessionId, message);
        operacaoDispatcher.Publicar(new ErroDoModelo(message));
    }

    private async Task InterruptPlaybackAsync(CancellationToken cancellationToken)
    {
        foreach (var interruption in playback.Interrupt())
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
            var outcome = await toolExecutor.ExecuteAsync(toolCall, cancellationToken);
            logger.LogDebug("Ferramenta {Ferramenta} {Argumentos}: {Resultado}",
                toolCall.Name, toolCall.ArgumentsJson, outcome.Result);
            await modelSession.SendToolResultAsync(toolCall.CallId, outcome.Result, cancellationToken);
            conversationContinues &= outcome.ConversationContinues;
        }

        if (conversationContinues)
            await modelSession.RequestResponseAsync(guidance: null, cancellationToken);
    }
}
