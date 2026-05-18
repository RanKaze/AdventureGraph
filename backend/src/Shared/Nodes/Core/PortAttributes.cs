using System;

namespace AdventureGraph.Shared.Nodes.Core
{
    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, AllowMultiple = false)]
    public class InAttribute : Attribute
    {
        public string DisplayName { get; }
        public InAttribute(string displayName = null)
        {
            DisplayName = displayName;
        }
    }

    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, AllowMultiple = true)]
    public class InsAttribute : Attribute
    {
        public string DisplayName { get; }
        public InsAttribute(string displayName = null)
        {
            DisplayName = displayName;
        }
    }

    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, AllowMultiple = false)]
    public class OutAttribute : Attribute
    {
        public string DisplayName { get; }
        public OutAttribute(string displayName = null)
        {
            DisplayName = displayName;
        }
    }

    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, AllowMultiple = true)]
    public class OutsAttribute : Attribute
    {
        public string DisplayName { get; }
        public OutsAttribute(string displayName = null)
        {
            DisplayName = displayName;
        }
    }

    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, AllowMultiple = false)]
    public class PropertyAttribute : Attribute
    {
        public string DisplayName { get; }
        public PropertyAttribute(string displayName = null)
        {
            DisplayName = displayName;
        }
    }
}
