using System;

namespace AdventureGraph.Shared.Nodes.Core
{
    /// <summary>
    /// Base class for custom property drawers. Subclasses define how a type
    /// should be presented in the graph editor's property panel.
    /// </summary>
    public abstract class PropertyDrawer
    {
        /// <summary>
        /// Optional: override to provide a custom default value for the type.
        /// </summary>
        public virtual object GetDefaultValue() => null;
    }

    /// <summary>
    /// Marks a PropertyDrawer subclass as the dedicated editor for a specific type.
    /// Analogous to Unity's [CustomPropertyDrawer(typeof(TargetType))].
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = true)]
    public class CustomPropertyDrawerAttribute : Attribute
    {
        public Type TargetType { get; }

        public CustomPropertyDrawerAttribute(Type targetType)
        {
            TargetType = targetType ?? throw new ArgumentNullException(nameof(targetType));
        }
    }
}
