using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using WebApi.Models;
using WebApi.Services;
using WebApi.Services.Project;
using WebApi.Services.Character;

namespace WebApi.Controllers
{
    [ApiController]
    public class ChatController : ControllerBase
    {
        private readonly ILogger<ChatController> _logger;
        private readonly ChatSessionStore _sessions;
        private readonly ProjectChatService _projectChat;
        private readonly CharacterChatService _characterChat;
        private readonly LLMClient _llm;

        public ChatController(
            ILogger<ChatController> logger,
            ChatSessionStore sessions,
            ProjectChatService projectChat,
            CharacterChatService characterChat,
            LLMClient llm)
        {
            _logger = logger;
            _sessions = sessions;
            _projectChat = projectChat;
            _characterChat = characterChat;
            _llm = llm;
        }

        [HttpPost("/api/chat/send")]
        public async Task ChatSend([FromBody] ChatRequest req)
        {
            Response.Headers["Content-Type"] = "text/event-stream";
            Response.Headers["Cache-Control"] = "no-cache";
            Response.Headers["Connection"] = "keep-alive";
            Response.Headers["X-Accel-Buffering"] = "no";

            var ct = HttpContext.RequestAborted;
            var sessionId = Guid.NewGuid().ToString("N");

            await WriteSse(SseEvent.Message("session_created", new { sessionId }), ct);

            var session = _sessions.Create(sessionId);
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(
                ct, session.Cts.Token);
            ct = linkedCts.Token;

            session.ProjectName = req.ProjectName;
            session.ProjectSettings = req.ProjectSettings;

            try
            {
                var isCharacterOnly = string.IsNullOrEmpty(req.ProjectName) && !string.IsNullOrEmpty(req.CharacterId);

                SseWriter sse = async (type, data, token) =>
                {
                    await WriteSse(SseEvent.Message(type, data), token);
                };

                if (isCharacterOnly)
                {
                    await _characterChat.RunAsync(req, session, sse, ct);
                }
                else
                {
                    await _projectChat.RunAsync(req, session, sse, ct);
                }

                _sessions.Remove(sessionId);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Chat error");
                try { await WriteSse(SseEvent.Error(ex.Message), ct); } catch { }
            }
            finally
            {
                try
                {
                    await WriteSse(SseEvent.Done(), ct);
                    await Response.Body.FlushAsync(ct);
                }
                catch { }
            }
        }

        [HttpPost("/api/chat/respond")]
        public IActionResult Respond([FromBody] ChatRespondRequest req)
        {
            var session = _sessions.Get(req.SessionId);
            if (session == null)
                return NotFound(new { error = "Session not found" });

            if (session.WaitingForInput && session.InputTcs != null)
            {
                session.InputTcs.TrySetResult(req.Value);
                return Ok(new { status = "resolved" });
            }

            return Ok(new { status = "no_pending_input" });
        }



        [HttpPost("/api/chat/abort")]
        public IActionResult Abort([FromBody] AbortRequest req)
        {
            var session = _sessions.Get(req.SessionId);
            if (session != null)
            {
                session.Cts.Cancel();
                if (session.InputTcs != null)
                    session.InputTcs.TrySetCanceled();
                _sessions.Remove(req.SessionId);
            }
            return Ok();
        }

        private async Task WriteSse(SseEvent evt, CancellationToken ct)
        {
            await Response.WriteAsync(evt.Format(), ct);
            await Response.Body.FlushAsync(ct);
        }
    }

    public class AbortRequest
    {
        public string SessionId { get; set; }
    }
}
