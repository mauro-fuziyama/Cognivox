using System.Text.Json;
using Cognivox.Application.Operacoes;
using Cognivox.Domain.Entities;
using Cognivox.Domain.Errors;
using Cognivox.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Cognivox.Application.Tools;

/// <param name="Result">Resultado devolvido ao modelo.</param>
/// <param name="ConversationContinues">Falso quando a chamada saiu do controle do modelo.</param>
public sealed record ToolOutcome(string Result, bool ConversationContinues);

/// <summary>Executa as ações pedidas pelo modelo, depois que a operação autoriza.</summary>
public sealed class CallToolExecutor(
    OperacaoDispatcher dispatcher, IAtendimento atendimento, IReadOnlyCollection<Ferramenta> ferramentas, ILogger logger)
{
    public async Task<ToolOutcome> ExecuteAsync(ToolCall toolCall, CancellationToken cancellationToken)
    {
        try
        {
            var acao = new AcaoSolicitada(toolCall.Name, toolCall.ArgumentsJson);
            var autorizacao = await dispatcher.AutorizarAsync(acao, cancellationToken);
            return autorizacao.Autorizada
                ? await DispatchAsync(toolCall, cancellationToken)
                : Failure(autorizacao.Motivo ?? "Ação não autorizada.");
        }
        catch (Exception exception) when (exception is CallControlException or JsonException)
        {
            logger.LogWarning(exception, "Falha na tool {Tool}", toolCall.Name);
            return Failure(exception.Message);
        }
    }

    private async Task<ToolOutcome> DispatchAsync(ToolCall toolCall, CancellationToken cancellationToken)
    {
        switch (toolCall.Name)
        {
            case CallToolCatalog.TransferToQueue:
                var queueName = ToolArguments.ReadText(toolCall.ArgumentsJson, CallToolCatalog.QueueArgument);
                await atendimento.TransferirParaFilaAsync(queueName, cancellationToken);
                return Success(conversationContinues: false);

            case CallToolCatalog.Hangup:
                await atendimento.EncerrarAsync(cancellationToken);
                return Success(conversationContinues: false);

            case CallToolCatalog.SendDtmf:
                var digits = ToolArguments.ReadText(toolCall.ArgumentsJson, CallToolCatalog.DigitsArgument);
                await atendimento.EnviarDtmfAsync(digits, cancellationToken);
                return Success(conversationContinues: true);

            default:
                return await ExecuteFerramentaAsync(toolCall, cancellationToken);
        }
    }

    private async Task<ToolOutcome> ExecuteFerramentaAsync(ToolCall toolCall, CancellationToken cancellationToken)
    {
        var ferramenta = ferramentas.FirstOrDefault(candidate => candidate.Nome == toolCall.Name)
            ?? throw new CallControlException($"Ferramenta desconhecida: {toolCall.Name}");

        var result = await dispatcher.ExecutarFerramentaAsync(ferramenta, toolCall.ArgumentsJson, cancellationToken);
        return new ToolOutcome(result, ConversationContinues: true);
    }

    private static ToolOutcome Failure(string reason) =>
        new(JsonSerializer.Serialize(new { sucesso = false, erro = reason }), ConversationContinues: true);

    private static ToolOutcome Success(bool conversationContinues) =>
        new("""{"sucesso":true}""", conversationContinues);
}
