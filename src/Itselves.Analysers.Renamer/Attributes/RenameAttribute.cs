using System;

namespace Itselves.Analysers.Renamer.Attributes;

[AttributeUsage(AttributeTargets.Method | AttributeTargets.Property, AllowMultiple = true)]
public class RenameAttribute : Attribute
{
    public RenameAttribute(string name) => Name = name;

    public string Name { get; }
}
