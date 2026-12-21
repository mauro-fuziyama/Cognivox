using System.Text.Json.Nodes;

namespace Cognivox.Adapters.Realtime;

/// <summary>
/// A API aceita uma resposta por vez na conversa, e o VAD também cria respostas por conta própria.
/// Guarda os pedidos feitos durante uma resposta e os libera quando ela termina.
/// </summary>
public sealed class ResponseQueue
{
    private readonly Lock _lock = new();
    private readonly LinkedList<JsonObject> _waiting = new();
    private JsonObject? _requested;
    private bool _isRunning;

    public bool IsBusy
    {
        get { lock (_lock) return HasActiveResponse || _waiting.Count > 0; }
    }

    private bool HasActiveResponse => _isRunning || _requested is not null;

    /// <summary>Devolve o evento a enviar agora, ou null se ele ficou na espera.</summary>
    public JsonObject? Request(JsonObject responseCreate)
    {
        lock (_lock)
        {
            _waiting.AddLast(responseCreate);
            return TakeNext();
        }
    }

    public void OnCreated()
    {
        lock (_lock) _isRunning = true;
    }

    /// <summary>Devolve o próximo pedido a enviar, se houver.</summary>
    public JsonObject? OnFinished()
    {
        lock (_lock)
        {
            _isRunning = false;
            _requested = null;
            return TakeNext();
        }
    }

    /// <summary>
    /// Trata a recusa do pedido em andamento. Se outra resposta chegou antes, ele volta para a
    /// espera; senão é descartado, para um pedido inválido não travar os próximos.
    /// </summary>
    public JsonObject? OnRejected(string? clientEventId)
    {
        lock (_lock)
        {
            if (_requested is null || clientEventId is null || (string?)_requested["event_id"] != clientEventId)
                return null;

            if (_isRunning)
                _waiting.AddFirst(_requested);

            _requested = null;
            return TakeNext();
        }
    }

    private JsonObject? TakeNext()
    {
        if (HasActiveResponse || _waiting.First is not { } next)
            return null;

        _waiting.RemoveFirst();
        _requested = next.Value;
        return _requested;
    }
}
