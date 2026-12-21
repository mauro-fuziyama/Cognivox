namespace Cognivox.Domain.Interfaces;

public interface ICallHandler
{
    Task HandleAsync(IAudioChannel audioChannel, CancellationToken cancellationToken);
}
