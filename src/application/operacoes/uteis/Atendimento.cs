using Cognivox.Domain.Entities;
using Cognivox.Domain.Errors;
using Cognivox.Domain.Interfaces;

namespace Cognivox.Application.Operacoes.Uteis;

public sealed class Atendimento(
    CallSession session,
    IReadOnlyCollection<string> filasPermitidas,
    ICallControl callControl,
    IVoiceModelSession modelSession,
    PlaybackBuffer playback,
    CancellationToken fimDaChamada) : IAtendimento
{
    private static readonly TimeSpan EsperaMaximaDaFala = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan IntervaloDeConsulta = TimeSpan.FromMilliseconds(20);

    public string NumeroDiscado => session.DialedNumber;

    public Task TransferirParaFilaAsync(string fila, CancellationToken cancellationToken)
    {
        if (!filasPermitidas.Contains(fila))
            throw new CallControlException($"Fila não permitida nesta operação: {fila}");

        return AgirAsync(async token =>
        {
            await EsperarFimDaFalaAsync(token);
            await callControl.TransferToQueueAsync(session, fila, token);
        }, cancellationToken);
    }

    public Task EncerrarAsync(CancellationToken cancellationToken) =>
        AgirAsync(async token =>
        {
            await EsperarFimDaFalaAsync(token);
            await callControl.HangupAsync(session, token);
        }, cancellationToken);

    public Task EnviarDtmfAsync(string digitos, CancellationToken cancellationToken) =>
        AgirAsync(token => callControl.SendDtmfAsync(session, digitos, token), cancellationToken);

    public Task MudarInstrucoesAsync(string instrucoes, CancellationToken cancellationToken) =>
        AgirAsync(token => modelSession.UpdateInstructionsAsync(instrucoes, token), cancellationToken);

    public Task IncluirNoContextoAsync(string informacao, CancellationToken cancellationToken) =>
        AgirAsync(token => modelSession.AddContextAsync(informacao, token), cancellationToken);

    public Task ResponderAutomaticamenteAsync(bool ativa, CancellationToken cancellationToken) =>
        AgirAsync(token => modelSession.SetAutomaticResponseAsync(ativa, token), cancellationToken);

    public Task FalarAsync(string orientacao, CancellationToken cancellationToken) =>
        AgirAsync(token => modelSession.RequestResponseAsync(orientacao, token), cancellationToken);

    private async Task AgirAsync(Func<CancellationToken, Task> acao, CancellationToken cancellationToken)
    {
        using var interrupcao = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, fimDaChamada);
        try
        {
            interrupcao.Token.ThrowIfCancellationRequested();
            await acao(interrupcao.Token);
        }
        catch (OperationCanceledException) when (fimDaChamada.IsCancellationRequested)
        {
            throw new CallControlException("A chamada já terminou");
        }
    }

    /// <summary>Deixa a despedida ser gerada e tocada antes de transferir ou encerrar.</summary>
    private async Task EsperarFimDaFalaAsync(CancellationToken cancellationToken)
    {
        var limite = DateTime.UtcNow + EsperaMaximaDaFala;
        while ((modelSession.IsResponding || !playback.IsDrained) && DateTime.UtcNow < limite)
            await Task.Delay(IntervaloDeConsulta, cancellationToken);
    }
}
