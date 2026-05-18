using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AdventureGraph.Shared.Nodes.Core;

namespace AdventureGraph.Shared.Nodes
{
    public class GetNode : Node
    {
        public override string DefaultTitle => "Get";

        [In]
        public Connection<object> In => GetConnection<object>();

        [Property("Field Path")]
        public Property<FieldPath> FieldPath => GetProperty<FieldPath>();

        public override void PrepareDynamicConnections()
        {
            GetConnection<object>(name: "In");
            GetConnection<object>(name: "Out");
        }

        public override IEnumerable<PortData> GetDynamicPorts(Dictionary<string, Type> connectionTypeMapping)
        {
            if (!connectionTypeMapping.TryGetValue("In", out var inType) || inType == null)
                yield break;

            var path = FieldPath.Value?.Path;
            if (string.IsNullOrEmpty(path))
                yield break;

            var fieldType = ResolveFieldType(inType, path);
            if (fieldType == null)
                yield break;

            yield return new PortData
            {
                PortName = "Out",
                PortIndex = 0,
                Direction = PortDirection.Output,
                Capacity = PortCapacity.Single,
                PortType = fieldType
            };
        }

        public override object GetValue(GraphExecutionContext context, string portName, int portIndex)
        {
            if (portName == "Out")
            {
                var target = In.Value;
                var path = FieldPath.Value?.Path;
                Console.WriteLine($"[GetNode] GetValue targetType={(target?.GetType().FullName ?? "null")} path='{path}'");
                if (target == null || string.IsNullOrEmpty(path))
                    return null;
                var value = GetValueByPath(target, path);
                Console.WriteLine($"[GetNode] GetValueByPath result = {(value ?? "null")} (type={value?.GetType().FullName ?? "null"})");
                return value;
            }
            return GetDefaultPortValue(portName, portIndex);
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

        private static object GetValueByPath(object target, string path)
        {
            if (target == null || string.IsNullOrEmpty(path)) return null;
            var parts = path.Split('.');
            var current = target;
            foreach (var part in parts)
            {
                if (current == null) return null;
                var type = current.GetType();
                var member = FindMember(type, part);
                if (member == null)
                {
                    Console.WriteLine($"[GetNode] GetValueByPath failed: member '{part}' not found on type '{type.FullName}'");
                    return null;
                }
                try
                {
                    if (member is FieldInfo fi)
                    {
                        current = fi.GetValue(current);
                    }
                    else if (member is PropertyInfo pi)
                    {
                        if (pi.GetMethod == null || !pi.GetMethod.IsPublic)
                        {
                            Console.WriteLine($"[GetNode] GetValueByPath failed: property '{part}' on '{type.FullName}' has no public getter");
                            return null;
                        }
                        current = pi.GetValue(current);
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[GetNode] GetValueByPath failed reading '{part}' from '{type.FullName}': {ex.Message}");
                    return null;
                }
            }
            return current;
        }
    }
}
