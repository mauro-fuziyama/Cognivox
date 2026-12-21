using Cognivox.Domain.Enums;

namespace Cognivox.Domain.Entities;

public abstract record VoiceModelEvent;

public sealed record ModelAudioReceived(string ItemId, byte[] MuLawAudio) : VoiceModelEvent;

public sealed record CallerSpeechStarted : VoiceModelEvent;

public sealed record CallerTranscribed(string Text) : VoiceModelEvent;

public sealed record ModelTranscribed(string Text) : VoiceModelEvent;

public sealed record ModelResponseFinished(
    SituacaoResposta Situacao, IReadOnlyList<ToolCall> ToolCalls, string? FailureDetail) : VoiceModelEvent;

public sealed record ModelErrorReported(string Message) : VoiceModelEvent;
