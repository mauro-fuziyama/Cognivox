namespace Cognivox.Domain.Interfaces;

/// <summary>O que uma operação pode fazer na chamada em andamento.</summary>
public interface IAtendimento
{
    string NumeroDiscado { get; }

    /// <summary>Transfere depois que a fala em andamento termina de tocar.</summary>
    Task TransferirParaFilaAsync(string fila, CancellationToken cancellationToken);

    /// <summary>Encerra depois que a fala em andamento termina de tocar.</summary>
    Task EncerrarAsync(CancellationToken cancellationToken);

    Task EnviarDtmfAsync(string digitos, CancellationToken cancellationToken);

    /// <summary>Substitui as instruções do modelo até o fim da chamada.</summary>
    Task MudarInstrucoesAsync(string instrucoes, CancellationToken cancellationToken);

    /// <summary>Inclui uma informação na conversa sem fazer o modelo falar.</summary>
    Task IncluirNoContextoAsync(string informacao, CancellationToken cancellationToken);

    /// <summary>
    /// Liga ou desliga a resposta automática do modelo ao fim da fala do cliente. Desligada, ele só
    /// fala por <see cref="FalarAsync"/>. Vale até a operação ligar de novo. Começa ligada.
    /// </summary>
    Task ResponderAutomaticamenteAsync(bool ativa, CancellationToken cancellationToken);

    /// <summary>Faz o modelo falar. Se ele já estiver respondendo, espera a resposta terminar.</summary>
    Task FalarAsync(string orientacao, CancellationToken cancellationToken);
}
