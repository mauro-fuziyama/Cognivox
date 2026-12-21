namespace Cognivox.Adapters.Ami;

public sealed class AmiOptions
{
    public const string SectionName = "Ami";

    public string Host { get; set; } = "127.0.0.1";
    public int Port { get; set; } = 5038;
    public string Username { get; set; } = "";
    public string Secret { get; set; } = "";

    /// <summary>Contexto do dialplan que atende e chama AudioSocket().</summary>
    public string VoiceContext { get; set; } = "cognivox-voz";
    public string VoiceExtension { get; set; } = "s";

    /// <summary>Contexto do dialplan com uma extensão por fila.</summary>
    public string QueueContext { get; set; } = "cognivox-filas";

    /// <summary>Nome da fila visto pelo modelo e extensão correspondente em QueueContext.</summary>
    public Dictionary<string, string> Queues { get; set; } = [];
}
