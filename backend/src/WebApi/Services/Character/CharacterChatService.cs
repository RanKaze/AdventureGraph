using WebApi.Models;
using CharacterData = AdventureGraph.Shared.Models.Character.Character;

namespace WebApi.Services.Character
{
    public class CharacterChatService : ChatService
    {
        public CharacterChatService(
            ILogger<CharacterChatService> logger,
            LLMClient llm,
            ToolService toolService,
            CharacterService characterService)
            : base(logger, llm, toolService, characterService)
        {
        }

        public async Task RunAsync(
            ChatRequest req, ChatSession session, SseWriter sse, CancellationToken ct)
        {
            if (string.IsNullOrEmpty(req.CharacterId))
            {
                await sse("error", new { error = "Character not found" }, ct);
                return;
            }

            var character = await CharacterService.GetCharacterById(req.CharacterId);
            if (character == null)
            {
                await sse("error", new { error = "Character not found" }, ct);
                return;
            }

            var newNode = CreateMemoryNode(character, req.UserMessage);
            await sse("node_created", new { nodeId = newNode.Id }, ct);
            await CharacterService.UpdateCharacter(req.CharacterId, character);
            await sse("message_saved", new { role = "user", content = req.UserMessage }, ct);

            var llmMessages = BuildMessages(
                new List<object>(), req.ProjectSettings?.SystemPrompt, character, req.AnchorNodeId);

            await RunChatLoopAsync(req, session, sse, llmMessages, character, req.CharacterId, null, ct);
        }
    }
}
