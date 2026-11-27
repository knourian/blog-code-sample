using System.Net.Http.Json;

namespace BoundedIoDemo;

public static class ItemRequests
{
    public static async Task<Item[]> SequentialAsync(HttpClient client, int[] ids)
    {
        Validate(client, ids);
        var items = new List<Item>();
        foreach (var id in ids)
            items.Add(await FetchAsync(client, id));

        return items.ToArray();
    }

    public static Task<Item[]> UnboundedAsync(HttpClient client, int[] ids)
    {
        Validate(client, ids);
        return Task.WhenAll(ids.Select(id => FetchAsync(client, id)).ToArray());
    }

    public static async Task<Item[]> BoundedAsync(HttpClient client, int[] ids, int maxConcurrency)
    {
        Validate(client, ids);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxConcurrency);
        using var slots = new SemaphoreSlim(maxConcurrency, maxConcurrency);

        var tasks = ids.Select(async id =>
        {
            await slots.WaitAsync();
            try
            {
                return await FetchAsync(client, id);
            }
            finally
            {
                slots.Release();
            }
        }).ToArray();

        return await Task.WhenAll(tasks);
    }

    private static async Task<Item> FetchAsync(HttpClient client, int id) =>
        await client.GetFromJsonAsync<Item>($"items/{id}")
        ?? throw new InvalidDataException($"Item {id} returned a null response.");

    private static void Validate(HttpClient client, int[] ids)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(ids);
        if (ids.Any(id => id <= 0))
            throw new ArgumentOutOfRangeException(nameof(ids), "Item IDs must be positive.");
    }
}
