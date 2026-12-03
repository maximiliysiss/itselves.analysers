namespace Itselves.Analysers.Grpc.Tests.Infrastructure;

internal static class TestAsyncEnumerable
{
    public static async IAsyncEnumerable<T> From<T>(params T[] items)
    {
        foreach (var item in items)
        {
            await Task.Yield();
            yield return item;
        }
    }

    public static async Task<List<T>> ToListAsync<T>(this IAsyncEnumerable<T> source)
    {
        var result = new List<T>();
        await foreach (var item in source)
            result.Add(item);
        return result;
    }
}
