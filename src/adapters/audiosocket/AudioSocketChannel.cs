using System.Runtime.CompilerServices;
using Cognivox.Domain.Interfaces;

namespace Cognivox.Adapters.AudioSocket;

public sealed class AudioSocketChannel(Guid sessionId, Stream stream) : IAudioChannel
{
    private static readonly TimeSpan EndTimeout = TimeSpan.FromSeconds(1);

    public Guid SessionId { get; } = sessionId;

    /// <summary>Lê o UUID que o Asterisk envia no primeiro quadro da conexão.</summary>
    public static async Task<AudioSocketChannel?> AcceptAsync(Stream stream, CancellationToken cancellationToken)
    {
        var firstFrame = await AudioSocketFrame.ReadAsync(stream, cancellationToken);
        return firstFrame is { Type: AudioSocketFrameType.Uuid, Payload.Length: 16 }
            ? new AudioSocketChannel(new Guid(firstFrame.Payload, bigEndian: true), stream)
            : null;
    }

    public async IAsyncEnumerable<byte[]> ReadAudioAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        while (await AudioSocketFrame.ReadAsync(stream, cancellationToken) is { } frame)
        {
            if (frame.Type is AudioSocketFrameType.Terminate or AudioSocketFrameType.Error)
                yield break;

            if (frame.Type == AudioSocketFrameType.Pcm8Khz)
                yield return MuLawCodec.Encode(frame.Payload);
        }
    }

    public async Task WriteAudioAsync(ReadOnlyMemory<byte> muLawFrame, CancellationToken cancellationToken)
    {
        var pcmBytes = muLawFrame.Length * sizeof(short);
        var packet = new byte[AudioSocketFrame.HeaderBytes + pcmBytes];
        AudioSocketFrame.WriteHeader(packet, AudioSocketFrameType.Pcm8Khz, pcmBytes);
        MuLawCodec.Decode(muLawFrame.Span, packet.AsSpan(AudioSocketFrame.HeaderBytes));
        await stream.WriteAsync(packet, cancellationToken);
    }

    public async Task EndAsync()
    {
        var packet = new byte[AudioSocketFrame.HeaderBytes];
        AudioSocketFrame.WriteHeader(packet, AudioSocketFrameType.Terminate, payloadLength: 0);
        try
        {
            using var writeDeadline = new CancellationTokenSource(EndTimeout);
            await stream.WriteAsync(packet, writeDeadline.Token);
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException or OperationCanceledException)
        {
            // O Asterisk já fechou a conexão.
        }
    }
}
