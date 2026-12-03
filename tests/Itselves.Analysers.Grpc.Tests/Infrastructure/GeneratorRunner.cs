using System.Collections.Immutable;
using Grpc.Core;
using Grpc.Net.ClientFactory;
using Itselves.Analysers.Grpc.Generator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.Extensions.DependencyInjection;

namespace Itselves.Analysers.Grpc.Tests.Infrastructure;

/// <summary>Runs <see cref="GrpcClientInterfaceGenerator"/> on in-memory sources.</summary>
internal static class GeneratorRunner
{
    private static readonly ImmutableArray<MetadataReference> _frameworkReferences =
        ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
        .Split(Path.PathSeparator)
        .Where(path => Path.GetDirectoryName(path) == Path.GetDirectoryName(typeof(object).Assembly.Location))
        .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
        .ToImmutableArray();

    private static readonly ImmutableArray<MetadataReference> _grpcReferences =
    [
        MetadataReference.CreateFromFile(typeof(ClientBase).Assembly.Location)
    ];

    private static readonly ImmutableArray<MetadataReference> _clientFactoryReferences =
    [
        MetadataReference.CreateFromFile(typeof(GrpcClientFactory).Assembly.Location),
        MetadataReference.CreateFromFile(typeof(global::Grpc.Net.Client.GrpcChannelOptions).Assembly.Location),
        MetadataReference.CreateFromFile(typeof(IHttpClientBuilder).Assembly.Location),
        MetadataReference.CreateFromFile(typeof(IServiceCollection).Assembly.Location)
    ];

    public static GeneratorResult Run(string source, bool grpc = true, bool clientFactory = true)
    {
        var compilation = CreateCompilation(source, grpc, clientFactory);
        var driver = CreateDriver().RunGeneratorsAndUpdateCompilation(compilation, out var output, out _);

        return new GeneratorResult(driver.GetRunResult(), output);
    }

    public static CSharpCompilation CreateCompilation(string source, bool grpc = true, bool clientFactory = true)
    {
        var references = _frameworkReferences
            .AddRange(grpc ? _grpcReferences : [])
            .AddRange(clientFactory ? _clientFactoryReferences : []);

        return CSharpCompilation.Create(
            "GeneratorTests",
            [CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.Latest), path: "Source.cs")],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
    }

    public static GeneratorDriver CreateDriver()
        => CSharpGeneratorDriver.Create(
            [new GrpcClientInterfaceGenerator().AsSourceGenerator()],
            driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true),
            parseOptions: new CSharpParseOptions(LanguageVersion.Latest));
}

internal sealed record GeneratorResult(GeneratorDriverRunResult RunResult, Compilation Output)
{
    public IEnumerable<Diagnostic> GeneratorDiagnostics => RunResult.Diagnostics;

    public IEnumerable<Diagnostic> Errors
        => Output.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error);

    public IEnumerable<string> HintNames => RunResult.Results.SelectMany(r => r.GeneratedSources).Select(s => s.HintName);

    public string Source(string hintNameSuffix)
        => RunResult.Results.SelectMany(r => r.GeneratedSources).Single(s => s.HintName.EndsWith(hintNameSuffix)).SourceText.ToString();
}
