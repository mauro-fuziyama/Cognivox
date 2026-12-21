namespace Cognivox.Domain.Entities;

public sealed record ToolCall(string CallId, string Name, string ArgumentsJson);

public sealed record ToolDefinition(string Name, string Description, string ParametersJson);
