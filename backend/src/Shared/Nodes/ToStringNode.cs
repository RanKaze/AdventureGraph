using System;
using System.Text.Json;
using AdventureGraph.Shared.Nodes.Core;

namespace AdventureGraph.Shared.Nodes
{
    public class ToStringNode : Node
    {
        public override string DefaultTitle => "To String";

        [In]
        public Connection<object> In => GetConnection<object>();

        [Out]
        public Connection<string> Out => GetConnection<string>();

        public override object GetValue(GraphExecutionContext context, string portName, int portIndex)
        {
            if (portName == "Out")
            {
                var input = In.Value;
                if (input == null)
                    return "";
                var inputType = input.GetType();
                if (IsSimpleValueType(inputType))
                    return input.ToString();
                return JsonSerializer.Serialize(input, JsonHelper.Options);
            }
            return GetDefaultPortValue(portName, portIndex);
        }

        private static bool IsSimpleValueType(Type t)
        {
            if (t.IsPrimitive) return true;
            if (t == typeof(string)) return true;
            if (t == typeof(decimal)) return true;
            if (t == typeof(DateTime)) return true;
            if (t == typeof(DateTimeOffset)) return true;
            if (t == typeof(TimeSpan)) return true;
            if (t == typeof(Guid)) return true;
            if (t.IsEnum) return true;
            return false;
        }
    }
}
