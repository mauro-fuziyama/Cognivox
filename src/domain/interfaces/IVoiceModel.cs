using Cognivox.Domain.Entities;

namespace Cognivox.Domain.Interfaces;

public interface IVoiceModel
{
    Task<IVoiceModelSession> ConnectAsync(IReadOnlyList<ToolDefinition> tools, CancellationToken cancellationToken);
}

public interface IVoiceModelSession : IAsyncDisposable
{
    IAsyncEnumerable<VoiceModelEvent> ReadEventsAsync(CancellationToken cancellationToken);

    Task SendAudioAsync(ReadOnlyMemory<byte> muLawAudio, CancellationToken cancellationToken);

    Task TruncateAsync(PlaybackInterruption interruption, CancellationToken cancellationToken);

    Task SendToolResultAsync(string callId, string resultJson, CancellationToken cancellationToken);

    Task RequestResponseAsync(CancellationToken cancellationToken);
}
