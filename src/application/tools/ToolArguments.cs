using System.Text.Json;
using Cognivox.Domain.Errors;

namespace Cognivox.Application.Tools;

/// <summary>Leitura dos argumentos que o modelo enviou. Uma falha aqui é explicada a ele.</summary>
public static class ToolArguments
{
    public static string ReadText(string argumentsJson, string argumentName)
    {
        using var arguments = JsonDocument.Parse(argumentsJson);
        var root = arguments.RootElement;
        var isText = root.ValueKind == JsonValueKind.Object
            && root.TryGetProperty(argumentName, out var argument)
            && argument.ValueKind == JsonValueKind.String;

        return isText
            ? root.GetProperty(argumentName).GetString()!
            : throw new CallControlException($"Argumento ausente ou inválido: {argumentName}");
    }
}
