using System.Text.Json;
using System.Threading.Channels;
using Cognivox.Domain.Entities;
using Cognivox.Domain.Errors;
using Cognivox.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Cognivox.Application.Operacoes;

/// <summary>
/// Chama a operação fora do fluxo de áudio, um acontecimento por vez e em ordem.
/// Uma operação lenta atrasa as próprias decisões, mas não a voz. Continua ativo depois do fim da
/// chamada, por tempo limitado, para entregar os eventos pendentes e o encerramento.
/// </summary>
public sealed class OperacaoDispatcher(IOperacao operacao, IAtendimento atendimento, ILogger logger)
{
    private static readonly TimeSpan LimiteParaFinalizar = TimeSpan.FromSeconds(10);
    private readonly CancellationTokenSource _interrupcao = new();
    private readonly Channel<Func<CancellationToken, Task>> _chamadas =
        Channel.CreateUnbounded<Func<CancellationToken, Task>>(new UnboundedChannelOptions { SingleReader = true });
    private Task _execucao = Task.CompletedTask;

    public void Iniciar()
    {
        _execucao = ExecutarAsync(_interrupcao.Token);
        Publicar(new AtendimentoIniciado());
    }

    public async Task FinalizarAsync()
    {
        Publicar(new AtendimentoEncerrado());
        _chamadas.Writer.Complete();
        try
        {
            await _execucao.WaitAsync(LimiteParaFinalizar);
        }
        catch (TimeoutException)
        {
            logger.LogWarning("A operação {Operacao} não terminou no prazo e foi interrompida", operacao.GetType().Name);
            await _interrupcao.CancelAsync();
        }
    }

    public void Publicar(EventoAtendimento evento) =>
        _chamadas.Writer.TryWrite(token => operacao.AoReceberEventoAsync(evento, atendimento, token));

    public async Task<AutorizacaoAcao> AutorizarAsync(AcaoSolicitada acao, CancellationToken cancellationToken)
    {
        var decisao = new TaskCompletionSource<AutorizacaoAcao>(TaskCreationOptions.RunContinuationsAsynchronously);
        _chamadas.Writer.TryWrite(async token => decisao.TrySetResult(await DecidirAsync(acao, token)));
        return await decisao.Task.WaitAsync(cancellationToken);
    }

    /// <summary>Falhas inesperadas vão para o log, e o modelo recebe só um aviso genérico.</summary>
    public async Task<string> ExecutarFerramentaAsync(
        Ferramenta ferramenta, string argumentosJson, CancellationToken cancellationToken)
    {
        var resultado = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        _chamadas.Writer.TryWrite(async token =>
        {
            // Interrompe também quando o cliente desliga, para não atrasar o encerramento.
            using var interrupcao = CancellationTokenSource.CreateLinkedTokenSource(token, cancellationToken);
            await ExecutarAsync(ferramenta, argumentosJson, resultado, interrupcao.Token);
        });
        return await resultado.Task.WaitAsync(cancellationToken);
    }

    private async Task ExecutarAsync(
        Ferramenta ferramenta, string argumentosJson, TaskCompletionSource<string> resultado,
        CancellationToken cancellationToken)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            resultado.TrySetResult(await ferramenta.Executar(argumentosJson, atendimento, cancellationToken));
        }
        catch (Exception) when (cancellationToken.IsCancellationRequested)
        {
            resultado.TrySetCanceled(cancellationToken);
        }
        catch (Exception exception) when (exception is CallControlException or JsonException)
        {
            resultado.TrySetException(exception);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "A ferramenta {Ferramenta} falhou", ferramenta.Nome);
            resultado.TrySetException(new CallControlException("A ferramenta falhou. A informação não está disponível."));
        }
    }

    private async Task ExecutarAsync(CancellationToken cancellationToken)
    {
        await foreach (var chamada in _chamadas.Reader.ReadAllAsync(cancellationToken))
        {
            try
            {
                await chamada(cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "A operação {Operacao} falhou ao tratar um evento", operacao.GetType().Name);
            }
        }
    }

    private async Task<AutorizacaoAcao> DecidirAsync(AcaoSolicitada acao, CancellationToken cancellationToken)
    {
        try
        {
            return await operacao.AutorizarAcaoAsync(acao, atendimento, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(exception, "Ação {Acao} negada: a operação falhou ao decidir", acao.Nome);
            return AutorizacaoAcao.Negar("Não foi possível verificar a autorização.");
        }
    }
}
