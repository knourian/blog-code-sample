using BoundedIoDemo;

int[] ids = [8, 3, 6, 1, 4, 7, 2, 5];
await CompareAsync("Sequential", ItemRequests.SequentialAsync, expectedPeak: 1);
await CompareAsync("Unbounded", ItemRequests.UnboundedAsync, expectedPeak: ids.Length);
await CompareAsync("Bounded", (client, batch) => ItemRequests.BoundedAsync(client, batch, 3), expectedPeak: 3);
await CheckFailuresAsync();
await CheckInputsAsync();
Console.WriteLine("All self-checks passed. Controlled HTTP responses.");

async Task CompareAsync(string name, Func<HttpClient, int[], Task<Item[]>> load, int expectedPeak)
{
    using var handler = new DemoHandler(expectedPeak);
    using var client = CreateClient(handler);
    var batch = load(client, ids);
    await handler.Ready.WaitAsync(TimeSpan.FromSeconds(5));
    handler.ReleaseResponses();
    var items = await batch.WaitAsync(TimeSpan.FromSeconds(5));

    Check(handler.Peak == expectedPeak, $"{name} respects its expected active-request count");
    Check(items.Select(item => item.Id).SequenceEqual(ids), $"{name} preserves input order");
    Check(handler.Completed == ids.Length && handler.Active == 0, $"{name} finishes every request");
    Console.WriteLine($"{name}: completed {handler.Completed}; peak active {handler.Peak}");
}

async Task CheckFailuresAsync()
{
    using (var handler = new DemoHandler(readyAfter: 1, failureId: ids[0]))
    using (var client = CreateClient(handler))
    {
        var batch = ItemRequests.BoundedAsync(client, ids, maxConcurrency: 1);
        await handler.Ready.WaitAsync(TimeSpan.FromSeconds(5));
        handler.ReleaseResponses();
        await ExpectAsync<HttpRequestException>(() => batch.WaitAsync(TimeSpan.FromSeconds(5)),
            "an HTTP failure faults the batch instead of returning partial success");
        Check(handler.Completed == ids.Length && handler.Active == 0 && handler.Peak == 1,
            "a failed request releases its permit and the remaining requests finish");
    }

    using (var handler = new DemoHandler(readyAfter: 1, nullId: ids[0]))
    using (var client = CreateClient(handler))
    {
        var batch = ItemRequests.BoundedAsync(client, ids, maxConcurrency: 1);
        await handler.Ready.WaitAsync(TimeSpan.FromSeconds(5));
        handler.ReleaseResponses();
        await ExpectAsync<InvalidDataException>(() => batch.WaitAsync(TimeSpan.FromSeconds(5)),
            "a null item response is rejected");
        Check(handler.Completed == ids.Length && handler.Active == 0,
            "invalid response data also releases its permit");
    }
}

static async Task CheckInputsAsync()
{
    using var handler = new DemoHandler(readyAfter: 1);
    using var client = CreateClient(handler);
    await ExpectAsync<ArgumentOutOfRangeException>(() => ItemRequests.BoundedAsync(client, [1], 0),
        "zero concurrency is rejected");
    await ExpectAsync<ArgumentOutOfRangeException>(() => ItemRequests.BoundedAsync(client, [], 0),
        "invalid concurrency is rejected even for an empty batch");
    await ExpectAsync<ArgumentOutOfRangeException>(() => ItemRequests.BoundedAsync(client, [1], -1),
        "negative concurrency is rejected");
    await ExpectAsync<ArgumentNullException>(() => ItemRequests.BoundedAsync(null!, [1], 1),
        "a null client is rejected");
    await ExpectAsync<ArgumentNullException>(() => ItemRequests.BoundedAsync(client, null!, 1),
        "a null batch is rejected");
    await ExpectAsync<ArgumentOutOfRangeException>(() => ItemRequests.BoundedAsync(client, [1, 0], 1),
        "invalid item IDs are rejected before starting requests");
    var empty = await ItemRequests.BoundedAsync(client, [], 1);
    Check(empty.Length == 0 && handler.Completed == 0 && handler.Active == 0,
        "an empty batch returns no items and validation starts no HTTP work");
}

static HttpClient CreateClient(HttpMessageHandler handler) => new(handler)
{
    BaseAddress = new Uri("https://demo.invalid/"),
    Timeout = TimeSpan.FromSeconds(5)
};

static async Task ExpectAsync<TException>(Func<Task> action, string description) where TException : Exception
{
    try
    {
        await action();
    }
    catch (TException)
    {
        Console.WriteLine($"PASS: {description}");
        return;
    }

    throw new InvalidOperationException($"FAIL: {description}");
}

static void Check(bool condition, string description)
{
    if (!condition)
        throw new InvalidOperationException($"FAIL: {description}");

    Console.WriteLine($"PASS: {description}");
}
