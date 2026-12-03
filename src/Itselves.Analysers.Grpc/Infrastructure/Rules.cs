using Microsoft.CodeAnalysis;

namespace Itselves.Analysers.Grpc.Infrastructure;

internal static class Rules
{
    public static readonly DiagnosticDescriptor PartialClientRule = new(
        id: "ITGRPC001",
        title: "gRPC client must be partial",
        messageFormat: "Type '{0}' derives from Grpc.Core.ClientBase<TClient>, but it or one of its containing types is not partial, so interface '{1}' cannot be generated",
        category: "Usage",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor AsyncEnumerableMissingRule = new(
        id: "ITGRPC002",
        title: "IAsyncEnumerable<T> is not available",
        messageFormat: "Streaming method '{1}' of '{0}' is not added to the generated interface because System.Collections.Generic.IAsyncEnumerable<T> is not available; target netstandard2.1/netcoreapp3.0 or later, or reference Microsoft.Bcl.AsyncInterfaces",
        category: "Usage",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);
}
