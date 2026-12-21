using Cognivox.Domain.Entities;
using Cognivox.Domain.Interfaces;

namespace Cognivox.Adapters.Ami;

/// <summary>
/// Correlaciona o UUID da sessão ao Uniqueid e ao Linkedid. O VarSet serve tanto para chamadas
/// originadas (Variable no Originate) quanto recebidas (Set no dialplan).
/// </summary>
public sealed class AmiEventHandler(ICallSessionRegistry sessionRegistry)
{
    public const string SessionVariable = "COGNIVOX_UUID";

    public void Handle(AmiMessage amiEvent)
    {
        switch (amiEvent["Event"])
        {
            case "VarSet" when amiEvent["Variable"] == SessionVariable:
                RegisterSession(amiEvent);
                break;
            case "Hangup" when amiEvent["Uniqueid"] is { } uniqueId:
                sessionRegistry.RemoveByUniqueId(uniqueId);
                break;
        }
    }

    private void RegisterSession(AmiMessage varSet)
    {
        if (!Guid.TryParse(varSet["Value"], out var sessionId) || varSet["Channel"] is not { } channelName)
            return;

        var uniqueId = varSet["Uniqueid"] ?? "";
        sessionRegistry.Register(new CallSession(sessionId, channelName, uniqueId, varSet["Linkedid"] ?? uniqueId));
    }
}
