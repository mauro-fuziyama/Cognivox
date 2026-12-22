namespace Cognivox.Adapters.Realtime;

public sealed class RealtimeOptions
{
    public const string SectionName = "OpenAiRealtime";

    public string Endpoint { get; set; } = "wss://api.openai.com/v1/realtime";
    public string ApiKey { get; set; } = "";
    public string Model { get; set; } = "";
    /// <summary>Voz padrão, quando a operação não define a sua em <c>Operacoes:&lt;nome&gt;:Voice</c>.</summary>
    public string Voice { get; set; } = "marin";

    /// <summary>O gpt-live-transcribe não serve aqui: ele não aceita a detecção de fala do servidor.</summary>
    public string TranscriptionModel { get; set; } = "gpt-transcribe";
    public string TranscriptionLanguage { get; set; } = "pt";

    /// <summary>
    /// Contexto da gravação para a transcrição, quando a operação não define o seu em
    /// <c>Operacoes:&lt;nome&gt;:TranscriptionPrompt</c>. Vazio não envia nada.
    /// </summary>
    public string TranscriptionPrompt { get; set; } =
        "Ligação telefônica em português do Brasil. O cliente dita números, como o CPF de 11 dígitos, "
        + "falando os dígitos em grupos de três com pequenas pausas. "
        + "Transcreva cada dígito em algarismos, sem omitir nem repetir nenhum.";
}
