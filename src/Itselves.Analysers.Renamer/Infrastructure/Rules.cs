using Microsoft.CodeAnalysis;

namespace Itselves.Analysers.Renamer.Infrastructure;

internal static class Rules
{
    public static readonly DiagnosticDescriptor PartialTypeRule = new(
        "RENAMER001",
        "Containing type must be partial",
        "Type '{0}' must be partial to generate renamed member '{1}'",
        "Usage",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);
}
