using Cognivox.Domain.Errors;
using Cognivox.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Cognivox.Application.Operacoes.Uteis;

/// <summary>
/// Controla o trecho da chamada em que o cliente dita um número, como o CPF ou a carteirinha. Nele o modelo não responde sozinho a cada
/// grupo de dígitos: ele erra ao ouvir e conclui o que não deve. Quem manda o modelo falar é a operação.
/// Se o cliente fica em silêncio pelo tempo configurado, o modelo é mandado perguntar se ele continua ali.
/// </summary>
public sealed class DitadoDeDigitos(TimeSpan esperaPeloCliente, ILogger logger)
{
    private CancellationTokenSource? _espera;
    private bool _clienteFalando;

    public bool Ativo { get; private set; }

    public async Task IniciarAsync(IAtendimento atendimento, CancellationToken cancellationToken)
    {
        Ativo = true;
        await atendimento.ResponderAutomaticamenteAsync(false, cancellationToken);
    }

    public async Task EncerrarAsync(IAtendimento atendimento, CancellationToken cancellationToken)
    {
        if (!Ativo)
            return;

        Ativo = false;
        _clienteFalando = false;
        CancelarEspera();
        await atendimento.ResponderAutomaticamenteAsync(true, cancellationToken);
    }

    public void ClienteComecouAFalar()
    {
        _clienteFalando = true;
        CancelarEspera();
    }

    /// <summary>O modelo terminou de falar ou a transcrição da fala chegou: começa a contar o silêncio.</summary>
    public void AguardarCliente(IAtendimento atendimento, Func<string> orientacaoDeSilencio, bool clienteTerminou = false)
    {
        if (clienteTerminou)
            _clienteFalando = false;

        CancelarEspera();
        if (!Ativo || _clienteFalando)
            return;

        var espera = new CancellationTokenSource();
        _espera = espera;
        _ = FalarSeClienteCalarAsync(atendimento, orientacaoDeSilencio, espera.Token);
    }

    public void CancelarEspera() => Interlocked.Exchange(ref _espera, null)?.Cancel();

    private async Task FalarSeClienteCalarAsync(
        IAtendimento atendimento, Func<string> orientacaoDeSilencio, CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(esperaPeloCliente, cancellationToken);
            await atendimento.FalarAsync(orientacaoDeSilencio(), cancellationToken);
        }
        catch (Exception exception) when (exception is OperationCanceledException or CallControlException)
        {
            // O cliente voltou a falar ou a chamada terminou: não há o que perguntar.
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Falha ao perguntar ao cliente se continua na linha durante o ditado dos dígitos");
        }
    }
}
