using System.Text.Json;
using Cognivox.Application.Operacoes;
using Cognivox.Domain.Entities;
using Cognivox.Domain.Errors;
using Cognivox.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Cognivox.Application.Tools;

/// <param name="ResultJson">Resultado devolvido ao modelo.</param>
/// <param name="ConversationContinues">Falso quando a chamada saiu do controle do modelo.</param>
public sealed record ToolOutcome(string ResultJson, bool ConversationContinues);

/// <summary>Executa as ações pedidas pelo modelo, depois que a operação autoriza.</summary>
public sealed class CallToolExecutor(OperacaoDispatcher dispatcher, IAtendimento atendimento, ILogger logger)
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
                var queueName = ReadArgument(toolCall, CallToolCatalog.QueueArgument);
                await atendimento.TransferirParaFilaAsync(queueName, cancellationToken);
                return Success(conversationContinues: false);

            case CallToolCatalog.Hangup:
                await atendimento.EncerrarAsync(cancellationToken);
                return Success(conversationContinues: false);

            case CallToolCatalog.SendDtmf:
                var digits = ReadArgument(toolCall, CallToolCatalog.DigitsArgument);
                await atendimento.EnviarDtmfAsync(digits, cancellationToken);
                return Success(conversationContinues: true);

            default:
                throw new CallControlException($"Tool desconhecida: {toolCall.Name}");
        }
    }

    private static ToolOutcome Failure(string reason) =>
        new(JsonSerializer.Serialize(new { sucesso = false, erro = reason }), ConversationContinues: true);

    private static ToolOutcome Success(bool conversationContinues) =>
        new("""{"sucesso":true}""", conversationContinues);

    private static string ReadArgument(ToolCall toolCall, string argumentName)
    {
        using var arguments = JsonDocument.Parse(toolCall.ArgumentsJson);
        var root = arguments.RootElement;
        var isText = root.ValueKind == JsonValueKind.Object
            && root.TryGetProperty(argumentName, out var argument)
            && argument.ValueKind == JsonValueKind.String;

        return isText
            ? root.GetProperty(argumentName).GetString()!
            : throw new CallControlException($"Argumento ausente ou inválido: {argumentName}");
    }
}
