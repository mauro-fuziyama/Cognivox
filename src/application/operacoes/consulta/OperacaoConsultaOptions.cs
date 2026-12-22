namespace Cognivox.Application.Operacoes.Consulta;

public sealed class OperacaoConsultaOptions
{
    public const string SectionName = "Operacoes:Consulta";

    /// <summary>
    /// Durante o ditado do CPF ou da carteirinha, tempo que o modelo espera o cliente começar a falar antes
    /// de perguntar se ele continua na linha. Formato de TimeSpan, como "00:00:10".
    /// </summary>
    public TimeSpan EsperaPeloCliente { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>Voz da operação. Vazio usa <c>OpenAiRealtime:Voice</c>.</summary>
    public string? Voice { get; set; }

    /// <summary>Contexto da ligação para a transcrição. Vazio usa <c>OpenAiRealtime:TranscriptionPrompt</c>.</summary>
    public string? TranscriptionPrompt { get; set; }
}
