using Grpc.Core;

namespace Itselves.Analysers.Grpc.Tests.Fakes;

/// <summary>Request stream that hands every message to a callback.</summary>
internal sealed class CallbackStreamWriter<T>(Action<T> onWrite, Action onComplete) : IClientStreamWriter<T>
{
    private bool _completed;

    public WriteOptions? WriteOptions { get; set; }

    public Task WriteAsync(T message)
    {
        if (_completed)
            throw new InvalidOperationException("Request stream is already completed.");

        onWrite(message);
        return Task.CompletedTask;
    }

    public Task CompleteAsync()
    {
        _completed = true;
        onComplete();
        return Task.CompletedTask;
    }
}
