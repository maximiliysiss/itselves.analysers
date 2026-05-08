using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;

namespace Itselves.Analysers.Renamer.Extensions;

internal static class NamedTypeSymbolExtensions
{
    public static string GetTypeDeclaration(this INamedTypeSymbol type, SymbolDisplayFormat typeFormat)
    {
        var builder = new StringBuilder();
        builder.Append(type.DeclaredAccessibility.ToCodeString()).Append(' ');
        if (type.IsStatic)
            builder.Append("static ");
        builder.Append("partial ").Append(GetTypeKeyword(type)).Append(' ').Append(type.Name);

        if (type.TypeParameters.Length > 0)
            builder.Append('<').Append(string.Join(", ", type.TypeParameters.Select(static p => p.Name))).Append('>');

        foreach (var constraint in type.TypeParameters.GetTypeParameterConstraints(typeFormat))
            builder.Append(' ').Append(constraint);

        return builder.ToString();

        static string GetTypeKeyword(INamedTypeSymbol type)
        {
            return type.TypeKind switch
            {
                TypeKind.Struct => "struct",
                TypeKind.Interface => "interface",
                _ => "class"
            };
        }
    }

    public static IEnumerable<INamedTypeSymbol> GetContainingTypes(this INamedTypeSymbol type)
    {
        var types = new Stack<INamedTypeSymbol>();

        for (var current = type; current is not null; current = current.ContainingType)
            types.Push(current);

        return types;
    }
}
