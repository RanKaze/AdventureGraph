using Microsoft.AspNetCore.Mvc;

namespace WebApi.Controllers
{
    [ApiController]
    [Route("api/configs")]
    public class ConfigsController : ControllerBase
    {
        private readonly string _configsDir;

        public ConfigsController(string configsDir)
        {
            _configsDir = configsDir;
            Directory.CreateDirectory(_configsDir);
        }

        private string ConfigPath(string name)
        {
            var invalid = Path.GetInvalidFileNameChars();
            var chars = name.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
                if (Array.IndexOf(invalid, chars[i]) >= 0) chars[i] = '_';
            return Path.Combine(_configsDir, new string(chars) + ".config");
        }

        [HttpGet]
        public async Task<IActionResult> List()
        {
            var files = Directory.GetFiles(_configsDir, "*.config");
            var names = files.Select(Path.GetFileNameWithoutExtension!)
                             .OrderBy(n => n)
                             .ToList();
            return Ok(await Task.FromResult(names));
        }

        [HttpGet("{name}")]
        public async Task<IActionResult> Get(string name)
        {
            var path = ConfigPath(name);
            if (!System.IO.File.Exists(path)) return NotFound();
            return Ok(await System.IO.File.ReadAllTextAsync(path));
        }

        [HttpPost("{name}")]
        public async Task<IActionResult> Save(string name)
        {
            string body;
            using (var reader = new StreamReader(Request.Body))
                body = await reader.ReadToEndAsync();

            System.IO.File.WriteAllText(ConfigPath(name), body);
            return Ok(true);
        }

        [HttpDelete("{name}")]
        public async Task<IActionResult> Delete(string name)
        {
            var path = ConfigPath(name);
            if (!System.IO.File.Exists(path)) return NotFound();
            System.IO.File.Delete(path);
            return Ok(true);
        }
    }
}
