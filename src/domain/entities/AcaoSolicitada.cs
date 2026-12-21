namespace Cognivox.Domain.Entities;

/// <summary>Ação que o modelo pediu, à espera da autorização da operação.</summary>
public sealed record AcaoSolicitada(string Nome, string ArgumentosJson);

/// <param name="Motivo">Explicação devolvida ao modelo quando a ação é negada.</param>
public sealed record AutorizacaoAcao(bool Autorizada, string? Motivo)
{
    public static AutorizacaoAcao Permitir() => new(true, null);

    public static AutorizacaoAcao Negar(string motivo) => new(false, motivo);
}
