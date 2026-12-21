namespace Cognivox.Domain.Entities;

public abstract record VoiceModelEvent;

public sealed record ModelAudioReceived(string ItemId, byte[] MuLawAudio) : VoiceModelEvent;

public sealed record CallerSpeechStarted : VoiceModelEvent;

public sealed record ToolCallsRequested(IReadOnlyList<ToolCall> ToolCalls) : VoiceModelEvent;

public sealed record ModelErrorReported(string Message) : VoiceModelEvent;
