using Grpc.Core;
using Grpc.Core.Interceptors;
using Itselves.Analysers.Grpc.Tests.Protos;
using Microsoft.Extensions.DependencyInjection;

namespace Itselves.Analysers.Grpc.Tests;

public class ServiceCollectionExtensionsTests
{
    private static readonly Uri _address = new("http://localhost:5000");

    private readonly ServiceCollection _services = new();

    [Fact]
    public void RegistersClientAndInterface()
    {
        // Act
        var builder = _services.AddGrpcClient<Greeter.IGreeterClient, Greeter.GreeterClient>(o => o.Address = _address);

        // Assert
        using var provider = _services.BuildServiceProvider();
        provider.GetRequiredService<Greeter.IGreeterClient>().Should().BeOfType<Greeter.GreeterClient>();
        provider.GetRequiredService<Greeter.GreeterClient>().Should().NotBeNull();
        builder.Name.Should().Be(nameof(Greeter.GreeterClient));
    }

    [Fact]
    public void RegistersInterfaceAsTransient()
    {
        // Act
        _services.AddGrpcClient<Greeter.IGreeterClient, Greeter.GreeterClient>((_, o) => o.Address = _address);

        // Assert
        _services.Should().ContainSingle(d => d.ServiceType == typeof(Greeter.IGreeterClient))
            .Which.Lifetime.Should().Be(ServiceLifetime.Transient);
    }

    [Fact]
    public void RegistersInterfaceWithoutConfiguration()
    {
        // Act
        _services.AddGrpcClient<Greeter.IGreeterClient, Greeter.GreeterClient>();

        // Assert
        _services.Should().Contain(d => d.ServiceType == typeof(Greeter.IGreeterClient));
    }

    [Fact]
    public void ResolvesInterfaceThroughNamedClient()
    {
        // Arrange
        var created = 0;
        var builder = _services.AddGrpcClient<Greeter.IGreeterClient, Greeter.GreeterClient>("greeter", o =>
        {
            o.Address = _address;
            o.Creator = invoker =>
            {
                created++;
                return new Greeter.GreeterClient(invoker);
            };
        });
        using var provider = _services.BuildServiceProvider();

        // Act
        var client = provider.GetRequiredService<Greeter.IGreeterClient>();

        // Assert
        client.Should().BeOfType<Greeter.GreeterClient>();
        builder.Name.Should().Be("greeter");
        created.Should().Be(1, "the interface has to be created through the named client configuration");
    }

    [Fact]
    public void NamedClientWithServiceProviderConfiguration()
    {
        // Arrange
        _services.AddSingleton(_address);
        _services.AddGrpcClient<Greeter.IGreeterClient, Greeter.GreeterClient>(
            "greeter",
            (provider, o) => o.Address = provider.GetRequiredService<Uri>());
        using var provider = _services.BuildServiceProvider();

        // Act
        var client = provider.GetRequiredService<Greeter.IGreeterClient>();

        // Assert
        client.Should().BeOfType<Greeter.GreeterClient>();
    }

    [Fact]
    public async Task ReturnedBuilderConfiguresTheSameClient()
    {
        // Arrange
        var interceptor = new CountingInterceptor();
        _services
            .AddGrpcClient<Greeter.IGreeterClient, Greeter.GreeterClient>(o => o.Address = _address)
            .AddInterceptor(() => interceptor);
        using var provider = _services.BuildServiceProvider();
        var client = provider.GetRequiredService<Greeter.IGreeterClient>();

        // Act
        // The call fails (nothing listens on the address), but it has to go through the configured interceptor.
        await Record.ExceptionAsync(() => client.SayHelloAsync(new HelloRequest(), new CallOptions(deadline: DateTime.UtcNow.AddMilliseconds(1))));

        // Assert
        interceptor.Calls.Should().Be(1);
    }

    [Fact]
    public void ConsumerReceivesInterface()
    {
        // Arrange
        _services.AddGrpcClient<Greeter.IGreeterClient, Greeter.GreeterClient>(o => o.Address = _address);
        _services.AddTransient<Consumer>();
        using var provider = _services.BuildServiceProvider();

        // Act
        var consumer = provider.GetRequiredService<Consumer>();

        // Assert
        consumer.Client.Should().BeOfType<Greeter.GreeterClient>();
    }

    private sealed class Consumer(Greeter.IGreeterClient client)
    {
        public Greeter.IGreeterClient Client { get; } = client;
    }

    private sealed class CountingInterceptor : Interceptor
    {
        public int Calls { get; private set; }

        public override AsyncUnaryCall<TResponse> AsyncUnaryCall<TRequest, TResponse>(
            TRequest request,
            ClientInterceptorContext<TRequest, TResponse> context,
            AsyncUnaryCallContinuation<TRequest, TResponse> continuation)
        {
            Calls++;
            return continuation(request, context);
        }
    }
}
