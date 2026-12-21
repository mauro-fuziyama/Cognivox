using Cognivox.Application;
using Cognivox.Domain.Constants;
using Cognivox.Domain.Entities;

namespace Cognivox.Tests;

public class PlaybackBufferTests
{
    private const byte Voice = 0x10;

    private static byte[] VoiceAudio(int milliseconds) =>
        Enumerable.Repeat(Voice, milliseconds * TelephonyAudio.BytesPerMillisecond).ToArray();

    [Fact]
    public void Quadro_incompleto_e_completado_com_silencio()
    {
        var playback = new PlaybackBuffer();
        playback.Enqueue("item", VoiceAudio(5));

        var frame = playback.DequeueFrame();

        Assert.Equal(TelephonyAudio.MuLawFrameBytes, frame.Length);
        Assert.Equal(Voice, frame[39]);
        Assert.Equal(TelephonyAudio.MuLawSilence, frame[40]);
        Assert.True(playback.IsDrained);
    }

    [Fact]
    public void Interrupcao_informa_o_tempo_ouvido_e_ignora_audio_atrasado()
    {
        var playback = new PlaybackBuffer();
        playback.Enqueue("item", VoiceAudio(100));
        playback.DequeueFrame();
        playback.DequeueFrame();

        var interruptions = playback.Interrupt();
        playback.Enqueue("item", VoiceAudio(20));

        Assert.Equal([new PlaybackInterruption("item", 40)], interruptions);
        Assert.True(playback.IsDrained);
    }

    [Fact]
    public void Item_ouvido_por_inteiro_nao_e_truncado()
    {
        var playback = new PlaybackBuffer();
        playback.Enqueue("item", VoiceAudio(20));
        playback.DequeueFrame();

        Assert.Empty(playback.Interrupt());
    }
}
