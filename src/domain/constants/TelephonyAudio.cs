namespace Cognivox.Domain.Constants;

/// <summary>Formato de áudio usado dentro da aplicação: G.711 μ-law, 8 kHz, mono.</summary>
public static class TelephonyAudio
{
    public const int SampleRateHz = 8000;
    public const int FrameDurationMs = 20;
    public const int BytesPerMillisecond = SampleRateHz / 1000;
    public const int MuLawFrameBytes = BytesPerMillisecond * FrameDurationMs;
    public const byte MuLawSilence = 0xFF;
}
