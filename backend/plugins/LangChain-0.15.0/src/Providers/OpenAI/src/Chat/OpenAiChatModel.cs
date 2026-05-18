using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenAI;
using OpenAI.Constants;

#pragma warning disable CS3001 // Argument type is not CLS-compliant

// ReSharper disable once CheckNamespace
namespace LangChain.Providers.OpenAI;

public partial class OpenAiChatModel(
    OpenAiProvider provider,
    ChatModels chatModel)
    : ChatModel(chatModel.Id),
        IChatModelWithTokenCounting,
        IPaidLargeLanguageModel,
        IChatModel<ChatRequest, ChatResponse, OpenAiChatSettings>
{
    private static readonly HttpClient _httpClient = new();

    #region Properties

    private ChatModels ChatModel { get; } = chatModel;

    /// <inheritdoc/>
    public override int ContextLength => ChatModel.ContextLength;

    #endregion

    #region Constructors

    public OpenAiChatModel(
        OpenAiProvider provider,
        string id)
        : this(provider, ChatModels.ById(id) ?? new ChatModels(
            Id: id,
            ContextLength: 0,
            PricePerOutputTokenInUsd: 0.0,
            PricePerInputTokenInUsd: 0.0))
    {
    }

    #endregion

    #region Methods

    protected virtual async Task CallFunctionsAsync(
        global::OpenAI.Chat.Message message,
        IList<Message> messages,
        CancellationToken cancellationToken = default)
    {
        message = message ?? throw new ArgumentNullException(nameof(message));
        messages = messages ?? throw new ArgumentNullException(nameof(messages));

        foreach (var tool in message.ToolCalls ?? [])
        {
            var func = Calls[tool.Function.Name];
            var json = await func(tool.Function.Arguments.ToString(), cancellationToken).ConfigureAwait(false);
            messages.Add(json.AsFunctionResultMessage(tool));
        }
    }

    [CLSCompliant(false)]
    protected virtual global::OpenAI.Chat.Message ToRequestMessage(Message message)
    {
        switch (message.Role)
        {
            case MessageRole.System:
            case MessageRole.Ai:
            case MessageRole.Human:
                return new global::OpenAI.Chat.Message(
                    role: message.Role switch
                    {
                        MessageRole.System => Role.System,
                        MessageRole.Ai => Role.Assistant,
                        MessageRole.Human => Role.User,
                        _ => Role.User,

                    },
                    content: message.Content);
            case MessageRole.FunctionCall:
                return new global::OpenAI.Chat.Message(
                    role: Role.Assistant, string.Empty, message.ToToolCalls());
            case MessageRole.FunctionResult:
                var toolId = message.FunctionName ?? string.Empty;
                var toolParts = toolId.Split(':');
                var funcName = toolParts.Length >= 2 ? toolParts[0] : string.Empty;
                var callId = toolParts.Length >= 2 ? toolParts[1] : toolId;
                return new global::OpenAI.Chat.Message(new Tool(new Function(funcName)) { Id = callId }, message.Content);
        }

        return new global::OpenAI.Chat.Message();
    }

    protected virtual Message ToMessage(global::OpenAI.Chat.Message message)
    {
        message = message ?? throw new ArgumentNullException(nameof(message));

        var role = message.Role switch
        {
            Role.System => MessageRole.System,
            Role.User => MessageRole.Human,
            Role.Assistant when message.ToolCalls != null && message.ToolCalls.Count > 0 => MessageRole.FunctionCall,
            Role.Assistant => MessageRole.Ai,
            Role.Tool => MessageRole.FunctionResult,
            _ => MessageRole.Human,
        };

        var content = message.Content;
        // fix: message contains json element instead of string
        if (content is JsonElement { ValueKind: JsonValueKind.String } element)
        {
            content = element.GetString();
        }

        return new Message(
            Content: message.ToolCalls?.ElementAtOrDefault(0)?.Function.Arguments.ToJsonString() ?? content ?? string.Empty,
            Role: role,
            FunctionName: $"{message.ToolCalls?.ElementAtOrDefault(0)?.Function.Name}:{message.ToolCalls?.ElementAtOrDefault(0)?.Id}");
    }

    private string GetChatEndpointUrl()
    {
        var domain = provider.CustomEndpoint ?? "api.openai.com";
        return $"https://{domain}/v1/chat/completions";
    }

    private async Task<ChatResponse> GenerateWithRawHttpAsync(
        ChatRequest request,
        OpenAiChatSettings usedSettings,
        CancellationToken cancellationToken)
    {
        var messages = request.Messages.ToList();
        var watch = Stopwatch.StartNew();

        OnPromptSent(request.Messages.AsHistory());

        var jsonMessages = new JsonArray();
        foreach (var msg in request.Messages)
        {
            var jsonMsg = new JsonObject();

            switch (msg.Role)
            {
                case MessageRole.System:
                    jsonMsg["role"] = "system";
                    jsonMsg["content"] = msg.Content;
                    break;

                case MessageRole.Human:
                    jsonMsg["role"] = "user";
                    jsonMsg["content"] = msg.Content;
                    break;

                case MessageRole.Ai:
                    jsonMsg["role"] = "assistant";
                    jsonMsg["content"] = msg.Content;
                    break;

                case MessageRole.FunctionCall:
                    jsonMsg["role"] = "assistant";
                    if (!string.IsNullOrEmpty(msg.FunctionName))
                    {
                        var parts = msg.FunctionName.Split(':');
                        var name = parts.ElementAtOrDefault(0) ?? "";
                        var id = parts.ElementAtOrDefault(1) ?? "";
                        jsonMsg["tool_calls"] = new JsonArray
                        {
                            new JsonObject
                            {
                                ["id"] = id,
                                ["type"] = "function",
                                ["function"] = new JsonObject
                                {
                                    ["name"] = name,
                                    ["arguments"] = msg.Content
                                }
                            }
                        };
                    }
                    break;

                case MessageRole.FunctionResult:
                    jsonMsg["role"] = "tool";
                    jsonMsg["tool_call_id"] = msg.FunctionName ?? "";
                    jsonMsg["content"] = msg.Content;
                    break;
            }

            if ((msg.Role == MessageRole.Ai || msg.Role == MessageRole.FunctionCall) && !string.IsNullOrEmpty(msg.ReasoningContent))
            {
                jsonMsg["reasoning_content"] = msg.ReasoningContent;
            }

            jsonMessages.Add(jsonMsg);
        }

        var body = new JsonObject
        {
            ["model"] = Id,
            ["messages"] = jsonMessages,
            ["stream"] = true,
        };

        if (usedSettings.Temperature.HasValue)
            body["temperature"] = usedSettings.Temperature.Value;
        if (usedSettings.MaxTokens.HasValue)
            body["max_tokens"] = usedSettings.MaxTokens.Value;
        if (usedSettings.TopP.HasValue)
            body["top_p"] = usedSettings.TopP.Value;
        if (usedSettings.FrequencyPenalty.HasValue)
            body["frequency_penalty"] = usedSettings.FrequencyPenalty.Value;
        if (usedSettings.PresencePenalty.HasValue)
            body["presence_penalty"] = usedSettings.PresencePenalty.Value;
        if (usedSettings.Seed.HasValue)
            body["seed"] = usedSettings.Seed.Value;
        if (usedSettings.StopSequences != null && usedSettings.StopSequences.Count > 0)
            body["stop"] = new JsonArray(usedSettings.StopSequences.Where(s => s != null).Select(s => JsonValue.Create(s)).ToArray());

        if (GlobalTools.Count > 0)
        {
            var toolsArray = new JsonArray();
            foreach (var tool in GlobalTools)
            {
                var toolJson = JsonSerializer.Serialize(tool);
                toolsArray.Add(JsonNode.Parse(toolJson));
            }
            body["tools"] = toolsArray;
        }

        var url = GetChatEndpointUrl();
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, url);
        httpRequest.Headers.Add("Authorization", $"Bearer {provider.ApiKey}");
        var jsonBytes = System.Text.Encoding.UTF8.GetBytes(body.ToJsonString());
        httpRequest.Content = new ByteArrayContent(jsonBytes);
        httpRequest.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/json");

        using var httpResponse = await _httpClient.SendAsync(
            httpRequest, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        if (!httpResponse.IsSuccessStatusCode)
        {
            var errorBody = await httpResponse.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            throw new HttpRequestException($"GetCompletionAsync Failed! HTTP status code: {httpResponse.StatusCode} | Response body: {errorBody}");
        }

        var accumulatedContent = new StringBuilder();
        var accumulatedReasoning = new StringBuilder();
        var toolCallStates = new Dictionary<int, (string? toolId, string? toolName, StringBuilder toolArgs)>();
        string? finishReason = null;
        int? outputTokens = null;
        int? inputTokens = null;

        using var stream = await httpResponse.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var reader = new StreamReader(stream);

        while (!reader.EndOfStream)
        {
            var line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
            if (string.IsNullOrEmpty(line) || !line.StartsWith("data: ")) continue;

            var data = line.Substring(6).Trim();
            if (data == "[DONE]") break;

            try
            {
                using var chunkDoc = JsonDocument.Parse(data);
                var root = chunkDoc.RootElement;

                if (!root.TryGetProperty("choices", out var choicesEl) || choicesEl.GetArrayLength() == 0)
                    continue;

                var choice = choicesEl[0];

                if (choice.TryGetProperty("finish_reason", out var frEl) && frEl.ValueKind != JsonValueKind.Null)
                {
                    finishReason = frEl.GetString();
                }

                if (choice.TryGetProperty("usage", out var usageEl) && usageEl.ValueKind != JsonValueKind.Null)
                {
                    if (usageEl.TryGetProperty("completion_tokens", out var ctEl))
                        outputTokens = ctEl.GetInt32();
                    if (usageEl.TryGetProperty("prompt_tokens", out var ptEl))
                        inputTokens = ptEl.GetInt32();
                }

                if (!choice.TryGetProperty("delta", out var deltaEl))
                    continue;

                if (deltaEl.TryGetProperty("reasoning_content", out var reasoningEl) && reasoningEl.ValueKind != JsonValueKind.Null)
                {
                    var reasoningDelta = reasoningEl.GetString() ?? "";
                    if (!string.IsNullOrEmpty(reasoningDelta))
                    {
                        accumulatedReasoning.Append(reasoningDelta);
                        OnPartialReasoningGenerated(reasoningDelta);
                    }
                }

                if (deltaEl.TryGetProperty("content", out var contentEl) && contentEl.ValueKind != JsonValueKind.Null)
                {
                    var contentDelta = contentEl.GetString() ?? "";
                    if (!string.IsNullOrEmpty(contentDelta))
                    {
                        accumulatedContent.Append(contentDelta);
                        OnPartialResponseGenerated(contentDelta);
                    }
                }

                if (deltaEl.TryGetProperty("tool_calls", out var tcEl))
                {
                    foreach (var tc in tcEl.EnumerateArray())
                    {
                        var index = tc.TryGetProperty("index", out var idxEl) ? idxEl.GetInt32() : 0;

                        if (!toolCallStates.ContainsKey(index))
                            toolCallStates[index] = (null, null, new StringBuilder());

                        if (tc.TryGetProperty("id", out var idEl) && idEl.ValueKind != JsonValueKind.Null)
                        {
                            var state = toolCallStates[index];
                            toolCallStates[index] = (idEl.GetString(), state.toolName, state.toolArgs);
                        }

                        if (tc.TryGetProperty("function", out var funcEl))
                        {
                            var state = toolCallStates[index];
                            if (funcEl.TryGetProperty("name", out var nameEl) && nameEl.ValueKind != JsonValueKind.Null)
                                toolCallStates[index] = (state.toolId, nameEl.GetString(), state.toolArgs);

                            if (funcEl.TryGetProperty("arguments", out var argsEl) && argsEl.ValueKind != JsonValueKind.Null)
                            {
                                state.toolArgs.Append(argsEl.GetString());
                            }
                        }
                    }
                }
            }
            catch { }
        }

        Message newMessage;
        var hasToolCall = toolCallStates.Count > 0;
        if (hasToolCall)
        {
            var first = toolCallStates.OrderBy(kvp => kvp.Key).First().Value;
            newMessage = new Message(
                Content: first.toolArgs.ToString(),
                Role: MessageRole.FunctionCall,
                FunctionName: $"{first.toolName}:{first.toolId}",
                ReasoningContent: accumulatedReasoning.Length > 0 ? accumulatedReasoning.ToString() : null);
        }
        else
        {
            OnPartialResponseGenerated(Environment.NewLine);
            OnCompletedResponseGenerated(accumulatedContent.ToString());

            newMessage = new Message(
                Content: accumulatedContent.ToString(),
                Role: MessageRole.Ai,
                ReasoningContent: accumulatedReasoning.Length > 0 ? accumulatedReasoning.ToString() : null);
        }

        messages.Add(newMessage);

        var priceInUsd = CalculatePriceInUsd(
            outputTokens: outputTokens ?? 0,
            inputTokens: inputTokens ?? 0);

        var usage = Usage.Empty with
        {
            InputTokens = inputTokens ?? 0,
            OutputTokens = outputTokens ?? 0,
            Messages = 1,
            PriceInUsd = priceInUsd,
            Time = watch.Elapsed,
        };
        AddUsage(usage);
        provider.AddUsage(usage);

        return new ChatResponse
        {
            Messages = messages,
            UsedSettings = usedSettings,
            Usage = usage,
        };
    }

    private Usage GetUsage(global::OpenAI.Chat.ChatResponse response)
    {
        var outputTokens = response.Usage.CompletionTokens ?? 0;
        var inputTokens = response.Usage.PromptTokens ?? 0;
        var priceInUsd = CalculatePriceInUsd(
            outputTokens: outputTokens,
            inputTokens: inputTokens);

        return Usage.Empty with
        {
            InputTokens = inputTokens,
            OutputTokens = outputTokens,
            Messages = 1,
            PriceInUsd = priceInUsd,
        };
    }

    /// <inheritdoc cref="IChatModel.GenerateAsync(ChatRequest, ChatSettings, CancellationToken)"/>
    public override async Task<ChatResponse> GenerateAsync(
        ChatRequest request,
        ChatSettings? settings = null,
        CancellationToken cancellationToken = default)
    {
        request = request ?? throw new ArgumentNullException(nameof(request));

        var messages = request.Messages.ToList();
        var watch = Stopwatch.StartNew();

        OnPromptSent(request.Messages.AsHistory());

        var usedSettings = OpenAiChatSettings.Calculate(
            requestSettings: settings,
            modelSettings: Settings,
            providerSettings: provider.ChatSettings);
        if (usedSettings.UseStreaming == true)
        {
            var chatRequest = GlobalTools.Count == 0
            ? new global::OpenAI.Chat.ChatRequest(
                messages: request.Messages
                    .Select(ToRequestMessage)
                    .ToArray(),
                model: Id,
                seed: usedSettings.Seed,
                stops: usedSettings.StopSequences!.ToArray(),
                user: usedSettings.User ?? string.Empty,
                temperature: usedSettings.Temperature,
                frequencyPenalty: usedSettings.FrequencyPenalty,
                number: usedSettings.Number,
                maxTokens: usedSettings.MaxTokens,
                topP: usedSettings.TopP,
                presencePenalty: usedSettings.PresencePenalty,
                logitBias: usedSettings.LogitBias ?? new Dictionary<string, double>())
            : new global::OpenAI.Chat.ChatRequest(
                messages: request.Messages
                    .Select(ToRequestMessage)
                    .ToArray(),
                tools: GlobalTools,
                model: Id,
                stops: usedSettings.StopSequences!.ToArray(),
                user: usedSettings.User ?? string.Empty,
                temperature: usedSettings.Temperature,
                frequencyPenalty: usedSettings.FrequencyPenalty,
                number: usedSettings.Number,
                maxTokens: usedSettings.MaxTokens,
                topP: usedSettings.TopP,
                presencePenalty: usedSettings.PresencePenalty,
                logitBias: usedSettings.LogitBias ?? new Dictionary<string, double>());

            var enumerable = provider.Api.ChatEndpoint.StreamCompletionEnumerableAsync(
                chatRequest,
                cancellationToken).ConfigureAwait(false);

            var stringBuilder = new StringBuilder(capacity: 1024);
            await foreach (var response in enumerable)
            {
                var delta = response.Choices.ElementAt(0).Delta.Content;

                OnPartialResponseGenerated(delta);
                stringBuilder.Append(delta);
            }
            OnPartialResponseGenerated(Environment.NewLine);
            stringBuilder.Append(Environment.NewLine);

            var newMessage = new Message(
                Content: stringBuilder.ToString(),
                Role: MessageRole.Ai);
            messages.Add(newMessage);

            OnCompletedResponseGenerated(newMessage.Content);

            var usage = Usage.Empty with
            {
                Time = watch.Elapsed,
            };
            AddUsage(usage);
            provider.AddUsage(usage);

            return new ChatResponse
            {
                Messages = messages,
                UsedSettings = usedSettings,
                Usage = usage,
            };
        }
        else
        {
            return await GenerateWithRawHttpAsync(request, usedSettings, cancellationToken);
        }
    }



    public Task<ChatResponse> GenerateAsync(
        ChatRequest request,
        OpenAiChatSettings? settings = default,
        CancellationToken cancellationToken = default)
    {
        return GenerateAsync(request, (ChatSettings?)settings, cancellationToken);
    }

    /// <inheritdoc/>
    public double CalculatePriceInUsd(int inputTokens, int outputTokens)
    {
        return ChatModel
            .GetPriceInUsd(
                outputTokens: outputTokens,
                inputTokens: inputTokens);
    }

    #endregion
}