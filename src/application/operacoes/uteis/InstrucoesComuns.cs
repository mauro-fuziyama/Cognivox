namespace Cognivox.Application.Operacoes.Uteis;

public static class InstrucoesComuns
{
    // Provisório: sem filas configuradas, o cliente só ouve o aviso e a chamada continua.
    private const string AvisoDeTransferencia =
        " Se o cliente pedir para ser transferido ou para falar com uma pessoa, diga apenas que a ligação está sendo transferida.";

    public static string ComTransferencia(string instrucoes, IReadOnlyCollection<string> filas) =>
        filas.Count > 0 ? instrucoes : instrucoes + AvisoDeTransferencia;
}
