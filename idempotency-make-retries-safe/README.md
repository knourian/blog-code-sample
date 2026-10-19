# Idempotency: Make Retries Safe

This .NET 10 console sample grants points to an account and retries the same grant without adding points twice. A bounded `Channel<T>` passes deliveries to a background worker. The solution has one project and needs no NuGet packages, broker, or database.

## Run

From the `code-samples` repository root:

```bash
dotnet run --project idempotency-make-retries-safe/IdempotencyDemo
```

Or from this sample folder:

```bash
dotnet build Idempotency.sln --configuration Release --warnaserror
dotnet run --project IdempotencyDemo --configuration Release
```

Running the program also runs its self-checks. A failed check throws and exits with a nonzero code, so you don't need a separate test project or framework.

## What happens

A grant adds 100 points, then the worker deliberately reports a simulated lost acknowledgement. The caller retries the same account and operation key. The store returns the original receipt without adding another 100 points.

The program also checks input validation, changed-payload conflicts, and overflow before either dictionary changes. It exercises concurrent store callers, separate account scopes, and new grants. Worker checks cover bounded processing, rejection after shutdown, and continued processing after a rejected delivery.

Retrying an earlier grant after a later one returns the original receipt, not the current balance. Submitting it with a fresh key applies another grant.

## Source map

- `Program.cs`: runnable demonstration and self-checks.
- `GrantPoints.cs` and `GrantResult.cs`: operation input and saved receipt.
- `PointStore.cs`: validation, account/key identity, payload comparison, and the locked state change.
- `PointWorker.cs`: bounded producer/consumer processing and simulated acknowledgement loss.

## Limits

Balances, queued deliveries, and receipts live in memory and disappear on restart. Callers must share one `PointStore` instance to use the same lock and receipt map. The lock cannot roll back the two dictionary writes if a runtime failure interrupts them.

The worker consumes deliveries asynchronously within the process; it isn't a durable queue or a dedicated thread. The demo caller submits one retry. The worker does not redeliver messages automatically. The acknowledgement-loss switch raises an exception at a fixed point after the grant succeeds; it does not implement a network timeout.

The demo keeps every receipt until it exits. A production version needs durable storage that saves the business change and receipt in one transaction, with a shared uniqueness constraint. It also needs rules for key scope and retention, and separate handling for external effects. This store is not suitable for durable financial or reward accounting.

The English post draft is at `posts/en/idempotency-make-retries-safe/index.md` in the Blog repository. GitHub links in the draft point to the intended file locations; these new files are local until reviewed, committed, and pushed by the author.
