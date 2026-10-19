using System.Threading.Channels;
using IdempotencyDemo;

CheckStore();
await CheckConcurrentGrantsAsync();
await CheckWorkerRetriesAsync();
await CheckWorkerShutdownAsync();

Console.WriteLine("All self-checks passed. State is in memory and is lost when the process exits.");

static void CheckStore()
{
    var store = new PointStore();
    var grant = new GrantPoints("order-1042", "account-7", 100);
    var originalReceipt = store.Apply(grant);
    var replayedReceipt = store.Apply(grant);
    Check(originalReceipt == replayedReceipt && store.GetBalance("account-7") == 100,
        "repeating one grant returns its result and adds points only once");

    Expect<InvalidOperationException>(() => store.Apply(grant with { Points = 200 }),
        "reusing a key with changed points is rejected");
    Check(store.GetBalance("account-7") == 100, "conflicts leave the balance unchanged");

    Expect<ArgumentException>(() => store.Apply(grant with { Key = " " }),
        "blank operation keys are rejected");
    Expect<ArgumentException>(() => store.Apply(grant with { AccountId = " " }),
        "blank account identifiers are rejected");
    Expect<ArgumentOutOfRangeException>(() => store.Apply(grant with { Points = 0 }),
        "zero-point grants are rejected");
    Expect<ArgumentOutOfRangeException>(() => store.Apply(grant with { Points = -1 }),
        "negative-point grants are rejected");
    Expect<ArgumentNullException>(() => store.Apply(null!), "null grants are rejected");
    Check(store.GetBalance("account-7") == 100, "invalid grants do not change the balance");

    store.Apply(new GrantPoints("max", "overflow-account", int.MaxValue));
    Expect<OverflowException>(() => store.Apply(new GrantPoints("extra", "overflow-account", 1)),
        "overflow fails before the balance or completed key changes");
    Check(store.GetBalance("overflow-account") == int.MaxValue,
        "overflow leaves the balance unchanged");
    // Retrying the failed grant must fail again, not return a completed receipt.
    Expect<OverflowException>(() => store.Apply(new GrantPoints("extra", "overflow-account", 1)),
        "a failed grant was not recorded as completed");

    var newGrantReceipt = store.Apply(grant with { Key = "order-1043", Points = 25 });
    Check(newGrantReceipt.Balance == 125, "a different operation key applies a new grant");
    Check(store.Apply(grant) == originalReceipt && store.GetBalance("account-7") == 125,
        "a replay returns the original receipt, not the latest account balance");
    Check(store.Apply(grant with { AccountId = "account-8" }).Balance == 100,
        "operation keys are scoped to an account");
}

static async Task CheckConcurrentGrantsAsync()
{
    var grant = new GrantPoints("order-1042", "account-7", 100);
    var store = new PointStore();
    var attempts = Enumerable.Range(0, 32)
        .Select(_ => Task.Run(() => store.Apply(grant)));

    var receipts = await Task.WhenAll(attempts);
    Check(receipts.All(receipt => receipt == receipts[0]) && store.GetBalance("account-7") == 100,
        "concurrent callers share one applied grant and one receipt");
}

static async Task CheckWorkerRetriesAsync()
{
    var backgroundStore = new PointStore();
    await using (var worker = new PointWorker(backgroundStore))
    {
        var work = new GrantPoints("order-1042", "account-7", 100);
        await ExpectAsync<TimeoutException>(() => worker.ProcessAsync(work, loseAcknowledgement: true),
            "the first delivery loses its acknowledgement after applying the grant");
        Check(backgroundStore.GetBalance("account-7") == 100,
            "the grant succeeded despite the missing acknowledgement");
        var retry = await worker.ProcessAsync(work);
        Check(retry.Balance == 100 && backgroundStore.GetBalance("account-7") == 100,
            "retrying through the worker adds no extra points");
    }

    // Replace the worker, but keep the store and its completed receipts.
    var grant = new GrantPoints("order-1042", "account-7", 100);
    await using (var worker = new PointWorker(backgroundStore))
    {
        await ExpectAsync<InvalidOperationException>(() => worker.ProcessAsync(grant with { Points = 200 }),
            "the worker reports a changed-payload conflict to its caller");

        var nextGrantReceipt = await worker.ProcessAsync(grant with { Key = "order-1043", Points = 25 });
        Check(nextGrantReceipt.Balance == 125, "the worker continues after a rejected delivery");

        var originalReceipt = await worker.ProcessAsync(grant);
        Check(originalReceipt.Balance == 100 && backgroundStore.GetBalance("account-7") == 125,
            "the worker replays the saved receipt after later grants");

        var newKeyReceipt = await worker.ProcessAsync(grant with { Key = "retry-with-wrong-new-key" });
        Check(newKeyReceipt.Balance == 225, "a fresh key is a new grant, not a retry");
        Console.WriteLine(
            $"Original receipt: {originalReceipt.Balance}; current balance after new-key grant: {newKeyReceipt.Balance}");
    }
}

static async Task CheckWorkerShutdownAsync()
{
    var grant = new GrantPoints("order-1042", "account-7", 100);
    var boundedStore = new PointStore();
    var boundedWorker = new PointWorker(boundedStore);
    var pendingDeliveries = Enumerable.Range(0, 24)
        .Select(index => boundedWorker.ProcessAsync(new GrantPoints($"order-{index}", "account-7", 1)))
        .ToArray();

    await Task.WhenAll(pendingDeliveries);
    await boundedWorker.DisposeAsync();

    Check(boundedStore.GetBalance("account-7") == 24, "bounded worker processes every submitted grant");
    await ExpectAsync<ChannelClosedException>(
        () => boundedWorker.ProcessAsync(grant),
        "a closed worker rejects new deliveries");
}

static async Task ExpectAsync<TException>(Func<Task> action, string description) where TException : Exception
{
    try
    {
        await action();
    }
    catch (TException)
    {
        Check(true, description);
        return;
    }

    throw new InvalidOperationException($"FAIL: {description}");
}

static void Expect<TException>(Action action, string description) where TException : Exception
{
    try
    {
        action();
    }
    catch (TException)
    {
        Check(true, description);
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
