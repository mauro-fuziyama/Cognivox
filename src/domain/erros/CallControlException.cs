namespace Cognivox.Domain.Errors;

public sealed class CallControlException(string message) : Exception(message);
