using System.Collections.Generic;
using System.Collections.Immutable;
using System.Text;
using Itselves.Analysers.Grpc.Infrastructure;
using Itselves.Analysers.Grpc.Models;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Itselves.Analysers.Grpc.Generator;

/// <summary>
/// Generates a mockable interface for every gRPC client (a partial class derived from <c>Grpc.Core.ClientBase&lt;TClient&gt;</c>,
/// usually produced by Grpc.Tools) and makes the client implement it.
/// </summary>
/// <remarks>
/// Unary calls are exposed as <c>Task&lt;TResponse&gt;</c>, server/duplex streams as <c>IAsyncEnumerable&lt;TResponse&gt;</c>
/// and client streams accept <c>IAsyncEnumerable&lt;TRequest&gt;</c>. When Grpc.Net.ClientFactory is referenced, an
/// <c>AddGrpcClient&lt;TInterface, TClient&gt;</c> extension is generated as well.
/// </remarks>
[Generator(LanguageNames.CSharp)]
public sealed class GrpcClientInterfaceGenerator : IIncrementalGenerator
{
    /// <inheritdoc />
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var clients = context.SyntaxProvider
            .CreateSyntaxProvider(
                predicate: static (node, _) => ClientModelFactory.IsCandidate(node),
                transform: static (syntaxContext, cancellationToken) => ClientModelFactory.Create(syntaxContext, cancellationToken))
            .Where(static client => client is not null)
            .Select(static (client, _) => client!)
            .Collect();

        var features = context.CompilationProvider.Select(static (compilation, _) => ClientModelFactory.GetFeatures(compilation));

        context.RegisterSourceOutput(
            clients.Combine(features),
            static (sourceContext, source) => GenerateClients(sourceContext, source.Left, source.Right));

        context.RegisterSourceOutput(
            features,
            static (sourceContext, source) =>
            {
                if (source.HasGrpcClientFactory)
                    AddSource(sourceContext, SharedSourceWriter.ServiceCollectionHintName, SharedSourceWriter.WriteServiceCollectionExtensions());
            });
    }

    private static void GenerateClients(SourceProductionContext context, ImmutableArray<ClientModel> clients, CompilationFeatures features)
    {
        var seen = new HashSet<string>();
        var generated = 0;

        foreach (var client in clients)
        {
            context.CancellationToken.ThrowIfCancellationRequested();

            if (!seen.Add(client.FullName))
                continue;

            if (!client.IsPartial)
            {
                Report(context, Rules.PartialClientRule, client.Location, client.FullName, client.InterfaceName);
                continue;
            }

            if (!features.HasAsyncEnumerable)
            {
                foreach (var method in client.Methods)
                {
                    if (method.IsStreaming)
                        Report(context, Rules.AsyncEnumerableMissingRule, client.Location, client.FullName, method.ClientMethodName);
                }
            }

            var methods = ClientSourceWriter.GetSupportedMethods(client, features);
            AddSource(context, ClientSourceWriter.GetHintName(client), ClientSourceWriter.Write(client, methods));
            generated++;
        }

        if (generated > 0)
            AddSource(context, SharedSourceWriter.AdapterHintName, SharedSourceWriter.WriteAdapter(features.HasAsyncEnumerable));
    }

    private static void Report(SourceProductionContext context, DiagnosticDescriptor descriptor, LocationInfo? location, params object[] args)
        => context.ReportDiagnostic(Diagnostic.Create(descriptor, location?.ToLocation(), args));

    private static void AddSource(SourceProductionContext context, string hintName, string source)
        => context.AddSource(hintName, SourceText.From(source, Encoding.UTF8));
}
