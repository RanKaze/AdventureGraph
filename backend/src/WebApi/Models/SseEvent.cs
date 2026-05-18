using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace WebApi.Models
{
    public class SseEvent
    {
        public string Type { get; set; }
        public string Data { get; set; }

        public string Format()
        {
            return $"event: {Type}\ndata: {Data}\n\n";
        }

        public static SseEvent Message(string type, object data)
        {
            return new SseEvent
            {
                Type = "message",
                Data = JsonSerializer.Serialize(new { type, data }, JsonContext.Options)
            };
        }

        public static SseEvent Done()
        {
            return new SseEvent
            {
                Type = "done",
                Data = "{}"
            };
        }

        public static SseEvent Error(string message)
        {
            return new SseEvent
            {
                Type = "error",
                Data = JsonSerializer.Serialize(new { error = message }, JsonContext.Options)
            };
        }
    }

    internal static class JsonContext
    {
        public static readonly JsonSerializerOptions Options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = false,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
        };
    }
}
