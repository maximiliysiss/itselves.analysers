using System.Collections.Concurrent;
using System.Threading.Channels;
using Grpc.Core;
using Itselves.Analysers.Grpc.Tests.Protos;

namespace Itselves.Analysers.Grpc.Tests.Fakes;

/// <summary>
/// In-memory implementation of the Greeter service on the <see cref="CallInvoker"/> level, so the generated client can be
/// exercised end-to-end without a network.
/// </summary>
internal sealed class FakeGreeterCallInvoker : CallInvoker
{
    public const string FailingName = "fail";
    public const int InfiniteCount = -1;

    private int _startedCalls;
    private int _disposedCalls;

    public ConcurrentQueue<CallOptions> Options { get; } = new();

    public ConcurrentQueue<string> ReceivedNames { get; } = new();

    public int StartedCalls => Volatile.Read(ref _startedCalls);

    public int DisposedCalls => Volatile.Read(ref _disposedCalls);

    public bool RequestStreamCompleted { get; private set; }

    public override TResponse BlockingUnaryCall<TRequest, TResponse>(
        Method<TRequest, TResponse> method,
        string? host,
        CallOptions options,
        TRequest request)
        => throw new NotSupportedException();

    public override AsyncUnaryCall<TResponse> AsyncUnaryCall<TRequest, TResponse>(
        Method<TRequest, TResponse> method,
        string? host,
        CallOptions options,
        TRequest request)
    {
        var call = Start(options);
        var name = ((HelloRequest)(object)request).Name;
        ReceivedNames.Enqueue(name);

        var response = name == FailingName
            ? Task.FromException<TResponse>(new RpcException(new Status(StatusCode.NotFound, "Unknown name")))
            : Task.FromResult(Reply<TResponse>($"Hello {name}"));

        return new AsyncUnaryCall<TResponse>(response, Headers(), Ok, Trailers, call.Dispose);
    }

    public override AsyncServerStreamingCall<TResponse> AsyncServerStreamingCall<TRequest, TResponse>(
        Method<TRequest, TResponse> method,
        string? host,
        CallOptions options,
        TRequest request)
    {
        var call = Start(options);
        var hello = (HelloRequest)(object)request;
        ReceivedNames.Enqueue(hello.Name);

        var channel = Channel.CreateBounded<TResponse>(1);
        _ = ProduceAsync();

        return new AsyncServerStreamingCall<TResponse>(
            new ChannelStreamReader<TResponse>(channel.Reader, call.Token),
            Headers(),
            Ok,
            Trailers,
            call.Dispose);

        async Task ProduceAsync()
        {
            try
            {
                for (var i = 1; hello.Count == InfiniteCount || i <= hello.Count; i++)
                    await channel.Writer.WriteAsync(Reply<TResponse>($"Hello {hello.Name} #{i}"), call.Token);

                channel.Writer.Complete();
            }
            catch (OperationCanceledException)
            {
                channel.Writer.TryComplete();
            }
        }
    }

    public override AsyncClientStreamingCall<TRequest, TResponse> AsyncClientStreamingCall<TRequest, TResponse>(
        Method<TRequest, TResponse> method,
        string? host,
        CallOptions options)
    {
        var call = Start(options);
        var names = new List<string>();
        var response = new TaskCompletionSource<TResponse>(TaskCreationOptions.RunContinuationsAsynchronously);

        var writer = new CallbackStreamWriter<TRequest>(
            request =>
            {
                var name = ((HelloRequest)(object)request!).Name;
                ReceivedNames.Enqueue(name);
                names.Add(name);
            },
            () =>
            {
                RequestStreamCompleted = true;
                response.TrySetResult(Reply<TResponse>($"Hello {string.Join(", ", names)}"));
            });

        return new AsyncClientStreamingCall<TRequest, TResponse>(writer, response.Task, Headers(), Ok, Trailers, call.Dispose);
    }

    public override AsyncDuplexStreamingCall<TRequest, TResponse> AsyncDuplexStreamingCall<TRequest, TResponse>(
        Method<TRequest, TResponse> method,
        string? host,
        CallOptions options)
    {
        var call = Start(options);
        var responses = Channel.CreateUnbounded<TResponse>();

        var writer = new CallbackStreamWriter<TRequest>(
            request =>
            {
                var name = ((HelloRequest)(object)request!).Name;
                ReceivedNames.Enqueue(name);
                responses.Writer.TryWrite(Reply<TResponse>($"Hello {name}"));
            },
            () =>
            {
                RequestStreamCompleted = true;
                responses.Writer.TryComplete();
            });

        return new AsyncDuplexStreamingCall<TRequest, TResponse>(
            writer,
            new ChannelStreamReader<TResponse>(responses.Reader, call.Token),
            Headers(),
            Ok,
            Trailers,
            call.Dispose);
    }

    private FakeCall Start(CallOptions options)
    {
        Interlocked.Increment(ref _startedCalls);
        Options.Enqueue(options);
        return new FakeCall(options.CancellationToken, () => Interlocked.Increment(ref _disposedCalls));
    }

    private static TResponse Reply<TResponse>(string message) => (TResponse)(object)new HelloReply { Message = message };

    private static Task<Metadata> Headers() => Task.FromResult(new Metadata());

    private static Status Ok() => Status.DefaultSuccess;

    private static Metadata Trailers() => new();

    /// <summary>Server side state of one call: cancelled when the client cancels or disposes the call.</summary>
    private sealed class FakeCall(CancellationToken clientToken, Action onDispose)
    {
        private readonly CancellationTokenSource _cancellation = CancellationTokenSource.CreateLinkedTokenSource(clientToken);
        private int _disposed;

        public CancellationToken Token => _cancellation.Token;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 1)
                return;

            _cancellation.Cancel();
            onDispose();
        }
    }
}
