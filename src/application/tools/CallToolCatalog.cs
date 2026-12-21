using System.Text.Json;
using Cognivox.Domain.Entities;

namespace Cognivox.Application.Tools;

public static class CallToolCatalog
{
    public const string TransferToQueue = "transferir_para_fila";
    public const string Hangup = "encerrar_chamada";
    public const string SendDtmf = "enviar_dtmf";

    public const string QueueArgument = "fila";
    public const string DigitsArgument = "digitos";

    public static IReadOnlyList<ToolDefinition> Build(IReadOnlyCollection<string> queueNames)
    {
        var tools = new List<ToolDefinition>
        {
            new(Hangup, "Encerra a chamada. Despeça-se do cliente antes de usar.", BuildSchema([])),
            new(SendDtmf, "Envia dígitos DTMF na chamada.", BuildSchema(new()
            {
                [DigitsArgument] = new { type = "string", description = "Dígitos entre 0-9, * e #." }
            }))
        };

        if (queueNames.Count > 0)
            tools.Add(BuildTransferTool(queueNames));

        return tools;
    }

    private static ToolDefinition BuildTransferTool(IReadOnlyCollection<string> queueNames) =>
        new(TransferToQueue, "Transfere a chamada para uma fila de atendimento humano. Avise o cliente antes.",
            BuildSchema(new() { [QueueArgument] = new { type = "string", @enum = queueNames } }));

    private static string BuildSchema(Dictionary<string, object> properties) =>
        JsonSerializer.Serialize(new
        {
            type = "object",
            properties,
            required = properties.Keys,
            additionalProperties = false
        });
}
