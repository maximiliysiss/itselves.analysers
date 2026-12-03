using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using Itselves.Analysers.Grpc.Infrastructure;
using Itselves.Analysers.Grpc.Models;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Itselves.Analysers.Grpc.Generator;

/// <summary>
/// Finds gRPC client classes and turns them into <see cref="ClientModel"/> instances.
/// </summary>
internal static class ClientModelFactory
{
    private const string GrpcCoreNamespace = "Grpc.Core";
    private const string AsyncSuffix = "Async";

    /// <summary>
    /// Cheap syntactic filter: a class whose base list mentions a generic <c>ClientBase&lt;T&gt;</c>.
    /// </summary>
    public static bool IsCandidate(SyntaxNode node)
        => node is ClassDeclarationSyntax { BaseList.Types: var types } && types.Any(static t => IsClientBaseName(t.Type));

    public static ClientModel? Create(GeneratorSyntaxContext context, CancellationToken cancellationToken)
    {
        var declaration = (ClassDeclarationSyntax)context.Node;
        if (context.SemanticModel.GetDeclaredSymbol(declaration, cancellationToken) is not { } symbol)
            return null;

        if (symbol.BaseType is not { } baseType || !IsGrpcCoreType(baseType, "ClientBase", 1))
            return null;

        if (symbol.GetContainingTypesAndSelf().Any(static t => t.IsGenericType))
            return null;

        var methods = new List<RpcModel>();
        foreach (var member in symbol.GetMembers())
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (member is IMethodSymbol method && TryCreateRpc(method) is { } rpc && methods.All(m => m.InterfaceMethodName != rpc.InterfaceMethodName))
                methods.Add(rpc);
        }

        return new ClientModel(
            Namespace: symbol.ContainingNamespace is { IsGlobalNamespace: false } ns ? ns.ToDisplayString() : null,
            ContainingTypeDeclarations: GetContainingTypes(symbol).Select(GetPartialDeclaration).ToEquatableArray(),
            Name: symbol.Name,
            Accessibility: ToCodeString(symbol.DeclaredAccessibility),
            FullName: symbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
            IsPartial: symbol.GetContainingTypesAndSelf().All(t => IsPartial(t, cancellationToken)),
            Location: LocationInfo.From(declaration.Identifier.GetLocation()),
            Methods: methods.ToEquatableArray());
    }

    public static CompilationFeatures GetFeatures(Compilation compilation)
    {
        var hasAsyncEnumerable =
            compilation.GetTypeByMetadataName("System.Collections.Generic.IAsyncEnumerable`1") is not null &&
            compilation.GetTypeByMetadataName("System.Runtime.CompilerServices.EnumeratorCancellationAttribute") is not null;

        var hasClientFactory =
            compilation.GetTypeByMetadataName("Grpc.Net.ClientFactory.GrpcClientFactory") is not null &&
            compilation.GetTypeByMetadataName("Microsoft.Extensions.DependencyInjection.GrpcClientServiceExtensions") is not null;

        return new CompilationFeatures(hasAsyncEnumerable, hasClientFactory);
    }

    private static RpcModel? TryCreateRpc(IMethodSymbol method)
    {
        if (method is not
            {
                MethodKind: MethodKind.Ordinary,
                IsStatic: false,
                IsGenericMethod: false,
                DeclaredAccessibility: Accessibility.Public,
                ReturnType: INamedTypeSymbol { IsGenericType: true } returnType
            })
            return null;

        var parameters = method.Parameters;
        if (parameters.Length == 0 || !IsGrpcCoreType(parameters[parameters.Length - 1].Type, "CallOptions", 0))
            return null;

        var (kind, expectedParameters) = returnType switch
        {
            _ when IsGrpcCoreType(returnType, "AsyncUnaryCall", 1) => (RpcKind.Unary, 2),
            _ when IsGrpcCoreType(returnType, "AsyncServerStreamingCall", 1) => (RpcKind.ServerStreaming, 2),
            _ when IsGrpcCoreType(returnType, "AsyncClientStreamingCall", 2) => (RpcKind.ClientStreaming, 1),
            _ when IsGrpcCoreType(returnType, "AsyncDuplexStreamingCall", 2) => (RpcKind.DuplexStreaming, 1),
            _ => (default(RpcKind?), 0)
        };

        if (kind is null || parameters.Length != expectedParameters)
            return null;

        var typeArguments = returnType.TypeArguments;
        var (request, response) = kind is RpcKind.Unary or RpcKind.ServerStreaming
            ? (parameters[0].Type, typeArguments[0])
            : (typeArguments[0], typeArguments[1]);

        return new RpcModel(
            Kind: kind.Value,
            ClientMethodName: method.Name,
            InterfaceMethodName: method.Name.EndsWith(AsyncSuffix) ? method.Name : method.Name + AsyncSuffix,
            RequestType: request.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
            ResponseType: response.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
            DocumentationId: method.GetDocumentationCommentId() ?? string.Empty);
    }

    private static bool IsClientBaseName(TypeSyntax type)
    {
        return type switch
        {
            GenericNameSyntax generic => generic.Identifier.ValueText == "ClientBase" && generic.TypeArgumentList.Arguments.Count == 1,
            QualifiedNameSyntax qualified => IsClientBaseName(qualified.Right),
            AliasQualifiedNameSyntax aliasQualified => IsClientBaseName(aliasQualified.Name),
            _ => false
        };
    }

    private static bool IsGrpcCoreType(ITypeSymbol type, string name, int arity)
    {
        return type is INamedTypeSymbol named &&
               named.Name == name &&
               named.Arity == arity &&
               named.ContainingType is null &&
               named.ContainingNamespace?.ToDisplayString() == GrpcCoreNamespace;
    }

    private static bool IsPartial(INamedTypeSymbol type, CancellationToken cancellationToken)
    {
        return type.DeclaringSyntaxReferences.Length > 0 &&
               type.DeclaringSyntaxReferences.All(r =>
                   r.GetSyntax(cancellationToken) is TypeDeclarationSyntax syntax &&
                   syntax.Modifiers.Any(SyntaxKind.PartialKeyword));
    }

    private static IEnumerable<INamedTypeSymbol> GetContainingTypesAndSelf(this INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.ContainingType)
            yield return current;
    }

    private static IEnumerable<INamedTypeSymbol> GetContainingTypes(INamedTypeSymbol type)
        => type.GetContainingTypesAndSelf().Skip(1).Reverse();

    private static string GetPartialDeclaration(INamedTypeSymbol type)
    {
        var builder = new StringBuilder();
        builder.Append(ToCodeString(type.DeclaredAccessibility)).Append(' ');

        if (type.IsStatic)
            builder.Append("static ");

        builder.Append("partial ");
        builder.Append(type switch
        {
            { IsRecord: true, TypeKind: TypeKind.Struct } => "record struct",
            { IsRecord: true } => "record",
            { TypeKind: TypeKind.Struct } => "struct",
            { TypeKind: TypeKind.Interface } => "interface",
            _ => "class"
        });

        builder.Append(' ').Append(type.Name);

        return builder.ToString();
    }

    private static string ToCodeString(Accessibility accessibility)
    {
        return accessibility switch
        {
            Accessibility.Public => "public",
            Accessibility.Internal => "internal",
            Accessibility.Protected => "protected",
            Accessibility.ProtectedOrInternal => "protected internal",
            Accessibility.ProtectedAndInternal => "private protected",
            _ => "private"
        };
    }
}
