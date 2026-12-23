namespace Cognivox.Application.Operacoes.Uteis;

/// <summary>Número que o cliente dita pelo telefone, com o necessário para montá-lo e falar dele.</summary>
/// <param name="Feminino">Define o artigo e a concordância das frases ditas ao cliente.</param>
/// <param name="EhValido">Confere os dígitos montados. Recebe só dígitos, com o tamanho exato.</param>
public sealed record TipoDeNumero(string Nome, bool Feminino, int TotalDeDigitos, Func<string, bool> EhValido)
{
    public static readonly TipoDeNumero Cpf = new("CPF", false, 11, Domain.Entities.Cpf.EhValido);

    /// <summary>A carteirinha não tem dígito verificador conhecido: só o tamanho vale.</summary>
    public static readonly TipoDeNumero Carteirinha = new("carteirinha", true, 16, digitos => digitos.All(char.IsAsciiDigit));

    public string ArtigoDefinido => Feminino ? "A" : "O";

    public string ArtigoIndefinido => Feminino ? "uma" : "um";

    public string PreposicaoComArtigo => Feminino ? "da" : "do";

    public string Completo => Feminino ? "completa" : "completo";

    public string Valido => Feminino ? "válida" : "válido";
}
