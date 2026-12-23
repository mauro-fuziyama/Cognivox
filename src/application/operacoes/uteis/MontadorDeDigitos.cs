namespace Cognivox.Application.Operacoes.Uteis;

public enum SituacaoDigitos { Inalterado, Incompleto, Completo, NaoConfere }

/// <summary>
/// Junta os dígitos que o cliente dita em várias falas. O modelo de voz erra essa junção
/// quando há pausas, por isso ela é feita aqui, a partir da transcrição.
/// </summary>
public sealed class MontadorDeDigitos(TipoDeNumero tipo)
{
    private string _digitos = "";
    private int _digitosSemConferir;

    /// <summary>O número completo e válido, ou null enquanto não houver um.</summary>
    public string? Numero { get; private set; }

    public int DigitosRecebidos => _digitosSemConferir;

    public SituacaoDigitos Acrescentar(string fala)
    {
        var novosDigitos = DigitosFalados.Extrair(fala);
        if (novosDigitos == "")
            return SituacaoDigitos.Inalterado;

        // Dígitos novos indicam correção: o número anterior não vale mais.
        Numero = null;
        _digitos += novosDigitos;
        _digitosSemConferir += novosDigitos.Length;
        if (_digitos.Length < tipo.TotalDeDigitos)
            return SituacaoDigitos.Incompleto;

        // Só os últimos dígitos contam, para o cliente poder recomeçar no meio.
        _digitos = _digitos[^tipo.TotalDeDigitos..];
        if (tipo.EhValido(_digitos))
        {
            Numero = _digitos;
            _digitos = "";
            _digitosSemConferir = 0;
            return SituacaoDigitos.Completo;
        }

        if (_digitosSemConferir < tipo.TotalDeDigitos)
            return SituacaoDigitos.Incompleto;

        _digitosSemConferir = 0;
        return SituacaoDigitos.NaoConfere;
    }
}
