namespace Cognivox.Domain.Interfaces;

/// <summary>Mídia de uma chamada, sempre em μ-law 8 kHz.</summary>
public interface IAudioChannel
{
    Guid SessionId { get; }

    IAsyncEnumerable<byte[]> ReadAudioAsync(CancellationToken cancellationToken);

    Task WriteAudioAsync(ReadOnlyMemory<byte> muLawFrame, CancellationToken cancellationToken);

    /// <summary>Devolve a chamada ao dialplan. Não falha se a conexão já caiu.</summary>
    Task EndAsync();
}
