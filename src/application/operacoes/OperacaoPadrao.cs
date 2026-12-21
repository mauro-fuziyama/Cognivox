using Cognivox.Domain.Entities;
using Cognivox.Domain.Interfaces;

namespace Cognivox.Application.Operacoes;

/// <summary>
/// Usada quando o número discado não está associado a nenhuma operação. Não reage a eventos,
/// não tem ferramentas próprias e autoriza todas as ações do modelo.
/// </summary>
public sealed class OperacaoPadrao(ICallControl callControl) : IOperacao
{
    public const string Nome = "Padrao";

    private const string InstrucoesGerais =
        "Você é um atendente telefônico. Fale em português do Brasil, com frases curtas.";

    // Provisório: sem filas configuradas, o cliente só ouve o aviso e a chamada continua.
    private const string AvisoDeTransferencia =
        " Se o cliente pedir para ser transferido ou para falar com uma pessoa, diga apenas que a ligação está sendo transferida.";

    public string Instrucoes => Filas.Count > 0 ? InstrucoesGerais : InstrucoesGerais + AvisoDeTransferencia;

    public IReadOnlyCollection<string> Filas => callControl.QueueNames;

    public IReadOnlyCollection<Ferramenta> Ferramentas => [];

    public Task AoReceberEventoAsync(
        EventoAtendimento evento, IAtendimento atendimento, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task<AutorizacaoAcao> AutorizarAcaoAsync(
        AcaoSolicitada acao, IAtendimento atendimento, CancellationToken cancellationToken) =>
        Task.FromResult(AutorizacaoAcao.Permitir());
}
