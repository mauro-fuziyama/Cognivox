namespace Cognivox.Domain.Entities;

public static class Cpf
{
    private const int TotalDeDigitos = 11;
    private const int DigitosDaBase = 9;

    /// <summary>Confere o tamanho e os dois dígitos verificadores. Espera somente dígitos.</summary>
    public static bool EhValido(string digitos) =>
        digitos.Length == TotalDeDigitos
        && digitos.All(char.IsAsciiDigit)
        && digitos.Distinct().Count() > 1
        && CalcularVerificador(digitos[..DigitosDaBase]) == digitos[DigitosDaBase] - '0'
        && CalcularVerificador(digitos[..(DigitosDaBase + 1)]) == digitos[DigitosDaBase + 1] - '0';

    private static int CalcularVerificador(string digitos)
    {
        var soma = digitos.Select((digito, posicao) => (digito - '0') * (digitos.Length + 1 - posicao)).Sum();
        return soma * 10 % 11 % 10;
    }
}
