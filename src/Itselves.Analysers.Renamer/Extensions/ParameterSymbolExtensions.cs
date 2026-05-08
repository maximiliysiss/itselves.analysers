using System.Text;
using Microsoft.CodeAnalysis;

namespace Itselves.Analysers.Renamer.Extensions;

internal static class ParameterSymbolExtensions
{
    public static string GetParameterDeclaration(this IParameterSymbol parameter, SymbolDisplayFormat typeFormat)
    {
        var builder = new StringBuilder();

        builder.Append(parameter.IsParams ? "params " : parameter.RefKind.ToCodeString());
        builder.Append(parameter.Type.ToDisplayString(typeFormat)).Append(' ').Append(parameter.Name);

        if (parameter.HasExplicitDefaultValue)
            builder.Append(" = ").Append(GetDefaultValue(parameter));

        return builder.ToString();
    }

    public static string GetParameterUsage(this IParameterSymbol parameter) => parameter.RefKind.ToCodeString() + parameter.Name;

    private static string GetDefaultValue(IParameterSymbol parameter)
    {
        if (parameter.ExplicitDefaultValue is null)
            return "null";

        return parameter.ExplicitDefaultValue switch
        {
            bool value => value ? "true" : "false",
            string value => $"@\"{value.Replace("\"", "\"\"")}\"",
            char value => $"'{value.ToString().Replace("\\", @"\\").Replace("'", "\\'")}'",
            _ => parameter.ExplicitDefaultValue.ToString()
        };
    }
}
