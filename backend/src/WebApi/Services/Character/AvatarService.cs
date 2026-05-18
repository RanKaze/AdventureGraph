using System.Text.RegularExpressions;

namespace WebApi.Services.Character
{
    public class AvatarService
    {
        private readonly string _uploadsDir;

        public AvatarService(string uploadsDir)
        {
            _uploadsDir = uploadsDir;
        }

        public async Task<string> SaveAvatar(string base64DataUrl)
        {
            var match = Regex.Match(base64DataUrl, @"^data:image\/(\w+);base64,(.+)$");
            if (!match.Success)
                throw new ArgumentException("Invalid base64 image data URL");

            var ext = match.Groups[1].Value;
            var data = match.Groups[2].Value;
            var bytes = Convert.FromBase64String(data);

            var fileName = $"{Guid.NewGuid():N}.{ext}";
            var filePath = Path.Combine(_uploadsDir, fileName);

            await File.WriteAllBytesAsync(filePath, bytes);

            return $"/uploads/characters/{fileName}";
        }

        public void DeleteAvatar(string url)
        {
            if (string.IsNullOrEmpty(url)) return;
            var fileName = Path.GetFileName(url);
            var filePath = Path.Combine(_uploadsDir, fileName);
            if (File.Exists(filePath))
                File.Delete(filePath);
        }
    }
}
