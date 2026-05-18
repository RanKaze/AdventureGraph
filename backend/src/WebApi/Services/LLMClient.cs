using System.Text.Json;
using LangChain.Providers;
using LangChain.Providers.OpenAI;
using WebApi.Models;
using CharacterData = AdventureGraph.Shared.Models.Character.Character;
using Message = LangChain.Providers.Message;
using LangChainChatRequest = LangChain.Providers.ChatRequest;
using LangChainChatResponse = LangChain.Providers.ChatResponse;

namespace WebApi.Services
{
    public class LLMClient
    {
        private readonly ILogger<LLMClient> _logger;
        private readonly ToolService _toolService;

        public LLMClient(ILogger<LLMClient> logger, ToolService toolService)
        {
            _logger = logger;
            _toolService = toolService;
        }

        public async Task<LLMChatResult> ChatOnce(
            CharacterData character,
            ProjectSettingsInfo settings,
            List<object> messages,
            CancellationToken ct,
            Func<string, CancellationToken, Task>? onContentDelta = null,
            Func<string, CancellationToken, Task>? onReasoningDelta = null)
        {
            var baseUri = new Uri(character.ApiUrl);
            var domain = baseUri.Host;
            var provider = new OpenAiProvider(
                apiKey: character.ApiKey,
                customEndpoint: domain);

            var model = new OpenAiChatModel(provider, character.ApiModel)
            {
                Settings = new OpenAiChatSettings
                {
                    Temperature = settings?.Temperature ?? character.Temperature ?? 0.7,
                    MaxTokens = settings?.MaxTokens ?? character.MaxTokens ?? 4096,
                    TopP = settings?.TopP ?? character.TopP ?? 1.0,
                    UseStreaming = false,
                },
            };
            model.CallToolsAutomatically = false;
            model.ReplyToToolCallsAutomatically = false;

            var chatMessages = ConvertToMessages(messages);

            string fullContent = "";
            string fullReasoning = "";
            model.PartialResponseGenerated += (_, content) =>
            {
                fullContent += content;
                if (onContentDelta != null)
                    _ = onContentDelta(content, ct);
            };
            model.PartialReasoningGenerated += (_, reasoning) =>
            {
                fullReasoning += reasoning;
                if (onReasoningDelta != null)
                    _ = onReasoningDelta(reasoning, ct);
            };

            var request = new LangChainChatRequest
            {
                Messages = chatMessages,
            };

            var response = await model.GenerateAsync(request, cancellationToken: ct);

            var msgList = response.Messages.ToList();
            var lastMsg = msgList.Count > 0 ? msgList[msgList.Count - 1] : default(Message);
            var isToolCall = !string.IsNullOrEmpty(lastMsg.FunctionName);

            var result = new LLMChatResult
            {
                Content = isToolCall ? "" : (lastMsg.Content ?? ""),
                ReasoningContent = lastMsg.ReasoningContent,
                FullMessages = msgList,
                RawMessages = ConvertToGenericMessages(msgList)
            };

            if (isToolCall)
            {
                var colonIdx = lastMsg.FunctionName.IndexOf(':');
                var name = colonIdx >= 0 ? lastMsg.FunctionName.Substring(0, colonIdx) : lastMsg.FunctionName;
                var id = colonIdx >= 0 ? lastMsg.FunctionName.Substring(colonIdx + 1) : Guid.NewGuid().ToString("N").Substring(0, 8);
                var args = string.IsNullOrEmpty(lastMsg.Content) ? "{}" : lastMsg.Content;
                result.ToolCalls.Add(new ToolCallInfo { Id = id, Name = name, Args = args });
            }

            return result;
        }

        private List<Message> ConvertToMessages(List<object> messages)
        {
            var result = new List<Message>();

            foreach (var msg in messages)
            {
                var dict = JsonSerializer.Deserialize<Dictionary<string, object>>(
                    JsonSerializer.Serialize(msg, new JsonSerializerOptions
                    {
                        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
                    }));
                if (dict == null) continue;

                var role = dict.GetValueOrDefault("role")?.ToString() ?? "user";
                var content = dict.GetValueOrDefault("content")?.ToString() ?? "";

                switch (role)
                {
                    case "system":
                        result.Add(new Message(Content: content, Role: MessageRole.System));
                        break;
                    case "user":
                        result.Add(new Message(Content: content, Role: MessageRole.Human));
                        break;
                    case "assistant":
                        if (dict.ContainsKey("tool_calls"))
                        {
                            var toolCalls = JsonSerializer.Deserialize<List<Dictionary<string, object>>>(
                                JsonSerializer.Serialize(dict["tool_calls"]));
                            var firstToolCall = toolCalls?.FirstOrDefault();
                            if (firstToolCall != null)
                            {
                                var toolId = firstToolCall.GetValueOrDefault("id")?.ToString() ?? "";
                                var function = JsonSerializer.Deserialize<Dictionary<string, object>>(
                                    JsonSerializer.Serialize(firstToolCall.GetValueOrDefault("function")));
                                var funcName = function?.GetValueOrDefault("name")?.ToString() ?? "";
                                var args = function?.GetValueOrDefault("arguments")?.ToString() ?? "{}";
                                var reasoningContent = dict.GetValueOrDefault("reasoning_content")?.ToString()
                                    ?? dict.GetValueOrDefault("reasoning")?.ToString();
                                result.Add(new Message(
                                    Content: args,
                                    Role: MessageRole.FunctionCall,
                                    FunctionName: $"{funcName}:{toolId}",
                                    ReasoningContent: reasoningContent));
                            }
                            else
                            {
                                result.Add(new Message(Content: content, Role: MessageRole.Ai));
                            }
                        }
                        else
                        {
                            var reasoningContent = dict.GetValueOrDefault("reasoning_content")?.ToString()
                                ?? dict.GetValueOrDefault("reasoning")?.ToString();
                            result.Add(new Message(
                                Content: content,
                                Role: MessageRole.Ai,
                                ReasoningContent: reasoningContent));
                        }
                        break;
                    case "tool":
                        var toolCallId = dict.GetValueOrDefault("tool_call_id")?.ToString() ?? "";
                        result.Add(new Message(
                            Content: content,
                            Role: MessageRole.FunctionResult,
                            FunctionName: toolCallId));
                        break;
                }
            }

            return result;
        }

        public static List<object> ConvertToGenericMessages(List<Message> messages)
        {
            var result = new List<object>();

            foreach (var msg in messages)
            {
                var dict = new Dictionary<string, object>();

                switch (msg.Role)
                {
                    case MessageRole.System:
                        dict["role"] = "system";
                        dict["content"] = msg.Content;
                        break;
                    case MessageRole.Human:
                        dict["role"] = "user";
                        dict["content"] = msg.Content;
                        break;
                    case MessageRole.Ai:
                        dict["role"] = "assistant";
                        dict["content"] = msg.Content;
                        if (!string.IsNullOrEmpty(msg.ReasoningContent))
                            dict["reasoning_content"] = msg.ReasoningContent;
                        break;
                    case MessageRole.FunctionCall:
                        dict["role"] = "assistant";
                        if (!string.IsNullOrEmpty(msg.Content))
                            dict["content"] = msg.Content;
                        if (!string.IsNullOrEmpty(msg.FunctionName))
                        {
                            var parts = msg.FunctionName.Split(':');
                            var name = parts.ElementAtOrDefault(0) ?? "";
                            var id = parts.ElementAtOrDefault(1) ?? "";
                            dict["tool_calls"] = new List<object>
                            {
                                new Dictionary<string, object>
                                {
                                    ["id"] = id,
                                    ["type"] = "function",
                                    ["function"] = new Dictionary<string, object>
                                    {
                                        ["name"] = name,
                                        ["arguments"] = msg.Content
                                    }
                                }
                            };
                        }
                        if (!string.IsNullOrEmpty(msg.ReasoningContent))
                            dict["reasoning_content"] = msg.ReasoningContent;
                        break;
                    case MessageRole.FunctionResult:
                        dict["role"] = "tool";
                        dict["tool_call_id"] = msg.FunctionName;
                        dict["content"] = msg.Content;
                        break;
                }

                result.Add(dict);
            }

            return result;
        }


    }

    public class LLMChatResult
    {
        public string Content { get; set; } = "";
        public string ReasoningContent { get; set; }
        public List<ToolCallInfo> ToolCalls { get; set; } = new();
        public List<Message> FullMessages { get; set; } = new();
        public List<object> RawMessages { get; set; } = new();
    }

    public class ToolCallInfo
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Args { get; set; } = "{}";
    }
}
