using System.Text;
using System.Text.RegularExpressions;

namespace Cognivox.Application.Operacoes.Uteis;

/// <summary>Extrai os dígitos de uma fala transcrita, em algarismos ou por extenso.</summary>
public static partial class DigitosFalados
{
    private const string Ligacao = "e";

    private static readonly Dictionary<string, int> ValorPorPalavra = new()
    {
        ["zero"] = 0, ["um"] = 1, ["dois"] = 2, ["duas"] = 2, ["três"] = 3, ["tres"] = 3, ["quatro"] = 4,
        ["cinco"] = 5, ["seis"] = 6, ["meia"] = 6, ["sete"] = 7, ["oito"] = 8, ["nove"] = 9,
        ["dez"] = 10, ["onze"] = 11, ["doze"] = 12, ["treze"] = 13, ["quatorze"] = 14, ["catorze"] = 14,
        ["quinze"] = 15, ["dezesseis"] = 16, ["dezessete"] = 17, ["dezoito"] = 18, ["dezenove"] = 19,
        ["vinte"] = 20, ["trinta"] = 30, ["quarenta"] = 40, ["cinquenta"] = 50, ["sessenta"] = 60,
        ["setenta"] = 70, ["oitenta"] = 80, ["noventa"] = 90, ["cem"] = 100, ["cento"] = 100,
        ["duzentos"] = 200, ["trezentos"] = 300, ["quatrocentos"] = 400, ["quinhentos"] = 500,
        ["seiscentos"] = 600, ["setecentos"] = 700, ["oitocentos"] = 800, ["novecentos"] = 900
    };

    /// <returns>Vazio quando a fala é uma frase comum que só cita um número, como "um momento".</returns>
    public static string Extrair(string fala)
    {
        var digitos = new StringBuilder();
        var outrasPalavras = 0;
        int? numeroAberto = null;
        var temLigacao = false;

        foreach (var palavra in Palavras().Matches(fala.ToLowerInvariant()).Select(trecho => trecho.Value))
        {
            if (palavra == Ligacao)
            {
                temLigacao = true;
                continue;
            }

            var valor = ValorPorPalavra.TryGetValue(palavra, out var encontrado) ? encontrado : (int?)null;
            if (temLigacao && Completa(numeroAberto, valor))
            {
                numeroAberto += valor;
            }
            else
            {
                digitos.Append(numeroAberto);
                numeroAberto = valor;
                outrasPalavras += AcrescentarAlgarismos(palavra, valor, digitos);
            }

            temLigacao = false;
        }

        digitos.Append(numeroAberto);
        return digitos.Length > outrasPalavras ? digitos.ToString() : "";
    }

    /// <summary>Em "cinquenta e sete" o 7 completa o 50. Em "cinco e sete" são dois números.</summary>
    private static bool Completa(int? numeroAberto, int? valor)
    {
        var completaCentena = numeroAberto >= 100 && numeroAberto % 100 == 0 && valor is > 0 and < 100;
        var completaDezena = numeroAberto >= 20 && numeroAberto % 10 == 0 && valor is > 0 and < 10;
        return completaCentena || completaDezena;
    }

    /// <returns>1 quando a palavra não é número.</returns>
    private static int AcrescentarAlgarismos(string palavra, int? valor, StringBuilder digitos)
    {
        if (valor is not null || palavra == "cpf")
            return 0;

        if (!char.IsAsciiDigit(palavra[0]))
            return 1;

        digitos.Append(palavra);
        return 0;
    }

    [GeneratedRegex("[0-9]+|[a-zà-ÿ]+")]
    private static partial Regex Palavras();
}
