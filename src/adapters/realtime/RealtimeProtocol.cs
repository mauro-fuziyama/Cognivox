using System.Text.Json;
using System.Text.Json.Nodes;
using Cognivox.Domain.Entities;

namespace Cognivox.Adapters.Realtime;

/// <summary>Eventos da Realtime API na versão GA. O formato beta é diferente.</summary>
public static class RealtimeProtocol
{
    private const string MuLawFormat = "audio/pcmu";

    public static JsonObject SessionUpdate(RealtimeOptions options, IReadOnlyList<ToolDefinition> tools) => new()
    {
        ["type"] = "session.update",
        ["session"] = new JsonObject
        {
            ["type"] = "realtime",
            ["output_modalities"] = new JsonArray("audio"),
            ["instructions"] = options.Instructions,
            ["audio"] = BuildAudioConfiguration(options.Voice),
            ["tools"] = new JsonArray([.. tools.Select(BuildTool)]),
            ["tool_choice"] = "auto"
        }
    };

    public static JsonObject AppendAudio(ReadOnlySpan<byte> muLawAudio) => new()
    {
        ["type"] = "input_audio_buffer.append",
        ["audio"] = Convert.ToBase64String(muLawAudio)
    };

    public static JsonObject Truncate(PlaybackInterruption interruption) => new()
    {
        ["type"] = "conversation.item.truncate",
        ["item_id"] = interruption.ItemId,
        ["content_index"] = 0,
        ["audio_end_ms"] = interruption.PlayedMs
    };

    public static JsonObject ToolResult(string callId, string resultJson) => new()
    {
        ["type"] = "conversation.item.create",
        ["item"] = new JsonObject
        {
            ["type"] = "function_call_output",
            ["call_id"] = callId,
            ["output"] = resultJson
        }
    };

    public static JsonObject CreateResponse() => new() { ["type"] = "response.create" };

    /// <summary>Traduz um evento do servidor. Devolve null para os que não interessam.</summary>
    public static VoiceModelEvent? Parse(ReadOnlySpan<byte> json)
    {
        var serverEvent = JsonNode.Parse(json)!;
        return (string?)serverEvent["type"] switch
        {
            "response.output_audio.delta" => new ModelAudioReceived(
                (string)serverEvent["item_id"]!, Convert.FromBase64String((string)serverEvent["delta"]!)),
            "input_audio_buffer.speech_started" => new CallerSpeechStarted(),
            "response.done" => ParseFinishedResponse(serverEvent["response"]!),
            "error" => new ModelErrorReported((string?)serverEvent["error"]?["message"] ?? "Erro sem mensagem"),
            _ => null
        };
    }

    private static JsonObject BuildAudioConfiguration(string voice) => new()
    {
        ["input"] = new JsonObject
        {
            ["format"] = new JsonObject { ["type"] = MuLawFormat },
            ["turn_detection"] = new JsonObject
            {
                ["type"] = "server_vad",
                ["create_response"] = true,
                ["interrupt_response"] = true
            }
        },
        ["output"] = new JsonObject
        {
            ["format"] = new JsonObject { ["type"] = MuLawFormat },
            ["voice"] = voice
        }
    };

    private static JsonNode BuildTool(ToolDefinition tool) => new JsonObject
    {
        ["type"] = "function",
        ["name"] = tool.Name,
        ["description"] = tool.Description,
        ["parameters"] = JsonNode.Parse(tool.ParametersJson)
    };

    private static VoiceModelEvent? ParseFinishedResponse(JsonNode response)
    {
        var status = (string?)response["status"];
        if (status == "failed")
            return new ModelErrorReported($"Resposta falhou: {response["status_details"]?.ToJsonString()}");

        if (status != "completed" || response["output"] is not JsonArray outputItems)
            return null;

        var toolCalls = outputItems
            .Where(item => (string?)item!["type"] == "function_call")
            .Select(item => new ToolCall(
                (string)item!["call_id"]!, (string)item["name"]!, (string?)item["arguments"] ?? "{}"))
            .ToList();
        return toolCalls.Count > 0 ? new ToolCallsRequested(toolCalls) : null;
    }
}
