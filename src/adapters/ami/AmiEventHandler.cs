using System.Collections.Concurrent;
using Cognivox.Domain.Entities;
using Cognivox.Domain.Interfaces;

namespace Cognivox.Adapters.Ami;

/// <summary>
/// Correlaciona o UUID da sessão ao Uniqueid e ao Linkedid. O VarSet serve tanto para chamadas
/// originadas (Variable no Originate) quanto recebidas (Set no dialplan). O número discado que
/// define a operação é o Exten do Newchannel, porque no VarSet o Exten já pode ter mudado por um Goto.
/// </summary>
public sealed class AmiEventHandler(ICallSessionRegistry sessionRegistry)
{
    public const string SessionVariable = "COGNIVOX_UUID";

    private readonly ConcurrentDictionary<string, string> _dialedNumberByUniqueId = new();

    /// <summary>Esquece os canais da conexão anterior, cujos Hangup podem ter sido perdidos.</summary>
    public void Reset() => _dialedNumberByUniqueId.Clear();

    public void Handle(AmiMessage amiEvent)
    {
        switch (amiEvent["Event"])
        {
            case "Newchannel" when amiEvent["Uniqueid"] is { } newUniqueId:
                _dialedNumberByUniqueId[newUniqueId] = amiEvent["Exten"] ?? "";
                break;
            case "VarSet" when amiEvent["Variable"] == SessionVariable:
                RegisterSession(amiEvent);
                break;
            case "Hangup" when amiEvent["Uniqueid"] is { } uniqueId:
                _dialedNumberByUniqueId.TryRemove(uniqueId, out _);
                sessionRegistry.RemoveByUniqueId(uniqueId);
                break;
        }
    }

    private void RegisterSession(AmiMessage varSet)
    {
        if (!Guid.TryParse(varSet["Value"], out var sessionId) || varSet["Channel"] is not { } channelName)
            return;

        var uniqueId = varSet["Uniqueid"] ?? "";
        // Fica vazio, e vale a operação padrão, se o serviço conectou depois do Newchannel.
        var dialedNumber = _dialedNumberByUniqueId.GetValueOrDefault(uniqueId) ?? "";
        sessionRegistry.Register(
            new CallSession(sessionId, channelName, uniqueId, varSet["Linkedid"] ?? uniqueId, dialedNumber));
    }
}
