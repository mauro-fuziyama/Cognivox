using Cognivox.Domain.Entities;
using Cognivox.Domain.Interfaces;

namespace Cognivox.Application.Operacoes;

/// <summary>
/// Usada quando o número discado não está associado a nenhuma operação. Não reage a eventos
/// e autoriza todas as ações do modelo.
/// </summary>
public sealed class OperacaoPadrao(ICallControl callControl) : IOperacao
{
    public const string Nome = "Padrao";

    public string Instrucoes =>
        "Você é um atendente telefônico. Fale em português do Brasil, com frases curtas.";

    public IReadOnlyCollection<string> Filas => callControl.QueueNames;

    public Task AoReceberEventoAsync(
        EventoAtendimento evento, IAtendimento atendimento, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task<AutorizacaoAcao> AutorizarAcaoAsync(
        AcaoSolicitada acao, IAtendimento atendimento, CancellationToken cancellationToken) =>
        Task.FromResult(AutorizacaoAcao.Permitir());
}
