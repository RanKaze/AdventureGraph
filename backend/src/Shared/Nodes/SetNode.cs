using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AdventureGraph.Shared.Nodes.Core;

namespace AdventureGraph.Shared.Nodes
{
    public class SetNode : Node
    {
        public override string DefaultTitle => "Set";

        [In]
        public Connection<object> In => GetConnection<object>();

        [Property("Field Path")]
        public Property<FieldPath> FieldPath => GetProperty<FieldPath>();

        public override void PrepareDynamicConnections()
        {
            GetConnection<object>(name: "In");
            GetConnection<object>(name: "Value");
            GetConnection<object>(name: "Out");
        }

        public override IEnumerable<PortData> GetDynamicPorts(Dictionary<string, Type> connectionTypeMapping)
        {
            if (!connectionTypeMapping.TryGetValue("In", out var inType) || inType == null)
                yield break;

            var path = FieldPath.Value?.Path;
            if (string.IsNullOrEmpty(path))
                yield break;

            var valueType = ResolveFieldType(inType, path);
            if (valueType == null)
                yield break;

            yield return new PortData
            {
                PortName = "Value",
                PortIndex = 0,
                Direction = PortDirection.Input,
                Capacity = PortCapacity.Single,
                PortType = valueType
            };

            yield return new PortData
            {
                PortName = "Out",
                PortIndex = 0,
                Direction = PortDirection.Output,
                Capacity = PortCapacity.Single,
                PortType = inType
            };
        }

        public override object GetValue(GraphExecutionContext context, string portName, int portIndex)
        {
            if (portName == "Out")
            {
                var target = In.Value;
                var path = FieldPath.Value?.Path;
                var valueConn = GetConnection<object>(name: "Value");
                var newValue = valueConn.Value;

                Console.WriteLine($"[SetNode] {Entity?.Id} GetValue(Out) targetType={(target?.GetType().FullName ?? "null")} path='{path}' valueType={(newValue?.GetType().FullName ?? "null")}");

                if (target == null || string.IsNullOrEmpty(path))
                    return target;

                var copy = DeepClone(target);
                SetValueByPath(copy, path, newValue);
                return copy;
            }
            return GetDefaultPortValue(portName, portIndex);
        }

        private static object DeepClone(object obj)
        {
            if (obj == null) return null;
            try
            {
                var json = System.Text.Json.JsonSerializer.Serialize(obj);
                return System.Text.Json.JsonSerializer.Deserialize(json, obj.GetType());
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[SetNode] DeepClone failed for {obj.GetType().FullName}: {ex.Message}");
                return null;
            }
        }

        private static void SetValueByPath(object target, string path, object value)
        {
            if (target == null || string.IsNullOrEmpty(path)) return;
            var parts = path.Split('.');
            var current = target;
            for (int i = 0; i < parts.Length - 1; i++)
            {
                if (current == null) return;
                var type = current.GetType();
                var member = FindMember(type, parts[i]);
                if (member == null)
                {
                    Console.WriteLine($"[SetNode] SetValueByPath failed: member '{parts[i]}' not found on type '{type.FullName}'");
                    return;
                }
                current = GetValue(current, member);
            }
            if (current == null) return;
            var finalType = current.GetType();
            var finalMember = FindMember(finalType, parts.Last());
            if (finalMember == null)
            {
                Console.WriteLine($"[SetNode] SetValueByPath failed: member '{parts.Last()}' not found on type '{finalType.FullName}'");
                return;
            }
            SetValue(current, finalMember, value);
        }

        private static MemberInfo FindMember(Type type, string name)
        {
            var current = type;
            while (current != null)
            {
                var member = current.GetMember(name, BindingFlags.Public | BindingFlags.Instance)
                    .FirstOrDefault(m => m is FieldInfo || m is PropertyInfo);
                if (member != null) return member;
                current = current.BaseType;
            }
            return null;
        }

        private static object GetValue(object target, MemberInfo member)
        {
            if (member is FieldInfo fi) return fi.GetValue(target);
            if (member is PropertyInfo pi) return pi.GetValue(target);
            return null;
        }

        private static void SetValue(object target, MemberInfo member, object value)
        {
            Type targetType = null;
            if (member is FieldInfo fi) targetType = fi.FieldType;
            else if (member is PropertyInfo pi) targetType = pi.PropertyType;

            if (targetType == null) return;

            if (value != null && !targetType.IsAssignableFrom(value.GetType()))
            {
                try { value = Convert.ChangeType(value, targetType); }
                catch (Exception ex)
                {
                    Console.WriteLine($"[SetNode] SetValue failed to convert {value.GetType().Name} to {targetType.Name}: {ex.Message}");
                    return;
                }
            }

            if (member is FieldInfo f) f.SetValue(target, value);
            else if (member is PropertyInfo p) p.SetValue(target, value);
        }

        private static Type ResolveFieldType(Type type, string path)
        {
            var parts = path.Split('.');
            var current = type;
            foreach (var part in parts)
            {
                if (current == null) return null;
                var member = FindMember(current, part);
                if (member == null) return null;
                Type memberType = null;
                if (member is FieldInfo fi) memberType = fi.FieldType;
                else if (member is PropertyInfo pi) memberType = pi.PropertyType;
                if (memberType?.IsGenericType == true && memberType.GetGenericTypeDefinition() == typeof(Nullable<>))
                    memberType = memberType.GetGenericArguments()[0];
                current = memberType;
            }
            return current;
        }
    }
}
