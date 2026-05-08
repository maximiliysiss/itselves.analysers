using System;

namespace Itselves.Analysers.Renamer.Attributes;

/// <summary>
/// Marks a method or property for source-generated alias creation.
/// </summary>
/// <remarks>
/// The containing type and all containing nested types must be declared as <c>partial</c>.
/// </remarks>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Property, AllowMultiple = true)]
public class RenameAttribute : Attribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RenameAttribute"/> class.
    /// </summary>
    /// <param name="name">The generated alias member name.</param>
    public RenameAttribute(string name) => Name = name;

    /// <summary>
    /// Gets the generated alias member name.
    /// </summary>
    public string Name { get; }
}
