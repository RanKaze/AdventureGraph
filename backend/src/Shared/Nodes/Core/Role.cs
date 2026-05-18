using System.Text.Json;
using System.Text.Json.Serialization;

namespace AdventureGraph.Shared.Nodes.Core
{
    public class CamelCaseStringEnumConverter : JsonStringEnumConverter
    {
        public CamelCaseStringEnumConverter() : base(JsonNamingPolicy.CamelCase) { }
    }

    [JsonConverter(typeof(CamelCaseStringEnumConverter))]
    public enum Role
    {
        Assistant,
        User,
        Tool,
        System,
        Function,
        Developer,
        Human,
        Ai
    }
}
