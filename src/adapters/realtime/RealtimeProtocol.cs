using System.Text.Json.Nodes;
using Cognivox.Domain.Entities;
using Cognivox.Domain.Enums;

namespace Cognivox.Adapters.Realtime;

/// <summary>Eventos da Realtime API na versão GA. O formato beta é diferente.</summary>
public static class RealtimeProtocol
{
    private const string MuLawFormat = "audio/pcmu";

    public static JsonObject SessionUpdate(RealtimeOptions options, ConversationSettings settings) => new()
    {
        ["type"] = "session.update",
        ["session"] = new JsonObject
        {
            ["type"] = "realtime",
            ["output_modalities"] = new JsonArray("audio"),
            ["instructions"] = settings.Instructions,
            ["audio"] = BuildAudioConfiguration(options, settings),
            ["tools"] = new JsonArray([.. settings.Tools.Select(BuildTool)]),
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

    public static JsonObject InstructionsUpdate(string instructions) => new()
    {
        ["type"] = "session.update",
        ["session"] = new JsonObject { ["type"] = "realtime", ["instructions"] = instructions }
    };

    /// <summary>Liga ou desliga só a resposta automática; a detecção de fala continua e interrompe o modelo.</summary>
    public static JsonObject TurnDetectionUpdate(bool createResponse) => new()
    {
        ["type"] = "session.update",
        ["session"] = new JsonObject
        {
            ["type"] = "realtime",
            ["audio"] = new JsonObject
            {
                ["input"] = new JsonObject { ["turn_detection"] = TurnDetection(createResponse) }
            }
        }
    };

    private static JsonObject TurnDetection(bool createResponse) => new()
    {
        ["type"] = "server_vad",
        ["create_response"] = createResponse,
        ["interrupt_response"] = true
    };

    public static JsonObject SystemMessage(string text) => new()
    {
        ["type"] = "conversation.item.create",
        ["item"] = new JsonObject
        {
            ["type"] = "message",
            ["role"] = "system",
            ["content"] = new JsonArray(new JsonObject { ["type"] = "input_text", ["text"] = text })
        }
    };

    /// <summary>O event_id permite reconhecer a recusa deste pedido em um evento de erro.</summary>
    public static JsonObject CreateResponse(string? instructions)
    {
        var responseCreate = new JsonObject
        {
            ["type"] = "response.create",
            ["event_id"] = $"resposta_{Guid.NewGuid():N}"
        };
        if (instructions is not null)
            responseCreate["response"] = new JsonObject { ["instructions"] = instructions };

        return responseCreate;
    }

    /// <summary>Traduz um evento do servidor. Devolve null para os que não interessam.</summary>
    public static VoiceModelEvent? Parse(JsonNode serverEvent) =>
        (string?)serverEvent["type"] switch
        {
            "response.output_audio.delta" => new ModelAudioReceived(
                (string)serverEvent["item_id"]!, Convert.FromBase64String((string)serverEvent["delta"]!)),
            "input_audio_buffer.speech_started" => new CallerSpeechStarted(),
            "conversation.item.input_audio_transcription.completed" =>
                new CallerTranscribed((string?)serverEvent["transcript"] ?? ""),
            "conversation.item.input_audio_transcription.failed" => new ModelErrorReported(
                $"Transcrição falhou: {(string?)serverEvent["error"]?["message"]}"),
            "response.output_audio_transcript.done" => new ModelTranscribed((string?)serverEvent["transcript"] ?? ""),
            "response.done" => ParseFinishedResponse(serverEvent["response"]!),
            "error" => new ModelErrorReported((string?)serverEvent["error"]?["message"] ?? "Erro sem mensagem"),
            _ => null
        };

    private static JsonObject BuildTranscriptionConfiguration(RealtimeOptions options, string? operationPrompt)
    {
        var transcription = new JsonObject
        {
            ["model"] = options.TranscriptionModel,
            ["languages"] = new JsonArray(options.TranscriptionLanguage)
        };
        var prompt = string.IsNullOrWhiteSpace(operationPrompt) ? options.TranscriptionPrompt : operationPrompt;
        if (!string.IsNullOrWhiteSpace(prompt))
            transcription["prompt"] = prompt;
        return transcription;
    }

    private static JsonObject BuildAudioConfiguration(RealtimeOptions options, ConversationSettings settings) => new()
    {
        ["input"] = new JsonObject
        {
            ["format"] = new JsonObject { ["type"] = MuLawFormat },
            ["transcription"] = BuildTranscriptionConfiguration(options, settings.TranscriptionPrompt),
            ["turn_detection"] = TurnDetection(createResponse: true)
        },
        ["output"] = new JsonObject
        {
            ["format"] = new JsonObject { ["type"] = MuLawFormat },
            ["voice"] = string.IsNullOrWhiteSpace(settings.Voice) ? options.Voice : settings.Voice
        }
    };

    private static JsonNode BuildTool(ToolDefinition tool) => new JsonObject
    {
        ["type"] = "function",
        ["name"] = tool.Name,
        ["description"] = tool.Description,
        ["parameters"] = JsonNode.Parse(tool.ParametersJson)
    };

    private static ModelResponseFinished ParseFinishedResponse(JsonNode response)
    {
        var situacao = (string?)response["status"] switch
        {
            "completed" => SituacaoResposta.Concluida,
            "cancelled" => SituacaoResposta.Cancelada,
            "incomplete" => SituacaoResposta.Incompleta,
            _ => SituacaoResposta.Falhou
        };
        var toolCalls = situacao == SituacaoResposta.Concluida ? ParseToolCalls(response["output"] as JsonArray) : [];
        var failureDetail = situacao == SituacaoResposta.Falhou
            ? $"Resposta falhou: {response["status_details"]?.ToJsonString()}"
            : null;
        return new ModelResponseFinished(situacao, toolCalls, failureDetail);
    }

    private static List<ToolCall> ParseToolCalls(JsonArray? outputItems) =>
        (outputItems ?? [])
            .Where(item => (string?)item!["type"] == "function_call")
            .Select(item => new ToolCall(
                (string)item!["call_id"]!, (string)item["name"]!, (string?)item["arguments"] ?? "{}"))
            .ToList();
}
