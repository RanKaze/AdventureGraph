using System.Collections.Concurrent;

namespace WebApi.Models
{
    public class ChatRequest
    {
        public string ProjectName { get; set; }
        public string NodeId { get; set; }
        public string UserMessage { get; set; }
        public ProjectSettingsInfo ProjectSettings { get; set; }
        public string CharacterId { get; set; }
        public string AnchorNodeId { get; set; }
    }

    public class ChatRespondRequest
    {
        public string SessionId { get; set; }
        public string Value { get; set; }
    }

    public class ProjectSettingsInfo
    {
        public string SystemPrompt { get; set; }
        public double? Temperature { get; set; }
        public int? MaxTokens { get; set; }
        public double? TopP { get; set; }
        public bool? ThinkingEnabled { get; set; }
        public string ThinkingEffort { get; set; }
    }

    public class ChatSession
    {
        public string Id { get; set; }
        public string ProjectName { get; set; }
        public string NodeId { get; set; }
        public ProjectSettingsInfo ProjectSettings { get; set; }
        public List<object> Messages { get; set; } = new();
        public bool WaitingForInput { get; set; }
        public TaskCompletionSource<string> InputTcs { get; set; }
        public CancellationTokenSource Cts { get; set; } = new();
        public bool Streaming { get; set; }
    }

    public class ChatSessionStore
    {
        private readonly ConcurrentDictionary<string, ChatSession> _sessions = new();

        public ChatSession Create(string id)
        {
            var session = new ChatSession { Id = id };
            _sessions[id] = session;
            return session;
        }

        public ChatSession Get(string id)
        {
            _sessions.TryGetValue(id, out var session);
            return session;
        }

        public void Remove(string id)
        {
            if (_sessions.TryRemove(id, out var session))
            {
                session.Cts.Cancel();
            }
        }

        public IEnumerable<ChatSession> GetAll() => _sessions.Values;
    }
}
