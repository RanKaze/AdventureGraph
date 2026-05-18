using WebApi.Models;
using WebApi.Services.Character;
using CharacterData = AdventureGraph.Shared.Models.Character.Character;

namespace WebApi.Services.Project
{
    public class ProjectChatService : ChatService
    {
        private readonly ProjectService _projectService;

        public ProjectChatService(
            ILogger<ProjectChatService> logger,
            ProjectService projectService,
            LLMClient llm,
            ToolService toolService,
            CharacterService characterService)
            : base(logger, llm, toolService, characterService)
        {
            _projectService = projectService;
        }

        public async Task RunAsync(
            ChatRequest req, ChatSession session, SseWriter sse, CancellationToken ct)
        {
            var projectData = await _projectService.GetProject(req.ProjectName);
            if (projectData == null)
            {
                await sse("error", new { error = "Project not found" }, ct);
                return;
            }

            projectData = await _projectService.CreateChildNode(req.ProjectName, req.NodeId);
            if (projectData == null)
            {
                await sse("error", new { error = "Failed to create child node" }, ct);
                return;
            }

            var childId = projectData.ProjectActiveNodeId;
            session.NodeId = childId;
            await sse("node_created", new { nodeId = childId }, ct);

            CharacterData activeCharacter = null;
            string charDbId = null;
            var activeCharId = req.CharacterId;
            if (!string.IsNullOrEmpty(activeCharId))
            {
                activeCharacter = await CharacterService.GetCharacterById(activeCharId);
                charDbId = activeCharacter?.Id;
            }

            if (activeCharacter != null)
            {
                CreateMemoryNode(activeCharacter, req.UserMessage);
                await CharacterService.UpdateCharacter(charDbId, activeCharacter);
            }

            projectData = await _projectService.AppendMessage(req.ProjectName, childId, "user", req.UserMessage, characterId: activeCharacter?.Id);
            if (projectData == null)
            {
                await sse("error", new { error = "Failed to save message" }, ct);
                return;
            }
            await sse("message_saved", new { role = "user", content = req.UserMessage }, ct);

            var contextMessages = ProjectService.GetContextMessages(projectData, childId);
            var llmMessages = BuildMessages(contextMessages, req.ProjectSettings?.SystemPrompt, activeCharacter, req.AnchorNodeId);
            await _projectService.SaveProject(req.ProjectName, projectData);

            await RunChatLoopAsync(req, session, sse, llmMessages, activeCharacter, charDbId, childId, ct);
        }

        protected override async Task SaveAssistantMessage(ChatRequest req, string? childId, CharacterData? activeCharacter, string charDbId, string content, string reasoning)
        {
            if (childId != null && !string.IsNullOrEmpty(req.ProjectName))
            {
                await _projectService.AppendMessage(req.ProjectName, childId, "assistant", content, reasoning, characterId: activeCharacter?.Id);
            }
            if (!string.IsNullOrEmpty(charDbId))
            {
                await CharacterService.AppendMessage(charDbId, "assistant", content, reasoning);
            }
        }

        protected override ProjectService? GetProjectService() => _projectService;
    }
}
