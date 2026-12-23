using System.Globalization;
using System.Text;

namespace Cognivox.Application.Operacoes.Uteis;

/// <summary>
/// Confere, na transcrição, a cidade que o modelo de voz pediu. Ele às vezes troca o nome
/// por outro da lista, como Betim por Ipatinga, enquanto a transcrição acerta.
/// </summary>
public static class CidadeOuvida
{
    /// <param name="ultimaFala">Transcrição da fala mais recente do cliente, se já chegou.</param>
    /// <returns>A cidade a consultar. É a pedida pelo modelo, salvo se a fala citar outra, sem ambiguidade.</returns>
    public static string Escolher(string cidadePedida, string? ultimaFala, IReadOnlyList<string> cidades)
    {
        if (ultimaFala is null)
            return cidadePedida;

        var citadas = CidadesCitadas(ultimaFala, cidades);
        var pedidaFoiCitada = citadas.Any(cidade => Normalizar(cidade) == Normalizar(cidadePedida));
        return citadas.Count == 1 && !pedidaFoiCitada ? citadas[0] : cidadePedida;
    }

    private static List<string> CidadesCitadas(string fala, IReadOnlyList<string> cidades)
    {
        var falaNormalizada = $" {Normalizar(fala)} ";
        var citadas = cidades.Where(cidade => falaNormalizada.Contains($" {Normalizar(cidade)} ")).ToList();

        // "São José do Rio Preto" não deve contar também como uma cidade de nome contido nele.
        return citadas
            .Where(cidade => !citadas.Any(maior => maior != cidade && Normalizar(maior).Contains(Normalizar(cidade))))
            .ToList();
    }

    /// <summary>Minúsculas, sem acentos e com qualquer pontuação trocada por espaço.</summary>
    private static string Normalizar(string texto)
    {
        var semAcentos = texto.Normalize(NormalizationForm.FormD)
            .Where(caractere => CharUnicodeInfo.GetUnicodeCategory(caractere) != UnicodeCategory.NonSpacingMark);
        var palavras = new string(semAcentos.Select(caractere => char.IsLetterOrDigit(caractere) ? char.ToLowerInvariant(caractere) : ' ').ToArray())
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return string.Join(' ', palavras);
    }
}
