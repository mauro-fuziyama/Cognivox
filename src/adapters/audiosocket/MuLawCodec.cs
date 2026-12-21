using System.Buffers.Binary;

namespace Cognivox.Adapters.AudioSocket;

/// <summary>Converte entre G.711 μ-law e PCM linear 16 bits little-endian, o formato do AudioSocket.</summary>
public static class MuLawCodec
{
    private const int Bias = 0x84;
    private const int MaxMagnitude = 32635;
    private static readonly short[] DecodeTable = BuildDecodeTable();

    public static byte[] Encode(ReadOnlySpan<byte> pcm)
    {
        var muLaw = new byte[pcm.Length / sizeof(short)];
        for (var sampleIndex = 0; sampleIndex < muLaw.Length; sampleIndex++)
            muLaw[sampleIndex] = EncodeSample(BinaryPrimitives.ReadInt16LittleEndian(pcm[(sampleIndex * sizeof(short))..]));

        return muLaw;
    }

    public static void Decode(ReadOnlySpan<byte> muLaw, Span<byte> pcm)
    {
        for (var sampleIndex = 0; sampleIndex < muLaw.Length; sampleIndex++)
            BinaryPrimitives.WriteInt16LittleEndian(pcm[(sampleIndex * sizeof(short))..], DecodeTable[muLaw[sampleIndex]]);
    }

    private static byte EncodeSample(short sample)
    {
        var sign = sample < 0 ? 0x80 : 0;
        var magnitude = Math.Min(Math.Abs((int)sample), MaxMagnitude) + Bias;
        var exponent = int.Log2(magnitude) - 7;
        var mantissa = (magnitude >> (exponent + 3)) & 0x0F;
        return (byte)~(sign | (exponent << 4) | mantissa);
    }

    private static short[] BuildDecodeTable()
    {
        var table = new short[256];
        for (var code = 0; code < table.Length; code++)
            table[code] = DecodeSample((byte)code);

        return table;
    }

    private static short DecodeSample(byte code)
    {
        var bits = ~code & 0xFF;
        var exponent = (bits >> 4) & 0x07;
        var magnitude = ((((bits & 0x0F) << 3) + Bias) << exponent) - Bias;
        return (short)((bits & 0x80) != 0 ? -magnitude : magnitude);
    }
}
