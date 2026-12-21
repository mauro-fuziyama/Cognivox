namespace Cognivox.Domain.Entities;

public sealed record ConversationSettings(string Instructions, IReadOnlyList<ToolDefinition> Tools);
