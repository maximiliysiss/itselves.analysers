using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace Itselves.Analysers.Renamer.Extensions;

internal static class TypeParameterSymbolExtensions
{
    public static IEnumerable<string> GetTypeParameterConstraints(
        this ImmutableArray<ITypeParameterSymbol> typeParameters,
        SymbolDisplayFormat typeFormat)
    {
        foreach (var typeParameter in typeParameters)
        {
            var constraints = new List<string>();

            if (typeParameter.HasNotNullConstraint)
                constraints.Add("notnull");
            if (typeParameter.HasReferenceTypeConstraint)
                constraints.Add("class");
            if (typeParameter.HasValueTypeConstraint)
                constraints.Add("struct");

            constraints.AddRange(typeParameter.ConstraintTypes.Select(type => type.ToDisplayString(typeFormat)));

            if (typeParameter.HasConstructorConstraint)
                constraints.Add("new()");

            if (constraints.Count > 0)
                yield return $"where {typeParameter.Name} : {string.Join(", ", constraints)}";
        }
    }
}
