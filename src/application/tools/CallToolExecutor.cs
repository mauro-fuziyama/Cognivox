using System.Text.Json;
using Cognivox.Domain.Entities;
using Cognivox.Domain.Errors;
using Cognivox.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Cognivox.Application.Tools;

/// <param name="ResultJson">Resultado devolvido ao modelo.</param>
/// <param name="ConversationContinues">Falso quando a chamada saiu do controle do modelo.</param>
public sealed record ToolOutcome(string ResultJson, bool ConversationContinues);

/// <summary>Traduz as tools do modelo em ações de controle de chamada.</summary>
public sealed class CallToolExecutor(ICallControl callControl, ILogger<CallToolExecutor> logger)
{
    public async Task<ToolOutcome> ExecuteAsync(
        ToolCall toolCall, CallSession session, Func<Task> waitForPlayback, CancellationToken cancellationToken)
    {
        try
        {
            return await DispatchAsync(toolCall, session, waitForPlayback, cancellationToken);
        }
        catch (Exception exception) when (exception is CallControlException or JsonException)
        {
            logger.LogWarning(exception, "Falha na tool {Tool} da sessão {SessionId}", toolCall.Name, session.SessionId);
            return new ToolOutcome(JsonSerializer.Serialize(new { sucesso = false, erro = exception.Message }), true);
        }
    }

    private async Task<ToolOutcome> DispatchAsync(
        ToolCall toolCall, CallSession session, Func<Task> waitForPlayback, CancellationToken cancellationToken)
    {
        switch (toolCall.Name)
        {
            case CallToolCatalog.TransferToQueue:
                var queueName = ReadArgument(toolCall, CallToolCatalog.QueueArgument);
                await waitForPlayback();
                await callControl.TransferToQueueAsync(session, queueName, cancellationToken);
                return Success(conversationContinues: false);

            case CallToolCatalog.Hangup:
                await waitForPlayback();
                await callControl.HangupAsync(session, cancellationToken);
                return Success(conversationContinues: false);

            case CallToolCatalog.SendDtmf:
                var digits = ReadArgument(toolCall, CallToolCatalog.DigitsArgument);
                await callControl.SendDtmfAsync(session, digits, cancellationToken);
                return Success(conversationContinues: true);

            default:
                throw new CallControlException($"Tool desconhecida: {toolCall.Name}");
        }
    }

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
