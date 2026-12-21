using System.Collections.Concurrent;
using Cognivox.Domain.Entities;
using Cognivox.Domain.Interfaces;

namespace Cognivox.Application;

public sealed class CallSessionRegistry : ICallSessionRegistry
{
    private readonly ConcurrentDictionary<Guid, TaskCompletionSource<CallSession>> _sessions = new();

    public void Register(CallSession session) => GetEntry(session.SessionId).TrySetResult(session);

    public async Task<CallSession?> WaitForAsync(Guid sessionId, TimeSpan timeout, CancellationToken cancellationToken)
    {
        try
        {
            return await GetEntry(sessionId).Task.WaitAsync(timeout, cancellationToken);
        }
        catch (TimeoutException)
        {
            Remove(sessionId);
            return null;
        }
    }

    public void Remove(Guid sessionId) => _sessions.TryRemove(sessionId, out _);

    public void RemoveByUniqueId(string uniqueId)
    {
        foreach (var (sessionId, entry) in _sessions)
        {
            if (entry.Task.IsCompletedSuccessfully && entry.Task.Result.UniqueId == uniqueId)
                Remove(sessionId);
        }
    }

    private TaskCompletionSource<CallSession> GetEntry(Guid sessionId) =>
        _sessions.GetOrAdd(sessionId, _ => new(TaskCreationOptions.RunContinuationsAsynchronously));
}
