using System.Buffers;
using Cognivox.Domain.Entities;
using Cognivox.Domain.Errors;
using Cognivox.Domain.Interfaces;
using Microsoft.Extensions.Options;

namespace Cognivox.Adapters.Ami;

public sealed class AmiCallControl(AmiClient amiClient, IOptions<AmiOptions> options) : ICallControl
{
    private const int MaxDtmfDigits = 32;
    private static readonly TimeSpan DtmfInterval = TimeSpan.FromMilliseconds(250);
    private static readonly SearchValues<char> DtmfDigits = SearchValues.Create("0123456789*#ABCD");
    private readonly AmiOptions _options = options.Value;

    public IReadOnlyCollection<string> QueueNames => _options.Queues.Keys;

    public async Task<Guid> OriginateAsync(string destinationChannel, CancellationToken cancellationToken)
    {
        var sessionId = Guid.NewGuid();
        var originate = AmiMessage.ForAction("Originate")
            .With("Channel", destinationChannel)
            .With("Context", _options.VoiceContext)
            .With("Exten", _options.VoiceExtension)
            .With("Priority", "1")
            .With("Async", "true")
            .With("Variable", $"{AmiEventHandler.SessionVariable}={sessionId}");
        await amiClient.SendAsync(originate, cancellationToken);
        return sessionId;
    }

    public async Task TransferToQueueAsync(CallSession session, string queueName, CancellationToken cancellationToken)
    {
        if (!_options.Queues.TryGetValue(queueName, out var queueExtension))
            throw new CallControlException($"Fila não configurada: {queueName}");

        var redirect = AmiMessage.ForAction("Redirect")
            .With("Channel", session.ChannelName)
            .With("Context", _options.QueueContext)
            .With("Exten", queueExtension)
            .With("Priority", "1");
        await amiClient.SendAsync(redirect, cancellationToken);
    }

    public Task HangupAsync(CallSession session, CancellationToken cancellationToken) =>
        amiClient.SendAsync(AmiMessage.ForAction("Hangup").With("Channel", session.ChannelName), cancellationToken);

    public async Task SendDtmfAsync(CallSession session, string digits, CancellationToken cancellationToken)
    {
        if (digits.Length is 0 or > MaxDtmfDigits || digits.AsSpan().ContainsAnyExcept(DtmfDigits))
            throw new CallControlException("Dígitos DTMF inválidos");

        foreach (var digit in digits)
        {
            var playDtmf = AmiMessage.ForAction("PlayDTMF")
                .With("Channel", session.ChannelName)
                .With("Digit", digit.ToString());
            await amiClient.SendAsync(playDtmf, cancellationToken);
            await Task.Delay(DtmfInterval, cancellationToken);
        }
    }
}
