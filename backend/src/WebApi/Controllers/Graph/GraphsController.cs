using Microsoft.AspNetCore.Mvc;
using WebApi.Services.Graph;
using WebApi.Services.Character;
using AdventureGraph.Shared.Models.Graph;
using System.Net;

namespace WebApi.Controllers.Graph
{
    [ApiController]
    [Route("/api/graphs")]
    public class GraphsController : ControllerBase
    {
        private readonly GraphNodeService _graphNodeService;
        private readonly CharacterService _characterService;

        public GraphsController(GraphNodeService graphNodeService, CharacterService characterService)
        {
            _graphNodeService = graphNodeService;
            _characterService = characterService;
        }

        [HttpGet("node-types")]
        public IActionResult GetNodeTypes()
        {
            return Ok(GraphNodeService.GetAvailableNodeTypes());
        }

        [HttpGet("types/{typeName}/fields")]
        public IActionResult GetTypeFields(string typeName)
        {
            var type = GraphNodeService.ResolveType(typeName);
            if (type == null) return NotFound();
            var fields = GraphNodeService.DiscoverFieldPaths(type);
            return Ok(fields);
        }

        [HttpGet("type-compatibility")]
        public IActionResult GetTypeCompatibility()
        {
            return Ok(GraphNodeService.GetTypeCompatibilityMatrix());
        }

        [HttpGet]
        public async Task<IActionResult> ListGraphs()
        {
            return Ok(await _graphNodeService.ListGraphs());
        }

        [HttpPost("{graphName}")]
        public async Task<IActionResult> CreateGraph(string graphName)
        {
            var decodedName = WebUtility.UrlDecode(graphName);
            var data = await _graphNodeService.CreateGraph(decodedName);
            return Ok(data);
        }

        [HttpGet("{graphName}")]
        public async Task<IActionResult> GetGraph(string graphName)
        {
            var decodedName = WebUtility.UrlDecode(graphName);
            var data = await _graphNodeService.GetGraph(decodedName);
            if (data == null) return NotFound();
            return Ok(data);
        }

        [HttpDelete("{graphName}")]
        public async Task<IActionResult> DeleteGraph(string graphName)
        {
            var decodedName = WebUtility.UrlDecode(graphName);
            var success = await _graphNodeService.DeleteGraph(decodedName);
            if (!success) return NotFound();
            return Ok();
        }

        [HttpPut("{graphName}")]
        public async Task<IActionResult> SaveGraph(string graphName, [FromBody] SaveGraphRequest req)
        {
            var decodedName = WebUtility.UrlDecode(graphName);
            var data = new GraphSetting
            {
                GraphNodes = req.GraphNodes ?? new Dictionary<string, GraphNodeEntity>(),
                GraphEdges = req.GraphEdges ?? new List<GraphEdgeEntity>(),
                GraphParameterOrder = req.GraphParameterOrder ?? new List<string>()
            };
            var result = await _graphNodeService.SaveGraph(decodedName, data);
            if (result == null) return NotFound();
            return Ok(result);
        }

        [HttpPost("{graphName}/parameters")]
        public async Task<IActionResult> UpdateGraphParameter(string graphName, [FromBody] UpdateGraphParameterRequest req)
        {
            var decodedName = WebUtility.UrlDecode(graphName);
            var result = await _graphNodeService.UpdateGraphNodeProperty(decodedName, req.NodeId, req.AttrName, req.Value);
            if (result == null) return NotFound();
            return Ok(result);
        }

        [HttpPost("{graphName}/compute-dynamic-ports")]
        public async Task<IActionResult> ComputeDynamicPorts(string graphName, [FromBody] SaveGraphRequest req)
        {
            var decodedName = WebUtility.UrlDecode(graphName);
            var data = new GraphSetting
            {
                GraphNodes = req.GraphNodes ?? new Dictionary<string, GraphNodeEntity>(),
                GraphEdges = req.GraphEdges ?? new List<GraphEdgeEntity>()
            };
            var result = await _graphNodeService.ComputeDynamicPortsPreview(decodedName, data);
            var graphNodes = new Dictionary<string, object>();
            foreach (var kv in result)
            {
                graphNodes[kv.Key] = new { dynamicPorts = kv.Value };
            }
            return Ok(new { graphNodes });
        }
    }

    public class SaveGraphRequest
    {
        public Dictionary<string, GraphNodeEntity> GraphNodes { get; set; }
        public List<GraphEdgeEntity> GraphEdges { get; set; }
        public List<string> GraphParameterOrder { get; set; }
    }

    public class UpdateGraphParameterRequest
    {
        public string NodeId { get; set; }
        public string AttrName { get; set; }
        public object Value { get; set; }
    }
}
