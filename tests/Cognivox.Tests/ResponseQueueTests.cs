using System.Text.Json.Nodes;
using Cognivox.Adapters.Realtime;

namespace Cognivox.Tests;

public class ResponseQueueTests
{
    private static JsonObject Request(string eventId) => new() { ["event_id"] = eventId };

    [Fact]
    public void Pedido_durante_uma_resposta_espera_ela_terminar()
    {
        var queue = new ResponseQueue();
        queue.OnCreated();
        var request = Request("pedido");

        Assert.Null(queue.Request(request));
        Assert.Same(request, queue.OnFinished());
        Assert.True(queue.IsBusy);
        Assert.Null(queue.OnFinished());
        Assert.False(queue.IsBusy);
    }

    [Fact]
    public void Pedido_recusado_porque_o_VAD_respondeu_antes_e_reenviado()
    {
        var queue = new ResponseQueue();
        var request = Request("pedido");
        Assert.Same(request, queue.Request(request));
        queue.OnCreated();

        Assert.Null(queue.OnRejected("pedido"));
        Assert.Same(request, queue.OnFinished());
    }

    [Fact]
    public void Pedido_invalido_nao_trava_o_seguinte()
    {
        var queue = new ResponseQueue();
        queue.Request(Request("invalido"));
        var next = Request("seguinte");
        Assert.Null(queue.Request(next));

        Assert.Null(queue.OnRejected("outro evento"));
        Assert.Same(next, queue.OnRejected("invalido"));
    }
}
