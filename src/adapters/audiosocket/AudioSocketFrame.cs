using System.Buffers.Binary;

namespace Cognivox.Adapters.AudioSocket;

public enum AudioSocketFrameType : byte
{
    Terminate = 0x00,
    Uuid = 0x01,
    Dtmf = 0x03,
    Pcm8Khz = 0x10,
    Error = 0xFF
}

/// <summary>Quadro do protocolo: 1 byte de tipo, 2 bytes de tamanho em big-endian e o conteúdo.</summary>
public sealed record AudioSocketFrame(AudioSocketFrameType Type, byte[] Payload)
{
    public const int HeaderBytes = 3;

    public static async Task<AudioSocketFrame?> ReadAsync(Stream stream, CancellationToken cancellationToken)
    {
        var header = new byte[HeaderBytes];
        var headerBytesRead = await stream.ReadAtLeastAsync(
            header, HeaderBytes, throwOnEndOfStream: false, cancellationToken);
        if (headerBytesRead < HeaderBytes)
            return null;

        var payload = new byte[BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(1))];
        await stream.ReadExactlyAsync(payload, cancellationToken);
        return new AudioSocketFrame((AudioSocketFrameType)header[0], payload);
    }

    public static void WriteHeader(Span<byte> destination, AudioSocketFrameType type, int payloadLength)
    {
        destination[0] = (byte)type;
        BinaryPrimitives.WriteUInt16BigEndian(destination[1..], checked((ushort)payloadLength));
    }
}
