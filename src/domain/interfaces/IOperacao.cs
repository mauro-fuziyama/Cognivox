using Cognivox.Domain.Entities;

namespace Cognivox.Domain.Interfaces;

/// <summary>
/// Regras de um tipo de atendimento. Uma instância é criada por chamada. Seus métodos assíncronos e
/// suas ferramentas são chamados um de cada vez, então ela pode guardar estado sem sincronização.
/// </summary>
public interface IOperacao
{
    /// <summary>Orientações que o modelo segue no início da conversa.</summary>
    string Instrucoes { get; }

    /// <summary>Voz do atendente. Null usa a voz padrão da configuração. Vale desde o início da chamada.</summary>
    string? Voz => null;

    /// <summary>Contexto da ligação para a transcrição da fala do cliente. Null usa o padrão da configuração.</summary>
    string? PromptDeTranscricao => null;

    /// <summary>Filas para as quais esta operação pode transferir. Vazia desativa a transferência.</summary>
    IReadOnlyCollection<string> Filas { get; }

    /// <summary>Ferramentas próprias oferecidas ao modelo, lidas uma vez no início da chamada.</summary>
    IReadOnlyCollection<Ferramenta> Ferramentas { get; }

    /// <summary>Recebe os acontecimentos da conversa, na ordem em que ocorreram.</summary>
    Task AoReceberEventoAsync(
        EventoAtendimento evento, IAtendimento atendimento, CancellationToken cancellationToken);

    /// <summary>Decide se uma ação pedida pelo modelo pode ser executada. Uma falha aqui nega a ação.</summary>
    Task<AutorizacaoAcao> AutorizarAcaoAsync(
        AcaoSolicitada acao, IAtendimento atendimento, CancellationToken cancellationToken);
}
