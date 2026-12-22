using System.Text.Json;
using Cognivox.Domain.Errors;

namespace Cognivox.Application.Tools;

/// <summary>Leitura dos argumentos que o modelo enviou. Uma falha aqui é explicada a ele.</summary>
public static class ToolArguments
{
    public static string ReadText(string argumentsJson, string argumentName) =>
        ReadOptionalText(argumentsJson, argumentName)
        ?? throw new CallControlException($"Argumento ausente ou inválido: {argumentName}");

    /// <returns>Null quando o argumento falta, é nulo ou é vazio.</returns>
    public static string? ReadOptionalText(string argumentsJson, string argumentName)
    {
        using var arguments = JsonDocument.Parse(argumentsJson);
        if (!TryGet(arguments, argumentName, out var argument))
            return null;

        var texto = argument.ValueKind == JsonValueKind.String ? argument.GetString() : null;
        return string.IsNullOrWhiteSpace(texto) ? null : texto;
    }

    /// <returns>Null quando o argumento falta ou é nulo.</returns>
    public static int? ReadOptionalInt(string argumentsJson, string argumentName)
    {
        using var arguments = JsonDocument.Parse(argumentsJson);
        if (!TryGet(arguments, argumentName, out var argument))
            return null;

        return argument.ValueKind == JsonValueKind.Number && argument.TryGetInt32(out var numero)
            ? numero
            : throw new CallControlException($"Argumento inválido: {argumentName}");
    }

    public static int ReadInt(string argumentsJson, string argumentName) =>
        ReadOptionalInt(argumentsJson, argumentName)
        ?? throw new CallControlException($"Argumento ausente ou inválido: {argumentName}");

    /// <returns>False quando o argumento falta ou não é verdadeiro.</returns>
    public static bool ReadBool(string argumentsJson, string argumentName)
    {
        using var arguments = JsonDocument.Parse(argumentsJson);
        return TryGet(arguments, argumentName, out var argument) && argument.ValueKind == JsonValueKind.True;
    }

    private static bool TryGet(JsonDocument arguments, string argumentName, out JsonElement argument)
    {
        argument = default;
        var root = arguments.RootElement;
        return root.ValueKind == JsonValueKind.Object
            && root.TryGetProperty(argumentName, out argument)
            && argument.ValueKind != JsonValueKind.Null;
    }
}
