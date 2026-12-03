using Grpc.Core;
using Itselves.Analysers.Grpc.Tests.Infrastructure;
using Itselves.Analysers.Grpc.Tests.Protos;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Itselves.Analysers.Grpc.Tests;

/// <summary>
/// Shows the main purpose of the generated interface: code depending on it is tested with plain mocks,
/// without constructing <see cref="AsyncUnaryCall{TResponse}"/> or stream reader fakes.
/// </summary>
public class MockingTests
{
    private readonly Greeter.IGreeterClient _client = Substitute.For<Greeter.IGreeterClient>();
    private readonly GreetingService _service;

    public MockingTests() => _service = new GreetingService(_client);

    [Fact]
    public async Task UnaryCallIsMockedWithTask()
    {
        // Arrange
        _client
            .SayHelloAsync(Arg.Is<HelloRequest>(r => r.Name == "Bob"), Arg.Any<CancellationToken>())
            .Returns(new HelloReply { Message = "Hi Bob" });

        // Act
        var greeting = await _service.GreetAsync("Bob");

        // Assert
        greeting.Should().Be("Hi Bob");
    }

    [Fact]
    public async Task UnaryFailureIsMockedWithException()
    {
        // Arrange
        _client
            .SayHelloAsync(Arg.Any<HelloRequest>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new RpcException(new Status(StatusCode.Unavailable, "down")));

        // Act
        var greeting = await _service.GreetAsync("Bob");

        // Assert
        greeting.Should().Be("unavailable");
    }

    [Fact]
    public async Task ServerStreamIsMockedWithAsyncEnumerable()
    {
        // Arrange
        _client
            .StreamGreetingsAsync(Arg.Any<HelloRequest>(), Arg.Any<CancellationToken>())
            .Returns(TestAsyncEnumerable.From(new HelloReply { Message = "a" }, new HelloReply { Message = "b" }));

        // Act
        var greetings = await _service.GreetManyAsync("Bob", 2);

        // Assert
        greetings.Should().Equal("a", "b");
    }

    [Fact]
    public async Task ClientStreamArgumentsAreInspectable()
    {
        // Arrange
        List<string>? sent = null;
        _client
            .CollectNamesAsync(Arg.Any<IAsyncEnumerable<HelloRequest>>(), Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                sent = (await call.Arg<IAsyncEnumerable<HelloRequest>>().ToListAsync()).Select(r => r.Name).ToList();
                return new HelloReply { Message = "ok" };
            });

        // Act
        await _service.GreetAllAsync(["Alice", "Bob"]);

        // Assert
        sent.Should().Equal("Alice", "Bob");
    }

    /// <summary>Example consumer that depends on the generated interface.</summary>
    private sealed class GreetingService(Greeter.IGreeterClient client)
    {
        public async Task<string> GreetAsync(string name, CancellationToken cancellationToken = default)
        {
            try
            {
                var reply = await client.SayHelloAsync(new HelloRequest { Name = name }, cancellationToken);
                return reply.Message;
            }
            catch (RpcException exception) when (exception.StatusCode == StatusCode.Unavailable)
            {
                return "unavailable";
            }
        }

        public async Task<List<string>> GreetManyAsync(string name, int count, CancellationToken cancellationToken = default)
        {
            var result = new List<string>();
            await foreach (var reply in client.StreamGreetingsAsync(new HelloRequest { Name = name, Count = count }, cancellationToken))
                result.Add(reply.Message);
            return result;
        }

        public Task<HelloReply> GreetAllAsync(IEnumerable<string> names, CancellationToken cancellationToken = default)
            => client.CollectNamesAsync(TestAsyncEnumerable.From(names.Select(n => new HelloRequest { Name = n }).ToArray()), cancellationToken);
    }
}
