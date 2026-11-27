# Bounded concurrent I/O

This .NET 10 sample loads the same eight items in three ways: one request at a time, all at once, and with a limit of three active requests. It uses `SemaphoreSlim` for the limit.

## Run

From the code-sample repository root:

```bash
dotnet run --project 04-bounded-concurrent-io-without-overload/BoundedIoDemo
```

You need the .NET 10 SDK. There are no NuGet packages to install or services to start. Along with its check results, the program prints:

```text
Sequential: completed 8; peak active 1
Unbounded: completed 8; peak active 8
Bounded: completed 8; peak active 3
```

## What the counts mean

`ItemRequests.cs` contains the three versions; `Item.cs` is the response record. The requests go through `DemoHandler.cs`, which holds responses until the check releases them. That keeps requests open long enough to check how many overlap without relying on network timing. It never contacts `https://demo.invalid/`.

The numbers show how many requests ran together, not how fast a real service would answer them. Each check gets its own handler and client. In an application, use a reused or managed `HttpClient` rather than creating one for every item.

`Program.cs` checks the active count, result order, and whether every request finishes. It also checks invalid input, empty batches, and failed responses. The failure check sets the limit to one: if the failed request doesn't release its slot, the remaining requests get stuck and the check times out. A failed check exits with a nonzero code.

## Scope of the limit

Each call creates its own semaphore. Two batches can each stay within their limit and still send more traffic together than the service can handle.

The bounded version also creates a task for every item and keeps the results in an array. It's intended for a finite batch. For a very large input, use a fixed number of workers that take the next item instead of creating all waiting tasks up front.

The sample doesn't limit requests per second or retry failed requests. It has no caller cancellation policy and doesn't hand work to a durable background worker.
