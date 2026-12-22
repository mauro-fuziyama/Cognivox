using Cognivox.Adapters.Realtime;
using Cognivox.Domain.Entities;

namespace Cognivox.Tests;

public class RealtimeProtocolTests
{
    [Fact]
    public void Voz_e_prompt_da_operacao_valem_sobre_os_padroes_da_configuracao()
    {
        var opcoes = new RealtimeOptions { Voice = "marin", TranscriptionPrompt = "padrão" };

        var daOperacao = RealtimeProtocol.SessionUpdate(opcoes, Configuracao("shimmer", "da operação"));
        var padrao = RealtimeProtocol.SessionUpdate(opcoes, Configuracao(null, null));

        Assert.Equal("shimmer", (string?)daOperacao["session"]!["audio"]!["output"]!["voice"]);
        Assert.Equal("da operação", (string?)daOperacao["session"]!["audio"]!["input"]!["transcription"]!["prompt"]);
        Assert.Equal("marin", (string?)padrao["session"]!["audio"]!["output"]!["voice"]);
        Assert.Equal("padrão", (string?)padrao["session"]!["audio"]!["input"]!["transcription"]!["prompt"]);
    }

    private static ConversationSettings Configuracao(string? voz, string? prompt) =>
        new("instruções", [], voz, prompt);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Resposta_automatica_muda_so_o_create_response_da_deteccao_de_fala(bool ligada)
    {
        var atualizacao = RealtimeProtocol.TurnDetectionUpdate(ligada);

        Assert.Equal("session.update", (string?)atualizacao["type"]);
        var deteccao = atualizacao["session"]!["audio"]!["input"]!["turn_detection"]!;
        Assert.Equal("server_vad", (string?)deteccao["type"]);
        Assert.Equal(ligada, (bool?)deteccao["create_response"]);
        Assert.True((bool?)deteccao["interrupt_response"]);
    }
}
