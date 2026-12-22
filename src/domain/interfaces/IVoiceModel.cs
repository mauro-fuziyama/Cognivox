using Cognivox.Domain.Entities;

namespace Cognivox.Domain.Interfaces;

public interface IVoiceModel
{
    Task<IVoiceModelSession> ConnectAsync(ConversationSettings settings, CancellationToken cancellationToken);
}

public interface IVoiceModelSession : IAsyncDisposable
{
    /// <summary>Verdadeiro enquanto houver resposta em andamento ou na espera.</summary>
    bool IsResponding { get; }

    IAsyncEnumerable<VoiceModelEvent> ReadEventsAsync(CancellationToken cancellationToken);

    Task SendAudioAsync(ReadOnlyMemory<byte> muLawAudio, CancellationToken cancellationToken);

    Task TruncateAsync(PlaybackInterruption interruption, CancellationToken cancellationToken);

    Task SendToolResultAsync(string callId, string resultJson, CancellationToken cancellationToken);

    Task UpdateInstructionsAsync(string instructions, CancellationToken cancellationToken);

    Task AddContextAsync(string information, CancellationToken cancellationToken);

    /// <summary>
    /// Liga ou desliga a resposta automática ao fim da fala do cliente. Desligada, o modelo
    /// só fala quando <see cref="RequestResponseAsync"/> for chamado.
    /// </summary>
    Task SetAutomaticResponseAsync(bool enabled, CancellationToken cancellationToken);

    /// <summary>Pede uma resposta, que espera a atual terminar. A orientação vale só para ela.</summary>
    Task RequestResponseAsync(string? guidance, CancellationToken cancellationToken);
}
