using System.Threading.Channels;
using Grpc.Core;

namespace Itselves.Analysers.Grpc.Tests.Fakes;

/// <summary>Response stream backed by a channel; cancellation surfaces as <see cref="RpcException"/> like in Grpc.Net.Client.</summary>
internal sealed class ChannelStreamReader<T>(ChannelReader<T> reader, CancellationToken callToken) : IAsyncStreamReader<T>
{
    public T Current { get; private set; } = default!;

    public async Task<bool> MoveNext(CancellationToken cancellationToken)
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, callToken);

        try
        {
            if (!await reader.WaitToReadAsync(cancellation.Token) || !reader.TryRead(out var item))
                return false;

            Current = item;
            return true;
        }
        catch (OperationCanceledException)
        {
            throw new RpcException(new Status(StatusCode.Cancelled, "Call canceled by the client."));
        }
    }
}
