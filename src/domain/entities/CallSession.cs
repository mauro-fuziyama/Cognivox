namespace Cognivox.Domain.Entities;

/// <summary>Liga o UUID da sessão de áudio à identificação da chamada no Asterisk.</summary>
public sealed record CallSession(
    Guid SessionId, string ChannelName, string UniqueId, string LinkedId, string DialedNumber);
