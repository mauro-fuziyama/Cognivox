using System.Diagnostics;
using System.IO.Pipelines;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cognivox.Adapters.Ami;
using Cognivox.Adapters.AudioSocket;
using Cognivox.Adapters.Realtime;
using Cognivox.Application;
using Cognivox.Application.Operacoes;
using Cognivox.Application.Operacoes.Padrao;
using Cognivox.Application.Tools;
using Cognivox.Domain.Entities;
using Cognivox.Domain.Enums;
using Cognivox.Domain.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Cognivox.Tests;

/// <summary>Percorre uma chamada inteira com Asterisk e OpenAI simulados.</summary>
public sealed class CallFlowTests : IDisposable
{
    private readonly CancellationTokenSource _deadline = new(TimeSpan.FromSeconds(20));
    private readonly FakeAsterisk _asterisk = new();
    private readonly FakeRealtimeApi _realtimeApi = new();
    private readonly CallSessionRegistry _registry = new();
    private readonly OperacaoVendas _vendas = new();
    private readonly AmiClient _amiClient;
    private readonly VoiceCallHandler _callHandler;

    public CallFlowTests()
    {
        var amiOptions = Options.Create(new AmiOptions
        {
            Port = _asterisk.Port, Username = "teste", Secret = "teste", Queues = { ["suporte"] = "600" }
        });
        var realtimeOptions = Options.Create(new RealtimeOptions { Endpoint = _realtimeApi.Endpoint, ApiKey = "teste" });
        _amiClient = new AmiClient(amiOptions, new AmiEventHandler(_registry), NullLogger<AmiClient>.Instance);
        ICallControl callControl = new AmiCallControl(_amiClient, amiOptions);
        var operacaoFactory = new OperacaoFactory(
            [new(OperacaoPadrao.Nome, () => new OperacaoPadrao(callControl)), new("Vendas", () => _vendas),
                new("Informacoes", () => new OperacaoInformacoes())],
            new Dictionary<string, string> { ["2000"] = "Vendas", ["4000"] = "Informacoes" }, NullLogger<OperacaoFactory>.Instance);
        _callHandler = new VoiceCallHandler(_registry, new RealtimeVoiceModel(realtimeOptions), operacaoFactory,
            callControl, NullLoggerFactory.Instance);
    }

    [Fact]
    public async Task Barge_in_trunca_o_audio_e_a_tool_transfere_a_chamada()
    {
        var token = _deadline.Token;
        var sessionId = Guid.NewGuid();
        await ConnectAmiAsync(sessionId, "3000", token);
        var (callerInput, playedFrames, handling) = StartCall(sessionId, token);

        await _realtimeApi.AcceptAsync();
        var sessionUpdate = await _realtimeApi.WaitForEventAsync("session.update", token);
        Assert.Equal("audio/pcmu", (string?)sessionUpdate["session"]!["audio"]!["input"]!["format"]!["type"]);
        await _realtimeApi.WaitForEventAsync("response.create", token);

        await callerInput.WriteAsync(BuildPcmPacket(), token);
        await _realtimeApi.WaitForEventAsync("input_audio_buffer.append", token);

        var speech = Convert.ToBase64String(Enumerable.Repeat((byte)0x10, 16000).ToArray());
        await _realtimeApi.SendAsync($$"""{"type":"response.output_audio.delta","item_id":"item_1","delta":"{{speech}}"}""", token);
        await Task.Delay(500, token);
        await _realtimeApi.SendAsync("""{"type":"input_audio_buffer.speech_started"}""", token);
        var truncate = await _realtimeApi.WaitForEventAsync("conversation.item.truncate", token);
        Assert.InRange((int)truncate["audio_end_ms"]!, 300, 800);

        await _realtimeApi.SendAsync("""
            {"type":"response.done","response":{"status":"completed","output":[{"type":"function_call",
            "name":"transferir_para_fila","call_id":"call_1","arguments":"{\"fila\":\"suporte\"}"}]}}
            """, token);
        var redirect = await _asterisk.WaitForActionAsync("Redirect", token);
        Assert.Equal("PJSIP/100-01", redirect["Channel"]);
        Assert.Equal("600", redirect["Exten"]);

        await callerInput.WriteAsync(new byte[] { 0, 0, 0 }, token);
        await handling;
        Assert.True(playedFrames.Position > 0);
    }

    [Theory]
    [InlineData("2000", "Atenda vendas.", false)]
    [InlineData("3000", "Você é um atendente telefônico.", true)]
    public async Task Numero_discado_no_Newchannel_define_a_operacao(
        string dialedNumber, string expectedInstructions, bool canTransfer)
    {
        var token = _deadline.Token;
        var sessionId = Guid.NewGuid();
        await ConnectAmiAsync(sessionId, dialedNumber, token);
        var (callerInput, _, handling) = StartCall(sessionId, token);

        await _realtimeApi.AcceptAsync();
        var session = (await _realtimeApi.WaitForEventAsync("session.update", token))["session"]!;

        Assert.StartsWith(expectedInstructions, (string?)session["instructions"]);
        Assert.Equal(canTransfer, session["tools"]!.ToJsonString().Contains(CallToolCatalog.TransferToQueue));

        await callerInput.WriteAsync(new byte[] { 0, 0, 0 }, token);
        await handling;
    }

    [Fact]
    public async Task Operacao_recebe_eventos_nega_autoriza_e_inclui_contexto()
    {
        const string hangupResponse = """
            {"type":"response.done","response":{"status":"completed","output":[{"type":"function_call",
            "name":"encerrar_chamada","call_id":"call_1","arguments":"{}"}]}}
            """;
        const string finishedResponse = """{"type":"response.done","response":{"status":"completed","output":[]}}""";
        var token = _deadline.Token;
        var sessionId = Guid.NewGuid();
        await ConnectAmiAsync(sessionId, "2000", token);
        var (callerInput, _, handling) = StartCall(sessionId, token);
        await _realtimeApi.AcceptAsync();
        var session = (await _realtimeApi.WaitForEventAsync("session.update", token))["session"]!;
        Assert.Equal("gpt-transcribe", (string?)session["audio"]!["input"]!["transcription"]!["model"]);
        Assert.Contains("CPF", (string?)session["audio"]!["input"]!["transcription"]!["prompt"]);
        await _realtimeApi.WaitForEventAsync("response.create", token);

        // Sem consultar o pedido, a operação nega o encerramento e o modelo recebe o motivo.
        await _realtimeApi.SendAsync(hangupResponse, token);
        var denial = await _realtimeApi.WaitForEventAsync("conversation.item.create", token);
        Assert.Contains("Consulte o pedido antes.", (string?)denial["item"]!["output"]);
        await _realtimeApi.WaitForEventAsync("response.create", token);

        // A fala do cliente faz a operação incluir o contexto; a resposta espera a atual terminar.
        await _realtimeApi.SendAsync("""{"type":"response.created"}""", token);
        await _realtimeApi.SendAsync(
            """{"type":"conversation.item.input_audio_transcription.completed","transcript":"Cadê meu pedido?"}""", token);
        var context = await _realtimeApi.WaitForEventAsync("conversation.item.create", token);
        Assert.Equal("system", (string?)context["item"]!["role"]);
        await _realtimeApi.SendAsync(finishedResponse, token);
        var guided = await _realtimeApi.WaitForEventAsync("response.create", token);
        var guidedInstructions = (string?)guided["response"]!["instructions"];
        Assert.StartsWith("Atenda vendas.", guidedInstructions);
        Assert.Contains("Informe o status do pedido.", guidedInstructions);

        await _realtimeApi.SendAsync(hangupResponse, token);
        await _asterisk.WaitForActionAsync("Hangup", token);
        await callerInput.WriteAsync(new byte[] { 0, 0, 0 }, token);
        await handling;

        Assert.Equal(
            [
                new AtendimentoIniciado(),
                new RespostaEncerrada(SituacaoResposta.Concluida),
                new FalaDoCliente("Cadê meu pedido?"),
                new RespostaEncerrada(SituacaoResposta.Concluida),
                new RespostaEncerrada(SituacaoResposta.Concluida),
                new AtendimentoEncerrado()
            ],
            _vendas.Eventos);
    }

    [Theory]
    [InlineData("horário em feriados", "Nos feriados abrimos das 9h às 13h.")]
    [InlineData("falha", "A informação não está disponível.")]
    public async Task Ferramenta_da_operacao_responde_ao_modelo(string pergunta, string expectedOutput)
    {
        var token = _deadline.Token;
        var sessionId = Guid.NewGuid();
        await ConnectAmiAsync(sessionId, "4000", token);
        var (callerInput, _, handling) = StartCall(sessionId, token);
        await _realtimeApi.AcceptAsync();
        var tools = (await _realtimeApi.WaitForEventAsync("session.update", token))["session"]!["tools"]!.AsArray();
        var tool = Assert.Single(tools, candidate => (string?)candidate!["name"] == "buscar_informacao_empresa");
        Assert.Equal("string", (string?)tool!["parameters"]!["properties"]!["pergunta"]!["type"]);
        await _realtimeApi.WaitForEventAsync("response.create", token);

        var arguments = JsonSerializer.Serialize(JsonSerializer.Serialize(new { pergunta }));
        await _realtimeApi.SendAsync($$"""
            {"type":"response.done","response":{"status":"completed","output":[{"type":"function_call",
            "name":"buscar_informacao_empresa","call_id":"call_9","arguments":{{arguments}} }]} }
            """, token);

        var output = (await _realtimeApi.WaitForEventAsync("conversation.item.create", token))["item"]!;
        Assert.Equal("call_9", (string?)output["call_id"]);
        Assert.Contains(expectedOutput, ReadOutput(output));
        Assert.DoesNotContain("detalhe interno", ReadOutput(output));
        await _realtimeApi.WaitForEventAsync("response.create", token);

        await callerInput.WriteAsync(new byte[] { 0, 0, 0 }, token);
        await handling;
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Operacao_padrao_so_avisa_da_transferencia_quando_nao_ha_filas(bool hasQueue, bool expectsNotice)
    {
        var amiOptions = new AmiOptions();
        if (hasQueue)
            amiOptions.Queues["suporte"] = "600";

        var operacao = new OperacaoPadrao(new AmiCallControl(_amiClient, Options.Create(amiOptions)));

        Assert.Equal(expectsNotice, operacao.Instrucoes.Contains("está sendo transferida"));
    }

    [Fact]
    public void Ferramenta_com_nome_reservado_e_recusada() =>
        Assert.Throws<InvalidOperationException>(() => CallToolCatalog.Build(
            [], [new(CallToolCatalog.Hangup, "", "{}", (_, _, _) => Task.FromResult(""))]));

    [Fact]
    public async Task Parar_o_servico_ainda_entrega_o_encerramento_e_bloqueia_novas_acoes()
    {
        var sessionId = Guid.NewGuid();
        await ConnectAmiAsync(sessionId, "2000", _deadline.Token);
        using var serviceStop = CancellationTokenSource.CreateLinkedTokenSource(_deadline.Token);
        var (_, _, handling) = StartCall(sessionId, serviceStop.Token);
        await _realtimeApi.AcceptAsync();
        await _realtimeApi.WaitForEventAsync("response.create", _deadline.Token);

        await serviceStop.CancelAsync();
        await handling;

        Assert.Equal([new AtendimentoIniciado(), new AtendimentoEncerrado()], _vendas.Eventos);
        Assert.Equal("A chamada já terminou", _vendas.FalhaAposEncerramento);
    }

    [Fact]
    public void Operacao_configurada_sem_registro_impede_a_partida() =>
        Assert.Throws<InvalidOperationException>(() => new OperacaoFactory(
            [new("Vendas", () => new OperacaoVendas())], new Dictionary<string, string>(),
            NullLogger<OperacaoFactory>.Instance));

    [Fact]
    public async Task Midia_com_UUID_desconhecido_e_recusada_sem_abrir_o_modelo()
    {
        var (_, playedFrames, handling) = StartCall(Guid.NewGuid(), _deadline.Token);

        await handling;

        Assert.Equal(0, playedFrames.Position);
    }

    [Fact]
    public async Task Pacer_mantem_a_cadencia_de_20_ms()
    {
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        var clock = Stopwatch.StartNew();
        var sentFrames = 0;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            FramePacer.RunAsync(() => { sentFrames++; return Task.CompletedTask; }, stop.Token));

        Assert.InRange(sentFrames, clock.ElapsedMilliseconds / 20 - 8, clock.ElapsedMilliseconds / 20);
    }

    public void Dispose()
    {
        _amiClient.Dispose();
        _asterisk.Dispose();
        _realtimeApi.Dispose();
        _deadline.Dispose();
    }

    private async Task ConnectAmiAsync(Guid sessionId, string dialedNumber, CancellationToken cancellationToken)
    {
        await _amiClient.StartAsync(cancellationToken);
        await _asterisk.WaitForActionAsync("Login", cancellationToken);
        await _asterisk.RaiseEventAsync($"""
            Event: Newchannel
            Channel: PJSIP/100-01
            Uniqueid: 1700000000.1
            CallerIDNum: 11999990000
            Exten: {dialedNumber}
            """);
        // Após o Goto o Exten é "s"; a operação deve seguir o número discado.
        await _asterisk.RaiseEventAsync($"""
            Event: VarSet
            Exten: s
            Channel: PJSIP/100-01
            Uniqueid: 1700000000.1
            Linkedid: 1700000000.1
            Variable: COGNIVOX_UUID
            Value: {sessionId}
            """);
    }

    private (Stream CallerInput, MemoryStream PlayedFrames, Task Handling) StartCall(Guid sessionId, CancellationToken token)
    {
        var callerPipe = new Pipe();
        var playedFrames = new MemoryStream();
        var stream = new DuplexStream(callerPipe.Reader.AsStream(), playedFrames);
        var handling = _callHandler.HandleAsync(new AudioSocketChannel(sessionId, stream), token);
        return (callerPipe.Writer.AsStream(), playedFrames, handling);
    }

    /// <summary>As falhas vão em JSON, com os acentos escapados.</summary>
    private static string ReadOutput(JsonNode output)
    {
        var text = (string)output["output"]!;
        return text.StartsWith('{') ? (string)JsonNode.Parse(text)!["erro"]! : text;
    }

    /// <summary>Simula a busca em uma RAG.</summary>
    private sealed class OperacaoInformacoes : IOperacao
    {
        public string Instrucoes => "Responda só com base na busca.";

        public IReadOnlyCollection<string> Filas => [];

        public IReadOnlyCollection<Ferramenta> Ferramentas =>
        [
            new("buscar_informacao_empresa",
                "Busca informações da empresa: horários, preços, políticas e serviços.",
                """{"type":"object","properties":{"pergunta":{"type":"string"}},"required":["pergunta"]}""",
                BuscarAsync)
        ];

        public Task AoReceberEventoAsync(
            EventoAtendimento evento, IAtendimento atendimento, CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task<AutorizacaoAcao> AutorizarAcaoAsync(
            AcaoSolicitada acao, IAtendimento atendimento, CancellationToken cancellationToken) =>
            Task.FromResult(AutorizacaoAcao.Permitir());

        private static Task<string> BuscarAsync(
            string argumentosJson, IAtendimento atendimento, CancellationToken cancellationToken) =>
            ToolArguments.ReadText(argumentosJson, "pergunta") == "falha"
                ? throw new InvalidOperationException("detalhe interno")
                : Task.FromResult("Nos feriados abrimos das 9h às 13h.");
    }

    /// <summary>Consulta um pedido quando o cliente fala dele, só encerra depois disso e registra o que recebe.</summary>
    private sealed class OperacaoVendas : IOperacao
    {
        public List<EventoAtendimento> Eventos { get; } = [];

        public string Instrucoes => "Atenda vendas.";

        public IReadOnlyCollection<string> Filas => [];

        public IReadOnlyCollection<Ferramenta> Ferramentas => [];

        public string? FalhaAposEncerramento { get; private set; }

        private bool PedidoConsultado { get; set; }

        public async Task AoReceberEventoAsync(
            EventoAtendimento evento, IAtendimento atendimento, CancellationToken cancellationToken)
        {
            Eventos.Add(evento);
            if (evento is AtendimentoEncerrado)
            {
                // Simula uma gravação demorada e uma ação tardia.
                await Task.Delay(200, cancellationToken);
                var falha = await Record.ExceptionAsync(() => atendimento.FalarAsync("tarde", cancellationToken));
                FalhaAposEncerramento = falha?.Message;
            }

            if (evento is not FalaDoCliente { Texto: "Cadê meu pedido?" })
                return;

            await atendimento.IncluirNoContextoAsync("Pedido 42: enviado.", cancellationToken);
            await atendimento.FalarAsync("Informe o status do pedido.", cancellationToken);
            PedidoConsultado = true;
        }

        public Task<AutorizacaoAcao> AutorizarAcaoAsync(
            AcaoSolicitada acao, IAtendimento atendimento, CancellationToken cancellationToken) =>
            Task.FromResult(PedidoConsultado ? AutorizacaoAcao.Permitir() : AutorizacaoAcao.Negar("Consulte o pedido antes."));
    }

    private static byte[] BuildPcmPacket()
    {
        var packet = new byte[AudioSocketFrame.HeaderBytes + 320];
        AudioSocketFrame.WriteHeader(packet, AudioSocketFrameType.Pcm8Khz, 320);
        return packet;
    }
}
