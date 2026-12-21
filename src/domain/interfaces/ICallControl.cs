using Cognivox.Domain.Entities;

namespace Cognivox.Domain.Interfaces;

public interface ICallControl
{
    IReadOnlyCollection<string> QueueNames { get; }

    /// <summary>Origina uma chamada e devolve o UUID que identificará a sessão de áudio.</summary>
    Task<Guid> OriginateAsync(string destinationChannel, CancellationToken cancellationToken);

    Task TransferToQueueAsync(CallSession session, string queueName, CancellationToken cancellationToken);

    Task HangupAsync(CallSession session, CancellationToken cancellationToken);

    Task SendDtmfAsync(CallSession session, string digits, CancellationToken cancellationToken);
}
