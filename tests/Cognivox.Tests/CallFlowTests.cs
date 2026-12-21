using System.Diagnostics;
using System.IO.Pipelines;
using Cognivox.Adapters.Ami;
using Cognivox.Adapters.AudioSocket;
using Cognivox.Adapters.Realtime;
using Cognivox.Application;
using Cognivox.Application.Tools;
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
        _callHandler = new VoiceCallHandler(_registry, new RealtimeVoiceModel(realtimeOptions), callControl,
            new CallToolExecutor(callControl, NullLogger<CallToolExecutor>.Instance), NullLoggerFactory.Instance);
    }

    [Fact]
    public async Task Barge_in_trunca_o_audio_e_a_tool_transfere_a_chamada()
    {
        var token = _deadline.Token;
        var sessionId = Guid.NewGuid();
        await ConnectAmiAsync(sessionId, token);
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

    private async Task ConnectAmiAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        await _amiClient.StartAsync(cancellationToken);
        await _asterisk.WaitForActionAsync("Login", cancellationToken);
        await _asterisk.RaiseEventAsync($"""
            Event: VarSet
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

    private static byte[] BuildPcmPacket()
    {
        var packet = new byte[AudioSocketFrame.HeaderBytes + 320];
        AudioSocketFrame.WriteHeader(packet, AudioSocketFrameType.Pcm8Khz, 320);
        return packet;
    }
}
