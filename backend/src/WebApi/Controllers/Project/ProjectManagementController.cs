using System;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using WebApi.Models;
using WebApi.Services;
using WebApi.Services.Graph;
using WebApi.Services.Project;
using AdventureGraph.Shared.Models.Graph;
using AdventureGraph.Shared.Models.Project;
using AdventureGraph.Shared.Nodes;
using AdventureGraph.Shared.Nodes.Core;
using ProjectData = AdventureGraph.Shared.Models.Project.ProjectData;

namespace WebApi.Controllers.Project
{
    [ApiController]
    [Route("/api/projects")]
    public class ProjectManagementController : ControllerBase
    {
        private readonly ProjectService _projectService;
        private readonly LLMClient _llm;
        private readonly GraphNodeService _graphNodeService;
        private readonly WebApi.Services.Character.CharacterService _characterService;

        public ProjectManagementController(
            ProjectService projectService,
            LLMClient llm,
            GraphNodeService graphNodeService,
            WebApi.Services.Character.CharacterService characterService)
        {
            _projectService = projectService;
            _llm = llm;
            _graphNodeService = graphNodeService;
            _characterService = characterService;
        }

        [HttpGet]
        public async Task<IActionResult> List()
        {
            var names = await _projectService.ListProjects();
            return Ok(names);
        }

        [HttpGet("{name}")]
        public async Task<IActionResult> Get(string name)
        {
            var data = await _projectService.GetProject(name);
            if (data == null) return NotFound();
            return Ok(data);
        }

        [HttpPost("{name}")]
        public async Task<IActionResult> Create(string name)
        {
            var data = await _projectService.CreateProject(name);
            return Ok(data);
        }

        [HttpDelete("{name}")]
        public async Task<IActionResult> Delete(string name)
        {
            var success = await _projectService.DeleteProject(name);
            if (!success) return NotFound();
            return Ok(true);
        }

        [HttpPut("{name}/settings")]
        public async Task<IActionResult> UpdateSettings(string name, [FromBody] JsonElement settings)
        {
            var data = await _projectService.UpdateProjectSettings(name, settings);
            if (data == null) return NotFound();
            return Ok(data);
        }

        [HttpPost("{name}/nodes/{nodeId}/active")]
        public async Task<IActionResult> SetActiveNode(string name, string nodeId)
        {
            var data = await _projectService.SetActiveNode(name, nodeId);
            if (data == null) return NotFound();
            return Ok(data);
        }

        [HttpPost("{name}/nodes/{parentId}/children")]
        public async Task<IActionResult> CreateChildNode(string name, string parentId)
        {
            var data = await _projectService.CreateChildNode(name, parentId);
            if (data == null) return NotFound();
            return Ok(data);
        }

        [HttpDelete("{name}/nodes/{nodeId}")]
        public async Task<IActionResult> DeleteNode(string name, string nodeId)
        {
            var data = await _projectService.DeleteNode(name, nodeId);
            return Ok(data);
        }

        [HttpGet("{name}/nodes/{nodeId}/children")]
        public async Task<IActionResult> GetChildren(string name, string nodeId)
        {
            var data = await _projectService.GetProject(name);
            if (data == null) return NotFound();
            var children = ProjectService.GetChildren(data, nodeId);
            return Ok(children);
        }

        [HttpGet("{name}/nodes/{nodeId}/context")]
        public async Task<IActionResult> GetContext(string name, string nodeId)
        {
            var data = await _projectService.GetProject(name);
            if (data == null) return NotFound();
            var messages = ProjectService.GetContextMessages(data, nodeId);
            return Ok(messages);
        }

        [HttpPost("{name}/nodes/{nodeId}/messages")]
        public async Task<IActionResult> AppendMessage(
            string name,
            string nodeId,
            [FromBody] AppendMessageRequest req)
        {
            var data = await _projectService.AppendMessage(name, nodeId, req.Role, req.Content, req.Reasoning);
            if (data == null) return NotFound();
            return Ok(data);
        }

        [HttpPost("{name}/messages/{messageId}/rollback")]
        public async Task<IActionResult> RollbackMessage(string name, string messageId)
        {
            var data = await _projectService.RollbackMessage(name, messageId);
            if (data == null) return NotFound();
            return Ok(data);
        }

        [HttpGet("{name}/full")]
        public async Task<IActionResult> GetFull(string name)
        {
            var data = await _projectService.GetProject(name);
            if (data == null) return NotFound();
            return Ok(data);
        }

        [HttpPut("{name}/full")]
        public async Task<IActionResult> SaveFull(string name, [FromBody] ProjectData data)
        {
            var success = await _projectService.SaveProject(name, data);
            if (!success) return NotFound();
            return Ok(data);
        }

        [HttpPost("{projectName}/chat")]
        public async Task<IActionResult> OnProjectChat(string projectName, [FromBody] ProjectChatRequest req)
        {
            var projectData = await _projectService.GetProject(projectName);
            if (projectData == null) return NotFound(new { error = "Project not found" });

            projectData = await _projectService.AppendMessage(projectName, projectData.ProjectActiveNodeId, "user", req.Prompt);
            if (projectData == null) return StatusCode(500, new { error = "Failed to save message" });

            var responseContent = "Message saved";
            projectData = await _projectService.AppendMessage(projectName, projectData.ProjectActiveNodeId, "assistant", responseContent);
            await _projectService.SaveProject(projectName, projectData);

            return Ok(new { content = responseContent, nodeId = projectData.ProjectActiveNodeId });
        }

        /// <summary>
        /// Graph Execution Runtime:
        /// Execute the project's selected graph with SSE streaming output.
        /// </summary>
        [HttpPost("{name}/execute")]
        public async Task ExecuteProjectGraph(string name, [FromBody] ExecuteProjectGraphRequest req)
        {
            Response.Headers["Content-Type"] = "text/event-stream";
            Response.Headers["Cache-Control"] = "no-cache";
            Response.Headers["Connection"] = "keep-alive";
            Response.Headers["X-Accel-Buffering"] = "no";

            var ct = HttpContext.RequestAborted;

            async Task WriteSse(SseEvent evt, CancellationToken token)
            {
                await Response.WriteAsync(evt.Format(), token);
                await Response.Body.FlushAsync(token);
            }

            var projectData = await _projectService.GetProject(name);
            if (projectData == null)
            {
                await WriteSse(SseEvent.Error("Project not found"), ct);
                return;
            }

            var graphName = projectData.ProjectSettings?.ProjectGraph;
            if (string.IsNullOrEmpty(graphName))
            {
                await WriteSse(SseEvent.Error("No graph selected for this project"), ct);
                return;
            }

            var graphData = await _graphNodeService.GetGraph(graphName);
            if (graphData == null)
            {
                await WriteSse(SseEvent.Error("Graph not found"), ct);
                return;
            }

            var context = new GraphExecutionContext
            {
                GraphSetting = graphData,
                ProjectData = projectData,
                ProjectSettings = projectData.ProjectSettings,
                CancellationToken = ct,
                ServiceProvider = HttpContext.RequestServices,
                LlmClient = _llm,
                CharacterService = _characterService,
                ProjectService = _projectService,
                ProjectName = name,
                OnStream = async (type, data, token) =>
                {
                    await WriteSse(SseEvent.Message(type, data), token);
                }
            };

            context.Variables["project_name"] = name;

            await WriteSse(SseEvent.Message("execution_started", new { projectName = name, graphName }), ct);

            var executor = new GraphExecutor();
            try
            {
                await executor.ExecuteAsync(graphData, context);
                await WriteSse(SseEvent.Done(), ct);
            }
            catch (Exception ex)
            {
                await WriteSse(SseEvent.Message("error", new { error = ex.Message }), ct);
            }
        }

    }
}

public class ProjectChatRequest
{
    public string Prompt { get; set; }
    public string Url { get; set; }
    public string Key { get; set; }
    public string Model { get; set; }
}

public class ExecuteProjectGraphRequest
{
}

public class AppendMessageRequest
{
    public string Role { get; set; }
    public string Content { get; set; }
    public string Reasoning { get; set; }
}
