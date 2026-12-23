using Cognivox.Application.Operacoes.Uteis;
using Cognivox.Application.Operacoes;
using Cognivox.Domain.Entities;
using Cognivox.Domain.Interfaces;

namespace Cognivox.Application.Operacoes.Padrao;

/// <summary>
/// Usada quando o número discado não está associado a nenhuma operação. Não reage a eventos,
/// não tem ferramentas próprias e autoriza todas as ações do modelo.
/// </summary>
public sealed class OperacaoPadrao(ICallControl callControl) : IOperacao
{
    public const string Nome = "Padrao";

    private const string InstrucoesGerais =
        "Você é um atendente telefônico. Fale em português do Brasil, com frases curtas.";

    public string Instrucoes => InstrucoesComuns.ComTransferencia(InstrucoesGerais, Filas);

    public IReadOnlyCollection<string> Filas => callControl.QueueNames;

    public IReadOnlyCollection<Ferramenta> Ferramentas => [];

    public Task AoReceberEventoAsync(
        EventoAtendimento evento, IAtendimento atendimento, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task<AutorizacaoAcao> AutorizarAcaoAsync(
        AcaoSolicitada acao, IAtendimento atendimento, CancellationToken cancellationToken) =>
        Task.FromResult(AutorizacaoAcao.Permitir());
}
