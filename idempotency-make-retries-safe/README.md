# Idempotency: Make Retries Safe

This .NET 10 sample adds points to an account, loses the acknowledgement, then retries the same grant. The account gets the points once; the retry returns the saved receipt. Deliveries reach the worker through a bounded `Channel<T>`.

## Run

From the `code-samples` repository root:

```bash
dotnet run --project idempotency-make-retries-safe/IdempotencyDemo
```

Or from this sample folder:

```bash
dotnet build Idempotency.slnx --configuration Release --warnaserror
dotnet run --project IdempotencyDemo --configuration Release
```

You need the .NET 10 SDK, but no NuGet packages, broker, or database. Running the program also runs the checks. A failed check throws and exits with a nonzero code.

## A retry after a lost acknowledgement

The first delivery adds 100 points. The worker then throws a simulated timeout before returning the receipt. Retrying with the same account and operation key returns that receipt without adding another 100 points.

That receipt still describes the original grant after later grants change the balance. Retrying with a fresh key is different: the store treats it as a new grant and adds the points again. Reusing a key with a different points value fails.

The program checks those cases along with concurrent callers, separate accounts, invalid input, and overflow. Invalid grants and overflow must fail before either dictionary changes. It also submits work through the bounded channel, checks that the worker continues after a rejected delivery, and checks that a closed worker rejects new deliveries.

## Files

- `Program.cs` runs the example and checks the results.
- `GrantPoints.cs` and `GrantResult.cs` hold the request and receipt.
- `PointStore.cs` checks the grant, finds earlier receipts, and updates the balance under a lock.
- `PointWorker.cs` reads deliveries from the channel and can simulate a lost acknowledgement.

## Storage and worker limits

Everything is in memory. Balances, queued deliveries, and receipts disappear when the process exits. Callers must share one `PointStore` to share its lock and receipts. The lock keeps callers from interleaving the update, but it can't roll back a runtime failure between the balance write and receipt write.

The worker reads deliveries asynchronously; it doesn't own a dedicated thread or a durable queue. The caller makes one retry in the example. The worker doesn't retry failed deliveries by itself. Its acknowledgement-loss switch throws at a fixed point after the grant succeeds, rather than simulating an actual network timeout.

Receipts stay in memory until the process exits. For real account balances, the business change and receipt need to be saved together in durable storage, with a shared uniqueness constraint. Key scope, receipt retention, and external effects also need their own rules. This in-memory store isn't suitable for durable financial or reward accounting.

The related article is `posts/en/idempotency-make-retries-safe/index.md` in the Blog repository.
