using AdventureGraph.Shared;
using Message = AdventureGraph.Shared.Models.Common.Message;
using CharacterModel = AdventureGraph.Shared.Models.Character.Character;
using CharacterNodeModel = AdventureGraph.Shared.Models.Character.CharacterNode;

namespace WebApi.Services.Character
{
    public class CharacterService
    {
        private readonly string _charactersDir;
        private readonly AvatarService _avatarService;

        public CharacterService(string charactersDir, AvatarService avatarService)
        {
            _charactersDir = charactersDir;
            Directory.CreateDirectory(_charactersDir);
            _avatarService = avatarService;
        }

        private string CharacterPath(string id) =>
            Path.Combine(_charactersDir, id + ".json");

        private CharacterModel? ReadCharacter(string id)
        {
            var path = CharacterPath(id);
            if (!File.Exists(path)) return null;
            var c = JsonHelper.Deserialize<CharacterModel>(File.ReadAllText(path));
            return c;
        }

        private void WriteCharacter(CharacterModel character)
        {
            File.WriteAllText(CharacterPath(character.Id), JsonHelper.Serialize(character));
        }

        private void DeleteCharacterFile(string id)
        {
            var path = CharacterPath(id);
            if (File.Exists(path)) File.Delete(path);
        }

        public async Task<List<CharacterModel>> ListCharacters()
        {
            var files = Directory.GetFiles(_charactersDir, "*.json");
            var chars = files.Select(f =>
            {
                var c = JsonHelper.Deserialize<CharacterModel>(File.ReadAllText(f));
                return c;
            }).OrderBy(c => c.Name).ToList();
            return await Task.FromResult(chars);
        }

        public async Task<CharacterModel?> GetCharacterById(string id)
        {
            return await Task.FromResult(ReadCharacter(id));
        }

        public async Task<CharacterModel> CreateCharacter(CharacterModel character)
        {
            character.Id = Guid.NewGuid().ToString("N").Substring(0, 8);
            await ProcessImage(character);
            WriteCharacter(character);
            return character;
        }

        public async Task<CharacterModel?> UpdateCharacter(string entityId, CharacterModel character)
        {
            var existing = ReadCharacter(entityId);
            if (existing == null) return null;

            await ProcessImage(character);
            character.Id = entityId;
            WriteCharacter(character);
            return character;
        }

        private async Task ProcessImage(CharacterModel character)
        {
            if (string.IsNullOrEmpty(character.ImageBase64)) return;
            if (character.ImageBase64.StartsWith("data:image/"))
                character.ImageBase64 = await _avatarService.SaveAvatar(character.ImageBase64);
        }

        public async Task<bool> DeleteCharacter(string entityId)
        {
            var existing = ReadCharacter(entityId);
            if (existing == null) return false;
            DeleteCharacterFile(entityId);
            return await Task.FromResult(true);
        }

        public async Task<CharacterModel?> InitCharacter(string entityId)
        {
            var character = ReadCharacter(entityId);
            if (character == null) return null;

            character.Initialized = true;
            var rootId = Guid.NewGuid().ToString("N").Substring(0, 8);
            character.Nodes ??= new Dictionary<string, CharacterNodeModel>();
            character.Nodes[rootId] = new CharacterNodeModel
            {
                Id = rootId,
                ParentId = null,
                Label = "Root",
                Messages = new List<Message>(),
                CreatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            };
            WriteCharacter(character);
            return character;
        }

        public async Task<CharacterModel?> CreateNode(string entityId, string parentId)
        {
            var character = ReadCharacter(entityId);
            if (character == null) return null;

            var nodeId = Guid.NewGuid().ToString("N").Substring(0, 8);
            var node = new CharacterNodeModel
            {
                Id = nodeId,
                ParentId = parentId,
                Label = nodeId,
                Messages = new List<Message>(),
                CreatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            };
            character.Nodes ??= new Dictionary<string, CharacterNodeModel>();
            character.Nodes[nodeId] = node;

            WriteCharacter(character);
            return character;
        }

        public async Task<CharacterModel?> SelectNode(string entityId, string nodeId)
        {
            var character = ReadCharacter(entityId);
            if (character == null) return null;
            if (character.Nodes == null || !character.Nodes.ContainsKey(nodeId)) return null;
            return character;
        }

        public async Task<CharacterModel?> DeleteNode(string entityId, string nodeId)
        {
            var character = ReadCharacter(entityId);
            if (character == null) return null;
            if (character.Nodes == null) return character;

            var rootNodes = character.Nodes.Values.Where(n => string.IsNullOrEmpty(n.ParentId)).ToList();
            if (rootNodes.Count == 1 && rootNodes[0].Id == nodeId) return character;
            if (!character.Nodes.ContainsKey(nodeId)) return character;

            var toDelete = new HashSet<string>();
            var queue = new Queue<string>();
            queue.Enqueue(nodeId);
            while (queue.Count > 0)
            {
                var id = queue.Dequeue();
                toDelete.Add(id);
                foreach (var (nid, n) in character.Nodes)
                    if (n.ParentId == id) queue.Enqueue(nid);
            }
            foreach (var id in toDelete)
                character.Nodes.Remove(id);
            WriteCharacter(character);
            return character;
        }

        private static string? GetRootNodeId(CharacterModel character)
        {
            if (character.Nodes == null || character.Nodes.Count == 0) return null;
            var root = character.Nodes.Values.FirstOrDefault(n => string.IsNullOrEmpty(n.ParentId));
            return root?.Id;
        }

        public async Task<CharacterModel?> AppendMessage(string entityId, string role, string content, string? reasoning = null)
        {
            var character = ReadCharacter(entityId);
            if (character == null) return null;
            var currentNodeId = GetRootNodeId(character);
            if (string.IsNullOrEmpty(currentNodeId) || !character.Nodes.ContainsKey(currentNodeId))
                return character;

            role = role?.ToLowerInvariant();

            if (role == "user")
            {
                character.Nodes[currentNodeId].UserMessage = content;
            }
            else
            {
                var msg = new Message
                {
                    Id = Guid.NewGuid().ToString("N").Substring(0, 8),
                    Role = role,
                    Content = content,
                    Reasoning = reasoning
                };
                character.Nodes[currentNodeId].Messages.Add(msg);
            }

            WriteCharacter(character);
            return character;
        }

        public async Task<CharacterModel?> AppendMessageToNode(string entityId, string nodeId, string role, string content, string? reasoning = null)
        {
            var character = ReadCharacter(entityId);
            if (character == null) return null;
            if (character.Nodes == null || !character.Nodes.ContainsKey(nodeId))
                return character;

            role = role?.ToLowerInvariant();

            if (role == "user")
            {
                character.Nodes[nodeId].UserMessage = content;
            }
            else
            {
                var msg = new Message
                {
                    Id = Guid.NewGuid().ToString("N").Substring(0, 8),
                    Role = role,
                    Content = content,
                    Reasoning = reasoning
                };
                character.Nodes[nodeId].Messages.Add(msg);
            }

            WriteCharacter(character);
            return character;
        }
    }
}
