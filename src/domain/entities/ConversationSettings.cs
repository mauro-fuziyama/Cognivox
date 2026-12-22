namespace Cognivox.Domain.Entities;

/// <param name="Voice">Voz da operação. Null usa a voz padrão da configuração.</param>
/// <param name="TranscriptionPrompt">Contexto da operação para a transcrição. Null usa o padrão da configuração.</param>
public sealed record ConversationSettings(
    string Instructions, IReadOnlyList<ToolDefinition> Tools, string? Voice = null, string? TranscriptionPrompt = null);
