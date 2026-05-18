using AdventureGraph.Shared;
using AdventureGraph.Shared.Models.Common;
using Message = AdventureGraph.Shared.Models.Common.Message;
using ProjectData = AdventureGraph.Shared.Models.Project.ProjectData;
using ProjectSettings = AdventureGraph.Shared.Models.Project.ProjectSettings;
using TreeNode = AdventureGraph.Shared.Models.Project.TreeNode;
using BubbleData = AdventureGraph.Shared.Models.Project.BubbleData;
using Role = AdventureGraph.Shared.Nodes.Core.Role;

namespace WebApi.Services.Project
{
    public class ProjectService
    {
        private readonly string _projectsDir;

        public ProjectService(string projectsDir)
        {
            _projectsDir = projectsDir;
            Directory.CreateDirectory(_projectsDir);
        }

        private string ProjectPath(string name)
        {
            var invalid = System.IO.Path.GetInvalidFileNameChars();
            var chars = name.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
                if (Array.IndexOf(invalid, chars[i]) >= 0) chars[i] = '_';
            return System.IO.Path.Combine(_projectsDir, new string(chars) + ".json");
        }

        private ProjectData? ReadProject(string name)
        {
            var path = ProjectPath(name);
            if (!File.Exists(path)) return null;
            return JsonHelper.Deserialize<ProjectData>(File.ReadAllText(path));
        }

        private void WriteProject(string name, ProjectData data)
        {
            var path = ProjectPath(name);
            var json = JsonHelper.Serialize(data);
            File.WriteAllText(path, json);
            Console.WriteLine($"[ProjectService] WriteProject '{name}' -> {path} ({json.Length} bytes, {data.Nodes?.Count ?? 0} nodes)");
        }

        public async Task<List<string>> ListProjects()
        {
            var files = Directory.GetFiles(_projectsDir, "*.json");
            return await Task.FromResult(
                files.Select(System.IO.Path.GetFileNameWithoutExtension!)
                     .OrderBy(n => n)
                     .ToList());
        }

        public async Task<ProjectData?> GetProject(string name)
        {
            return await Task.FromResult(ReadProject(name));
        }

        public async Task<ProjectData> CreateProject(string name)
        {
            var existing = ReadProject(name);
            if (existing != null) return existing;

            var rootId = Guid.NewGuid().ToString("N").Substring(0, 8);
            var rootNode = new TreeNode
            {
                Id = rootId,
                ParentId = null,
                Label = rootId,
                Messages = new List<Message>(),
                CreatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            };
            var data = new ProjectData
            {
                RootId = rootId,
                Nodes = new Dictionary<string, TreeNode> { [rootId] = rootNode },
                ProjectActiveNodeId = rootId
            };

            WriteProject(name, data);
            return data;
        }

        public async Task<bool> SaveProject(string name, ProjectData data)
        {
            var path = ProjectPath(name);
            if (!File.Exists(path)) return false;
            File.WriteAllText(path, JsonHelper.Serialize(data));
            return await Task.FromResult(true);
        }

        public async Task<bool> DeleteProject(string name)
        {
            var path = ProjectPath(name);
            if (!File.Exists(path)) return false;
            File.Delete(path);
            return await Task.FromResult(true);
        }

        public async Task<ProjectData?> SetActiveNode(string name, string nodeId)
        {
            var data = ReadProject(name);
            if (data == null || !data.Nodes.ContainsKey(nodeId)) return null;
            data.ProjectActiveNodeId = nodeId;
            WriteProject(name, data);
            return data;
        }

        public async Task<ProjectData?> CreateChildNode(string name, string parentId)
        {
            var data = ReadProject(name);
            if (data == null || !data.Nodes.ContainsKey(parentId)) return null;

            var newNode = new TreeNode
            {
                Id = Guid.NewGuid().ToString("N").Substring(0, 8),
                ParentId = parentId,
                Label = Guid.NewGuid().ToString("N").Substring(0, 8),
                Messages = new List<Message>(),
                CreatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            };
            data.Nodes[newNode.Id] = newNode;
            data.ProjectActiveNodeId = newNode.Id;
            WriteProject(name, data);
            return data;
        }

        public async Task<ProjectData?> AppendMessage(string name, string nodeId, string role, string content, string? reasoning = null, string? characterId = null)
        {
            Console.WriteLine($"[ProjectService] AppendMessage '{name}' nodeId={nodeId} role={role} contentLen={content?.Length ?? 0}");
            var data = ReadProject(name);
            if (data == null || !data.Nodes.ContainsKey(nodeId)) return null;

            role = role?.ToLowerInvariant();

            if (role == "user")
            {
                data.Nodes[nodeId].UserMessage = content;
            }
            else
            {
                data.Nodes[nodeId].Messages ??= new List<Message>();
                var msg = new Message
                {
                    Id = Guid.NewGuid().ToString("N").Substring(0, 8),
                    Role = role,
                    Content = content,
                    Reasoning = reasoning,
                    CharacterId = characterId
                };
                data.Nodes[nodeId].Messages.Add(msg);
            }
            WriteProject(name, data);
            return data;
        }

        public async Task<ProjectData?> AddBubble(string name, string nodeId, string bubbleId, string bubbleName, Role role, string content)
        {
            Console.WriteLine($"[ProjectService] AddBubble '{name}' nodeId={nodeId} bubbleId={bubbleId} name={bubbleName} role={role} contentLen={content?.Length ?? 0}");
            var data = ReadProject(name);
            if (data == null || !data.Nodes.ContainsKey(nodeId)) return null;

            var node = data.Nodes[nodeId];
            node.Bubbles ??= new List<BubbleData>();
            node.Bubbles.Add(new BubbleData
            {
                Id = bubbleId,
                Name = bubbleName,
                Role = role,
                Content = content,
                CreatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            });
            WriteProject(name, data);
            return data;
        }

        public async Task<ProjectData?> DeleteNode(string name, string nodeId)
        {
            var data = ReadProject(name);
            if (data == null || !data.Nodes.ContainsKey(nodeId)) return data;

            var toDelete = new HashSet<string>();
            var queue = new Queue<string>();
            queue.Enqueue(nodeId);
            while (queue.Count > 0)
            {
                var id = queue.Dequeue();
                toDelete.Add(id);
                foreach (var (nid, node) in data.Nodes)
                    if (node.ParentId == id) queue.Enqueue(nid);
            }
            foreach (var id in toDelete)
                data.Nodes.Remove(id);

            if (data.ProjectActiveNodeId == nodeId || !data.Nodes.ContainsKey(data.ProjectActiveNodeId))
                data.ProjectActiveNodeId = data.RootId;

            WriteProject(name, data);
            return data;
        }

        public static List<object> GetContextMessages(ProjectData data, string nodeId)
        {
            if (data == null || !data.Nodes.ContainsKey(nodeId))
                return new List<object>();

            var path = new List<TreeNode>();
            var current = data.Nodes[nodeId];
            while (current != null)
            {
                path.Insert(0, current);
                current = !string.IsNullOrEmpty(current.ParentId) && data.Nodes.ContainsKey(current.ParentId)
                    ? data.Nodes[current.ParentId] : null;
            }

            var messages = new List<object>();
            foreach (var node in path)
            {
                if (!string.IsNullOrEmpty(node.UserMessage))
                    messages.Add(new { id = node.Id + "-user", role = "user", content = node.UserMessage });
                foreach (var msg in node.Messages)
                {
                    var displayContent = msg.Content;
                    if (msg.Blocks != null && msg.Blocks.Count > 0)
                        displayContent = string.Join("", msg.Blocks.Select(b => b.Modify?.Content ?? b.Text ?? ""));
                    messages.Add(new { id = msg.Id, role = msg.Role?.ToLower(), content = displayContent, reasoning = msg.Reasoning, characterId = msg.CharacterId, blocks = msg.Blocks });
                }
            }
            return messages;
        }

        public static List<TreeNode> GetChildren(ProjectData data, string nodeId)
        {
            return data.Nodes.Values.Where(n => n.ParentId == nodeId).OrderBy(n => n.CreatedAt).ToList();
        }

        public static (string nodeId, int messageIndex)? FindMessageLocation(ProjectData data, string messageId)
        {
            foreach (var (nid, node) in data.Nodes)
            {
                var idx = node.Messages.FindIndex(m => m.Id == messageId);
                if (idx != -1) return (nid, idx);
            }
            var match = System.Text.RegularExpressions.Regex.Match(messageId, @"^node-(.+)-msg-(\d+)$");
            if (match.Success && int.TryParse(match.Groups[2].Value, out var msgIdx) && data.Nodes.ContainsKey(match.Groups[1].Value))
                if (msgIdx >= 0 && msgIdx < data.Nodes[match.Groups[1].Value].Messages.Count)
                    return (match.Groups[1].Value, msgIdx);
            return null;
        }

        public async Task<TreeNode?> GetNode(string name, string nodeId)
        {
            var data = await GetProject(name);
            if (data == null) return null;
            return data.Nodes.TryGetValue(nodeId, out var node) ? node : null;
        }

        public async Task<ProjectData?> UpdateProjectSettings(string name, object settings)
        {
            var data = ReadProject(name);
            if (data == null) return null;
            var settingsJson = JsonHelper.Serialize(settings);
            data.ProjectSettings = JsonHelper.Deserialize<ProjectSettings>(settingsJson);
            WriteProject(name, data);
            return data;
        }

        public async Task<ProjectData?> RollbackMessage(string name, string messageId)
        {
            var data = ReadProject(name);
            if (data == null) return null;

            var location = FindMessageLocation(data, messageId);
            if (location == null) return null;

            var (nodeId, messageIndex) = location.Value;
            var msg = data.Nodes[nodeId].Messages[messageIndex];
            if (msg.Blocks == null || msg.Blocks.Count == 0) return data;

            var lastModify = msg.Blocks.Select(b => b.Modify).LastOrDefault(m => m != null);
            if (lastModify == null) return data;

            foreach (var block in msg.Blocks)
                if (block.Modify?.Id == lastModify.Id) block.Modify = null;

            var newBlocks = new List<StringBlock>();
            var start = 0;
            while (start < msg.Blocks.Count)
            {
                while (start < msg.Blocks.Count && msg.Blocks[start].Modify != null) start++;
                if (start >= msg.Blocks.Count) break;
                var end = start;
                while (end + 1 < msg.Blocks.Count && msg.Blocks[end + 1].Modify == null) end++;
                var mergedText = string.Join("", Enumerable.Range(start, end - start + 1).Select(i => msg.Blocks[i].Text));
                newBlocks.Add(new StringBlock { Text = mergedText, Modify = null });
                start = end + 1;
            }
            msg.Blocks = newBlocks;
            WriteProject(name, data);
            return data;
        }
    }
}
