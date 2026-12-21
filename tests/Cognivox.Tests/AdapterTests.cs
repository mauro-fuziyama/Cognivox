using System.Buffers.Binary;
using System.Text.Json.Nodes;
using Cognivox.Adapters.Ami;
using Cognivox.Adapters.AudioSocket;
using Cognivox.Adapters.Realtime;
using Cognivox.Domain.Entities;

namespace Cognivox.Tests;

public class AdapterTests
{
    [Theory]
    [InlineData(0, 0xFF)]
    [InlineData(32767, 0x80)]
    [InlineData(-32768, 0x00)]
    public void Codec_segue_os_valores_de_referencia_do_G711(short sample, byte expectedCode)
    {
        var pcm = new byte[2];
        BinaryPrimitives.WriteInt16LittleEndian(pcm, sample);

        Assert.Equal(expectedCode, MuLawCodec.Encode(pcm)[0]);
    }

    [Fact]
    public void Codec_preserva_todos_os_codigos_na_ida_e_volta()
    {
        // 0x7F é o "zero negativo", que volta como 0xFF.
        var codes = Enumerable.Range(0, 256).Select(code => (byte)code).Where(code => code != 0x7F).ToArray();
        var pcm = new byte[codes.Length * 2];
        MuLawCodec.Decode(codes, pcm);

        Assert.Equal(codes, MuLawCodec.Encode(pcm));
    }

    [Fact]
    public async Task Mensagem_AMI_e_lida_ate_a_linha_em_branco()
    {
        using var reader = new StringReader("Event: VarSet\r\nChannel: PJSIP/100-01\r\nValue: a:b\r\n\r\n");

        var message = await AmiMessage.ReadAsync(reader, CancellationToken.None);

        Assert.Equal("PJSIP/100-01", message!["channel"]);
        Assert.Equal("a:b", message["Value"]);
        Assert.Null(message["Inexistente"]);
    }

    [Fact]
    public void Mensagem_AMI_recusa_injecao_de_linha() =>
        Assert.Throws<ArgumentException>(() => AmiMessage.ForAction("Hangup").With("Channel", "x\r\nAction: Command"));

    [Fact]
    public void Chamada_de_tool_e_extraida_do_response_done()
    {
        const string json = """
            {"type":"response.done","response":{"status":"completed","output":[
              {"type":"message"},
              {"type":"function_call","name":"encerrar_chamada","call_id":"call_1","arguments":"{}"}]}}
            """;

        var request = Assert.IsType<ModelResponseFinished>(RealtimeProtocol.Parse(JsonNode.Parse(json)!));

        Assert.Equal(new ToolCall("call_1", "encerrar_chamada", "{}"), Assert.Single(request.ToolCalls));
    }
}
