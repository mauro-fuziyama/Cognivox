namespace Cognivox.Adapters.Realtime;

public sealed class RealtimeOptions
{
    public const string SectionName = "OpenAiRealtime";

    public string Endpoint { get; set; } = "wss://api.openai.com/v1/realtime";
    public string ApiKey { get; set; } = "";
    public string Model { get; set; } = "gpt-realtime-2.1";
    public string Voice { get; set; } = "marin";

    /// <summary>O gpt-live-transcribe não serve aqui: ele não aceita a detecção de fala do servidor.</summary>
    public string TranscriptionModel { get; set; } = "gpt-transcribe";
    public string TranscriptionLanguage { get; set; } = "pt";
}
