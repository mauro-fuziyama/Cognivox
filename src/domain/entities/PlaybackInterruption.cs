namespace Cognivox.Domain.Entities;

/// <summary>Item de áudio do modelo interrompido e quanto dele o chamador chegou a ouvir.</summary>
public sealed record PlaybackInterruption(string ItemId, int PlayedMs);
