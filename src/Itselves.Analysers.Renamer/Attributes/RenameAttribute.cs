using System;

namespace Itselves.Analysers.Renamer.Attributes;

[AttributeUsage(AttributeTargets.Method | AttributeTargets.Field | AttributeTargets.Property, AllowMultiple = true)]
public class RenameAttribute : Attribute
{
    private readonly string _name;

    public RenameAttribute(string name) => _name = name;
}
