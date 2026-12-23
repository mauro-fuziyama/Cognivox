using Cognivox.Domain.Entities;
using Cognivox.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Cognivox.Application.Operacoes.Uteis;

/// <summary>
/// Coleta, pela voz, um número que o cliente dita em pedaços, como o CPF. Monta os dígitos a partir da
/// transcrição, segura a resposta automática do modelo durante o ditado e manda o modelo falar quando
/// o número fica completo, não confere ou o cliente se cala. A operação só repassa os eventos da conversa.
/// </summary>
public sealed class ColetaDeNumero(TipoDeNumero tipoInicial, TimeSpan esperaPeloCliente, ILogger logger)
{
    private static readonly string[] NomesDosDigitos =
        ["zero", "um", "dois", "três", "quatro", "cinco", "seis", "sete", "oito", "nove"];

    private readonly DitadoDeDigitos _ditado = new(esperaPeloCliente, logger);
    private TipoDeNumero _tipo = tipoInicial;
    private MontadorDeDigitos _montador = new(tipoInicial);

    // O modelo pode pedir a consulta antes de a transcrição da última fala chegar.
    private bool _transcricaoPendente;
    private bool _consultaEsperaTranscricao;

    /// <summary>Transcrição da fala mais recente do cliente, se já chegou.</summary>
    public string? UltimaFala { get; private set; }

    public TipoDeNumero Tipo => _tipo;

    /// <summary>O número completo e válido, ou null.</summary>
    public string? Numero => _montador.Numero;

    /// <summary>Descarta o que foi ouvido e desliga a resposta automática até o número ficar completo.</summary>
    public async Task IniciarAsync(TipoDeNumero tipo, IAtendimento atendimento, CancellationToken cancellationToken)
    {
        _tipo = tipo;
        _montador = new MontadorDeDigitos(tipo);
        await _ditado.IniciarAsync(atendimento, cancellationToken);
    }

    public Task AoReceberEventoAsync(
        EventoAtendimento evento, IAtendimento atendimento, CancellationToken cancellationToken) =>
        evento switch
        {
            // Uma fala nova começou: a transcrição anterior não vale para o que vier agora.
            ClienteComecouAFalar => Executar(AoClienteComecarAFalar),
            // Uma transcrição que falhou não chega: a consulta não pode esperar por ela.
            ErroDoModelo => Executar(() => AoFalharATranscricao(atendimento)),
            FalaDoCliente fala => AoOuvirClienteAsync(fala.Texto, atendimento, cancellationToken),
            // O modelo terminou de falar: se o cliente não responder, ele pergunta se continua na linha.
            RespostaEncerrada => Executar(() => AguardarCliente(atendimento)),
            AtendimentoEncerrado => Executar(_ditado.CancelarEspera),
            _ => Task.CompletedTask
        };

    /// <returns>Texto para o modelo quando o número ainda não pode ser usado.</returns>
    public string AguardarOuNumeroIncompleto()
    {
        if (!_transcricaoPendente)
            return NumeroIncompleto();

        _consultaEsperaTranscricao = true;
        return "A última fala do cliente ainda está sendo processada. Diga só \"um momento\" e aguarde: "
            + $"o sistema vai informar {ArtigoMinusculo()} {_tipo.Nome} ou o que falta. Não diga quantos dígitos foram ouvidos.";
    }

    private static Task Executar(Action acao)
    {
        acao();
        return Task.CompletedTask;
    }

    private void AoClienteComecarAFalar()
    {
        UltimaFala = null;
        _transcricaoPendente = true;
        _ditado.ClienteComecouAFalar();
    }

    private void AoFalharATranscricao(IAtendimento atendimento)
    {
        UltimaFala = null;
        _transcricaoPendente = false;
        AguardarCliente(atendimento, clienteTerminou: true);
    }

    private void AguardarCliente(IAtendimento atendimento, bool clienteTerminou = false) =>
        _ditado.AguardarCliente(atendimento, SilencioNoDitado, clienteTerminou);

    private async Task AoOuvirClienteAsync(string fala, IAtendimento atendimento, CancellationToken cancellationToken)
    {
        UltimaFala = fala;
        _transcricaoPendente = false;
        var situacao = _montador.Acrescentar(fala);
        var consultaEsperava = _consultaEsperaTranscricao;
        _consultaEsperaTranscricao = false;

        // Com o número completo o modelo volta a responder sozinho, para tratar o "sim" do cliente.
        if (situacao == SituacaoDigitos.Completo)
            await _ditado.EncerrarAsync(atendimento, cancellationToken);
        else
            AguardarCliente(atendimento, clienteTerminou: true);

        await (consultaEsperava && situacao is SituacaoDigitos.Inalterado or SituacaoDigitos.Incompleto
            ? atendimento.FalarAsync(NumeroIncompleto(), cancellationToken)
            : OrientarAsync(situacao, atendimento, cancellationToken));
    }

    private Task OrientarAsync(
        SituacaoDigitos situacao, IAtendimento atendimento, CancellationToken cancellationToken) => situacao switch
    {
        SituacaoDigitos.Completo => atendimento.FalarAsync(
            $"{_tipo.ArtigoDefinido} {_tipo.Nome} está {_tipo.Completo}: {PorExtenso(_montador.Numero!)}. "
            + "Leia exatamente esses dígitos e pergunte se estão certos.",
            cancellationToken),
        SituacaoDigitos.NaoConfere => atendimento.FalarAsync(
            $"Os dígitos ouvidos não formam {_tipo.ArtigoIndefinido} {_tipo.Nome} {_tipo.Valido}. "
            + $"Peça para o cliente repetir {ArtigoMinusculo()} {_tipo.Nome} inteir{(_tipo.Feminino ? "a" : "o")}, devagar. Não cite dígitos.",
            cancellationToken),
        _ => Task.CompletedTask
    };

    private string NumeroIncompleto() =>
        $"{_tipo.ArtigoDefinido} {_tipo.Nome} ainda não está {_tipo.Completo}: {_montador.DigitosRecebidos} dígitos ouvidos até agora. "
        + "Peça para o cliente continuar de onde parou. Não cite dígitos.";

    private string SilencioNoDitado() =>
        $"O cliente ficou em silêncio e já foram ouvidos {_montador.DigitosRecebidos} dígitos {_tipo.PreposicaoComArtigo} {_tipo.Nome}. "
        + "Pergunte se ele continua na linha e peça para seguir de onde parou. Não cite dígitos.";

    private string ArtigoMinusculo() => _tipo.ArtigoDefinido.ToLowerInvariant();

    private static string PorExtenso(string digitos) =>
        string.Join(", ", digitos.Select(digito => NomesDosDigitos[digito - '0']));
}
