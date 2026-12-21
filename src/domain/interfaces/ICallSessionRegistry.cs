using Cognivox.Domain.Entities;

namespace Cognivox.Domain.Interfaces;

public interface ICallSessionRegistry
{
    void Register(CallSession session);

    /// <summary>Espera a correlação chegar pelo AMI. Devolve null se o prazo acabar.</summary>
    Task<CallSession?> WaitForAsync(Guid sessionId, TimeSpan timeout, CancellationToken cancellationToken);

    void Remove(Guid sessionId);

    void RemoveByUniqueId(string uniqueId);
}
