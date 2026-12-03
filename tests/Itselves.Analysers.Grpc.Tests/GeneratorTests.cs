using Itselves.Analysers.Grpc.Tests.Infrastructure;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Itselves.Analysers.Grpc.Tests;

/// <summary>
/// Runs the generator on in-memory sources, covering shapes that Grpc.Tools does not produce in this project.
/// </summary>
public class GeneratorTests
{
    private const string InterfaceHintSuffix = ".GrpcInterface.g.cs";

    private const string Messages = """
        public sealed class Req { }
        public sealed class Res { }
        """;

    private const string ClientBody = """
            public SvcClient(global::Grpc.Core.CallInvoker callInvoker) : base(callInvoker) { }
            private SvcClient(ClientBaseConfiguration configuration) : base(configuration) { }
            protected override SvcClient NewInstance(ClientBaseConfiguration configuration) => new(configuration);

            public virtual Res Get(Req request, CallOptions options) => throw null!;
            public virtual AsyncUnaryCall<Res> GetAsync(Req request, CallOptions options) => throw null!;
            public virtual AsyncUnaryCall<Res> GetAsync(Req request, Metadata? headers = null, System.DateTime? deadline = null, System.Threading.CancellationToken cancellationToken = default) => throw null!;
            public virtual AsyncServerStreamingCall<Res> List(Req request, CallOptions options) => throw null!;
            public virtual AsyncClientStreamingCall<Req, Res> Upload(CallOptions options) => throw null!;
            public virtual AsyncDuplexStreamingCall<Req, Res> Chat(CallOptions options) => throw null!;
            public AsyncUnaryCall<Res> Helper(Req request) => throw null!;
        """;

    [Fact]
    public void GeneratesCompilableInterfaceForHandWrittenClient()
    {
        // Arrange
        var source = $$"""
            using Grpc.Core;

            namespace Sample;

            {{Messages}}

            public static partial class Svc
            {
                public partial class SvcClient : ClientBase<SvcClient>
                {
            {{ClientBody}}
                }
            }
            """;

        // Act
        var result = GeneratorRunner.Run(source);

        // Assert
        result.GeneratorDiagnostics.Should().BeEmpty();
        result.Errors.Should().BeEmpty();

        var iface = result.Output.GetTypeByMetadataName("Sample.Svc+ISvcClient");
        iface.Should().NotBeNull();
        iface!.GetMembers().Select(m => m.Name).Should().BeEquivalentTo(
            "GetAsync", "GetAsync", "ListAsync", "ListAsync", "UploadAsync", "UploadAsync", "ChatAsync", "ChatAsync");

        var client = result.Output.GetTypeByMetadataName("Sample.Svc+SvcClient");
        client!.Interfaces.Should().ContainSingle(i => SymbolEqualityComparer.Default.Equals(i, iface));
    }

    [Fact]
    public void GeneratesInterfaceForTopLevelClientInGlobalNamespace()
    {
        // Arrange
        var source = $$"""
            using Grpc.Core;

            {{Messages}}

            internal partial class SvcClient : ClientBase<SvcClient>
            {
            {{ClientBody}}
            }
            """;

        // Act
        var result = GeneratorRunner.Run(source);

        // Assert
        result.Errors.Should().BeEmpty();
        var iface = result.Output.GetTypeByMetadataName("ISvcClient");
        iface.Should().NotBeNull();
        iface!.DeclaredAccessibility.Should().Be(Accessibility.Internal);
    }

    [Fact]
    public void SupportsQualifiedBaseTypeSyntax()
    {
        // Arrange
        var source = $$"""
            using grpc = global::Grpc.Core;
            using Grpc.Core;

            namespace Sample;

            {{Messages}}

            public partial class SvcClient : grpc::ClientBase<SvcClient>
            {
            {{ClientBody}}
            }
            """;

        // Act
        var result = GeneratorRunner.Run(source);

        // Assert
        result.Errors.Should().BeEmpty();
        result.Output.GetTypeByMetadataName("Sample.ISvcClient").Should().NotBeNull();
    }

    [Fact]
    public void ReportsDiagnosticForNonPartialClient()
    {
        // Arrange
        var source = $$"""
            using Grpc.Core;

            namespace Sample;

            {{Messages}}

            public class SvcClient : ClientBase<SvcClient>
            {
            {{ClientBody}}
            }
            """;

        // Act
        var result = GeneratorRunner.Run(source);

        // Assert
        var diagnostic = result.GeneratorDiagnostics.Should().ContainSingle().Subject;
        diagnostic.Id.Should().Be("ITGRPC001");
        diagnostic.Severity.Should().Be(DiagnosticSeverity.Warning);
        diagnostic.Location.GetLineSpan().Path.Should().Be("Source.cs");
        result.HintNames.Should().NotContain(h => h.EndsWith(InterfaceHintSuffix));
        result.Errors.Should().BeEmpty();
    }

    [Fact]
    public void ReportsDiagnosticForNonPartialContainingType()
    {
        // Arrange
        var source = $$"""
            using Grpc.Core;

            namespace Sample;

            {{Messages}}

            public static class Svc
            {
                public partial class SvcClient : ClientBase<SvcClient>
                {
            {{ClientBody}}
                }
            }
            """;

        // Act
        var result = GeneratorRunner.Run(source);

        // Assert
        result.GeneratorDiagnostics.Should().ContainSingle().Which.Id.Should().Be("ITGRPC001");
        result.Errors.Should().BeEmpty();
    }

    [Fact]
    public void IgnoresClientBaseFromOtherNamespaces()
    {
        // Arrange
        const string source = """
            namespace Sample;

            public abstract class ClientBase<T> { }

            public partial class NotGrpcClient : ClientBase<NotGrpcClient> { }
            """;

        // Act
        var result = GeneratorRunner.Run(source);

        // Assert
        result.GeneratorDiagnostics.Should().BeEmpty();
        result.HintNames.Should().NotContain(h => h.EndsWith(InterfaceHintSuffix));
        result.HintNames.Should().NotContain(h => h.Contains("GrpcClientAdapter"));
    }

    [Fact]
    public void GeneratesNothingWithoutGrpcReference()
    {
        // Arrange
        const string source = "public partial class Plain { }";

        // Act
        var result = GeneratorRunner.Run(source, grpc: false, clientFactory: false);

        // Assert
        result.HintNames.Should().BeEmpty();
        result.GeneratorDiagnostics.Should().BeEmpty();
    }

    [Fact]
    public void GeneratesServiceCollectionExtensionsWithClientFactory()
    {
        // Arrange
        const string source = "public partial class Plain { }";

        // Act
        var result = GeneratorRunner.Run(source);

        // Assert
        result.HintNames.Should().Contain("Itselves.Analysers.Grpc.ServiceCollectionExtensions.g.cs");
    }

    [Fact]
    public void SkipsServiceCollectionExtensionsWithoutClientFactory()
    {
        // Arrange
        const string source = "public partial class Plain { }";

        // Act
        var result = GeneratorRunner.Run(source, clientFactory: false);

        // Assert
        result.HintNames.Should().BeEmpty();
    }

    [Fact]
    public void ServiceCollectionExtensionsCompile()
    {
        // Arrange
        var source = $$"""
            using Grpc.Core;
            using Microsoft.Extensions.DependencyInjection;

            namespace Sample;

            {{Messages}}

            public partial class SvcClient : ClientBase<SvcClient>
            {
            {{ClientBody}}
            }

            public static class Startup
            {
                public static void Configure(IServiceCollection services)
                {
                    services.AddGrpcClient<ISvcClient, SvcClient>();
                    services.AddGrpcClient<ISvcClient, SvcClient>(o => o.Address = new System.Uri("http://localhost"));
                    services.AddGrpcClient<ISvcClient, SvcClient>((sp, o) => { });
                    services.AddGrpcClient<ISvcClient, SvcClient>("name");
                    services.AddGrpcClient<ISvcClient, SvcClient>("name", o => { });
                    services.AddGrpcClient<ISvcClient, SvcClient>("name", (sp, o) => { }).ConfigureChannel(o => { });
                }
            }
            """;

        // Act
        var result = GeneratorRunner.Run(source);

        // Assert
        result.Errors.Should().BeEmpty();
    }

    [Fact]
    public void UnrelatedEditKeepsOutputsCached()
    {
        // Arrange
        var compilation = GeneratorRunner.CreateCompilation($$"""
            using Grpc.Core;

            namespace Sample;

            {{Messages}}

            public partial class SvcClient : ClientBase<SvcClient>
            {
            {{ClientBody}}
            }
            """);
        var driver = GeneratorRunner.CreateDriver().RunGenerators(compilation);
        var editedCompilation = compilation.AddSyntaxTrees(CSharpSyntaxTree.ParseText("public class Unrelated { }"));

        // Act
        driver = driver.RunGenerators(editedCompilation);

        // Assert
        var outputs = driver.GetRunResult().Results.Single().TrackedOutputSteps
            .SelectMany(s => s.Value)
            .SelectMany(s => s.Outputs)
            .ToList();

        outputs.Should().NotBeEmpty();
        outputs.Should().AllSatisfy(o => o.Reason.Should().BeOneOf(IncrementalStepRunReason.Cached, IncrementalStepRunReason.Unchanged));
    }
}
