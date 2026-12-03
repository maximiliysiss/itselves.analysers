using System.Runtime.CompilerServices;
using Grpc.Core;
using Itselves.Analysers.Grpc.Tests.Fakes;
using Itselves.Analysers.Grpc.Tests.Infrastructure;
using Itselves.Analysers.Grpc.Tests.Protos;
using Itselves.Analysers.Grpc.Tests.Protos.Internal;

namespace Itselves.Analysers.Grpc.Tests;

/// <summary>
/// Runs the interface generated for clients produced by Grpc.Tools against an in-memory call invoker.
/// </summary>
public class GeneratedClientTests
{
    private readonly FakeGreeterCallInvoker _invoker = new();
    private readonly Greeter.IGreeterClient _client;

    public GeneratedClientTests() => _client = new Greeter.GreeterClient(_invoker);

    [Fact]
    public void ClientImplementsGeneratedInterface()
    {
        // Arrange
        var clientType = typeof(Greeter.GreeterClient);
        var interfaceType = typeof(Greeter.IGreeterClient);

        // Act
        var isNestedPublic = interfaceType.IsNestedPublic;

        // Assert
        clientType.Should().Implement<Greeter.IGreeterClient>();
        isNestedPublic.Should().BeTrue();
    }

    [Fact]
    public void InterfaceKeepsClientAccessibility()
    {
        // Arrange
        var clientType = typeof(Calculator.CalculatorClient);
        var interfaceType = typeof(Calculator.ICalculatorClient);

        // Act
        var isVisible = interfaceType.IsVisible;

        // Assert
        clientType.Should().Implement<Calculator.ICalculatorClient>();

        // Grpc.Tools with Access="Internal" makes the container internal, so the interface is not visible outside the assembly.
        isVisible.Should().BeFalse();
    }

    [Fact]
    public void InterfaceExposesSimplifiedSignatures()
    {
        // Arrange
        var interfaceType = typeof(Greeter.IGreeterClient);

        // Act
        var methods = interfaceType.GetMethods();

        // Assert
        methods.Should().HaveCount(8, "every RPC has a CancellationToken and a CallOptions overload");
        methods.Select(m => m.Name).Distinct().Should().BeEquivalentTo("SayHelloAsync", "StreamGreetingsAsync", "CollectNamesAsync", "ChatAsync");

        methods.Where(m => m.Name is "SayHelloAsync" or "CollectNamesAsync")
            .Should().AllSatisfy(m => m.ReturnType.Should().Be<Task<HelloReply>>());
        methods.Where(m => m.Name is "StreamGreetingsAsync" or "ChatAsync")
            .Should().AllSatisfy(m => m.ReturnType.Should().Be<IAsyncEnumerable<HelloReply>>());
        methods.Where(m => m.Name is "CollectNamesAsync" or "ChatAsync")
            .Should().AllSatisfy(m => m.GetParameters()[0].ParameterType.Should().Be<IAsyncEnumerable<HelloRequest>>());
    }

    [Fact]
    public async Task UnaryReturnsResponse()
    {
        // Arrange
        var request = new HelloRequest { Name = "Bob" };

        // Act
        var reply = await _client.SayHelloAsync(request);

        // Assert
        reply.Message.Should().Be("Hello Bob");
        _invoker.DisposedCalls.Should().Be(1);
    }

    [Fact]
    public async Task UnaryPassesCancellationToken()
    {
        // Arrange
        using var cancellation = new CancellationTokenSource();
        var request = new HelloRequest { Name = "Bob" };

        // Act
        await _client.SayHelloAsync(request, cancellation.Token);

        // Assert
        _invoker.Options.Should().ContainSingle().Which.CancellationToken.Should().Be(cancellation.Token);
    }

    [Fact]
    public async Task UnaryPassesCallOptions()
    {
        // Arrange
        var headers = new Metadata { { "x-test", "value" } };
        var deadline = DateTime.UtcNow.AddMinutes(1);
        var request = new HelloRequest { Name = "Bob" };

        // Act
        await _client.SayHelloAsync(request, new CallOptions(headers, deadline));

        // Assert
        var options = _invoker.Options.Should().ContainSingle().Subject;
        options.Headers.Should().BeSameAs(headers);
        options.Deadline.Should().Be(deadline);
    }

    [Fact]
    public async Task UnaryPropagatesRpcException()
    {
        // Arrange
        var request = new HelloRequest { Name = FakeGreeterCallInvoker.FailingName };

        // Act
        var act = () => _client.SayHelloAsync(request);

        // Assert
        (await act.Should().ThrowAsync<RpcException>()).Which.StatusCode.Should().Be(StatusCode.NotFound);
        _invoker.DisposedCalls.Should().Be(1);
    }

    [Fact]
    public async Task ServerStreamingYieldsAllResponses()
    {
        // Arrange
        var request = new HelloRequest { Name = "Bob", Count = 3 };

        // Act
        var replies = await _client.StreamGreetingsAsync(request).ToListAsync();

        // Assert
        replies.Select(r => r.Message).Should().Equal("Hello Bob #1", "Hello Bob #2", "Hello Bob #3");
        _invoker.DisposedCalls.Should().Be(1);
    }

    [Fact]
    public async Task ServerStreamingStartsCallOnEnumeration()
    {
        // Arrange
        var replies = _client.StreamGreetingsAsync(new HelloRequest { Name = "Bob", Count = 1 });
        var startedBeforeEnumeration = _invoker.StartedCalls;

        // Act
        await replies.ToListAsync();

        // Assert
        startedBeforeEnumeration.Should().Be(0);
        _invoker.StartedCalls.Should().Be(1);
    }

    [Fact]
    public async Task ServerStreamingDisposesCallWhenConsumerStopsEarly()
    {
        // Arrange
        var request = new HelloRequest { Name = "Bob", Count = FakeGreeterCallInvoker.InfiniteCount };
        var replies = new List<string>();

        // Act
        await foreach (var reply in _client.StreamGreetingsAsync(request))
        {
            replies.Add(reply.Message);
            if (replies.Count == 2)
                break;
        }

        // Assert
        replies.Should().Equal("Hello Bob #1", "Hello Bob #2");
        _invoker.DisposedCalls.Should().Be(1);
    }

    [Fact]
    public async Task ServerStreamingHonorsMethodCancellationToken()
    {
        // Arrange
        using var cancellation = new CancellationTokenSource();
        var request = new HelloRequest { Name = "Bob", Count = FakeGreeterCallInvoker.InfiniteCount };

        // Act
        var act = async () =>
        {
            await foreach (var _ in _client.StreamGreetingsAsync(request, cancellation.Token))
                await cancellation.CancelAsync();
        };

        // Assert
        (await act.Should().ThrowAsync<RpcException>()).Which.StatusCode.Should().Be(StatusCode.Cancelled);
        _invoker.DisposedCalls.Should().Be(1);
    }

    [Fact]
    public async Task ServerStreamingHonorsEnumeratorCancellationToken()
    {
        // Arrange
        using var cancellation = new CancellationTokenSource();
        var request = new HelloRequest { Name = "Bob", Count = FakeGreeterCallInvoker.InfiniteCount };

        // Act
        var act = async () =>
        {
            await foreach (var _ in _client.StreamGreetingsAsync(request).WithCancellation(cancellation.Token))
                await cancellation.CancelAsync();
        };

        // Assert
        (await act.Should().ThrowAsync<RpcException>()).Which.StatusCode.Should().Be(StatusCode.Cancelled);
    }

    [Fact]
    public async Task ClientStreamingSendsAllRequestsAndReturnsResponse()
    {
        // Arrange
        var requests = TestAsyncEnumerable.From(
            new HelloRequest { Name = "Alice" },
            new HelloRequest { Name = "Bob" },
            new HelloRequest { Name = "Carol" });

        // Act
        var reply = await _client.CollectNamesAsync(requests);

        // Assert
        reply.Message.Should().Be("Hello Alice, Bob, Carol");
        _invoker.RequestStreamCompleted.Should().BeTrue();
        _invoker.DisposedCalls.Should().Be(1);
    }

    [Fact]
    public async Task ClientStreamingPassesCallOptions()
    {
        // Arrange
        var headers = new Metadata { { "x-test", "value" } };
        var requests = TestAsyncEnumerable.From(new HelloRequest { Name = "Alice" });

        // Act
        await _client.CollectNamesAsync(requests, new CallOptions(headers));

        // Assert
        _invoker.Options.Should().ContainSingle().Which.Headers.Should().BeSameAs(headers);
    }

    [Fact]
    public async Task DuplexStreamingExchangesMessages()
    {
        // Arrange
        var requests = TestAsyncEnumerable.From(new HelloRequest { Name = "Alice" }, new HelloRequest { Name = "Bob" });

        // Act
        var replies = await _client.ChatAsync(requests).ToListAsync();

        // Assert
        replies.Select(r => r.Message).Should().Equal("Hello Alice", "Hello Bob");
        _invoker.RequestStreamCompleted.Should().BeTrue();
        _invoker.DisposedCalls.Should().Be(1);
    }

    [Fact]
    public async Task DuplexStreamingRethrowsRequestSourceFailure()
    {
        // Arrange
        var requests = FailingRequests();

        // Act
        var act = () => _client.ChatAsync(requests).ToListAsync();

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("Request source failed");
        _invoker.DisposedCalls.Should().Be(1);

        static async IAsyncEnumerable<HelloRequest> FailingRequests()
        {
            yield return new HelloRequest { Name = "Alice" };
            await Task.Yield();
            throw new InvalidOperationException("Request source failed");
        }
    }

    [Fact]
    public async Task DuplexStreamingCancelsPendingRequestsWhenConsumerStopsEarly()
    {
        // Arrange
        var requestsCancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var replies = new List<string>();

        // Act
        await foreach (var reply in _client.ChatAsync(EndlessRequests(default)))
        {
            replies.Add(reply.Message);
            break;
        }

        // Assert
        replies.Should().Equal("Hello Alice");
        await requestsCancelled.Awaiting(t => t.Task).Should().CompleteWithinAsync(TimeSpan.FromSeconds(5));
        _invoker.DisposedCalls.Should().Be(1);

        async IAsyncEnumerable<HelloRequest> EndlessRequests([EnumeratorCancellation] CancellationToken cancellationToken)
        {
            yield return new HelloRequest { Name = "Alice" };

            try
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }
            finally
            {
                requestsCancelled.TrySetResult();
            }
        }
    }
}
