using Itselves.Analysers.Grpc.Infrastructure;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Itselves.Analysers.Grpc.Models;

/// <summary>Kind of a gRPC call exposed by a generated client.</summary>
internal enum RpcKind
{
    Unary,
    ServerStreaming,
    ClientStreaming,
    DuplexStreaming
}

/// <summary>A single RPC found on a gRPC client.</summary>
/// <param name="Kind">Call kind.</param>
/// <param name="ClientMethodName">Name of the <c>CallOptions</c>-accepting client method that starts the call.</param>
/// <param name="InterfaceMethodName">Name of the generated interface method.</param>
/// <param name="RequestType">Fully qualified request message type.</param>
/// <param name="ResponseType">Fully qualified response message type.</param>
/// <param name="DocumentationId">Documentation comment id of the client method.</param>
internal sealed record RpcModel(
    RpcKind Kind,
    string ClientMethodName,
    string InterfaceMethodName,
    string RequestType,
    string ResponseType,
    string DocumentationId)
{
    public bool IsStreaming => Kind != RpcKind.Unary;
}

/// <summary>A gRPC client class, i.e. a type derived from <c>Grpc.Core.ClientBase&lt;TClient&gt;</c>.</summary>
internal sealed record ClientModel(
    string? Namespace,
    EquatableArray<string> ContainingTypeDeclarations,
    string Name,
    string Accessibility,
    string FullName,
    bool IsPartial,
    LocationInfo? Location,
    EquatableArray<RpcModel> Methods)
{
    public string InterfaceName => "I" + Name;
}

/// <summary>Compilation capabilities that affect generated code.</summary>
internal sealed record CompilationFeatures(bool HasAsyncEnumerable, bool HasGrpcClientFactory);

/// <summary>Equatable replacement for <see cref="Microsoft.CodeAnalysis.Location"/>.</summary>
internal sealed record LocationInfo(string FilePath, TextSpan Span, LinePositionSpan LineSpan)
{
    public Location ToLocation() => Microsoft.CodeAnalysis.Location.Create(FilePath, Span, LineSpan);

    public static LocationInfo? From(Location location)
        => location.SourceTree is null
            ? null
            : new LocationInfo(location.SourceTree.FilePath, location.SourceSpan, location.GetLineSpan().Span);
}
