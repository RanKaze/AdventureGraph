using Microsoft.AspNetCore.Mvc;
using WebApi.Services.Character;
using CharacterData = AdventureGraph.Shared.Models.Character.Character;

namespace WebApi.Controllers.Character
{
    [ApiController]
    [Route("/api/characters")]
    public class CharactersController : ControllerBase
    {
        private readonly CharacterService _characterService;
        private readonly AvatarService _avatarService;

        public CharactersController(CharacterService characterService, AvatarService avatarService)
        {
            _characterService = characterService;
            _avatarService = avatarService;
        }

        [HttpGet]
        public async Task<IActionResult> List()
        {
            var characters = await _characterService.ListCharacters();
            return Ok(characters);
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CharacterData character)
        {
            var result = await _characterService.CreateCharacter(character);
            return Ok(result);
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> Update(string id, [FromBody] CharacterData character)
        {
            var result = await _characterService.UpdateCharacter(id, character);
            if (result == null) return NotFound();
            return Ok(result);
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(string id)
        {
            var success = await _characterService.DeleteCharacter(id);
            if (!success) return NotFound();
            return Ok();
        }

        [HttpPost("{id}/init")]
        public async Task<IActionResult> Init(string id)
        {
            var result = await _characterService.InitCharacter(id);
            if (result == null) return NotFound();
            return Ok(result);
        }

        [HttpPost("{id}/avatar")]
        public async Task<IActionResult> UploadAvatar(string id, IFormFile file)
        {
            if (file == null || file.Length == 0)
                return BadRequest("No file provided");

            using var ms = new MemoryStream();
            await file.CopyToAsync(ms);
            var bytes = ms.ToArray();
            var base64 = $"data:{file.ContentType};base64,{Convert.ToBase64String(bytes)}";
            var url = await _avatarService.SaveAvatar(base64);

            return Ok(new { url });
        }

        [HttpPost("{id}/nodes/{nodeId}/select")]
        public async Task<IActionResult> SelectNode(string id, string nodeId)
        {
            var result = await _characterService.SelectNode(id, nodeId);
            if (result == null) return NotFound();
            return Ok(result);
        }

        [HttpDelete("{id}/nodes/{nodeId}")]
        public async Task<IActionResult> DeleteNode(string id, string nodeId)
        {
            var result = await _characterService.DeleteNode(id, nodeId);
            if (result == null) return NotFound();
            return Ok(result);
        }
    }
}
