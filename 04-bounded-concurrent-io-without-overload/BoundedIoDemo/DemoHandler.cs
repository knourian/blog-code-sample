using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text;

namespace BoundedIoDemo;

public sealed class DemoHandler(int readyAfter, int? failureId = null, int? nullId = null) : HttpMessageHandler
{
    private readonly TaskCompletionSource ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int active;
    private int peak;
    private int started;
    private int completed;

    public Task Ready => ready.Task;
    public int Active => Volatile.Read(ref active);
    public int Peak => Volatile.Read(ref peak);
    public int Completed => Volatile.Read(ref completed);

    public void ReleaseResponses() => release.TrySetResult();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var current = Interlocked.Increment(ref active);
        int previous;
        do
        {
            previous = Volatile.Read(ref peak);
            if (current <= previous)
                break;
        } while (Interlocked.CompareExchange(ref peak, current, previous) != previous);

        if (Interlocked.Increment(ref started) >= readyAfter)
            ready.TrySetResult();

        try
        {
            await release.Task.WaitAsync(cancellationToken);
            var id = int.Parse(request.RequestUri!.Segments[^1], CultureInfo.InvariantCulture);
            if (id == failureId)
                return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = id == nullId
                    ? new StringContent("null", Encoding.UTF8, "application/json")
                    : JsonContent.Create(new Item(id, $"Item {id}"))
            };
        }
        finally
        {
            Interlocked.Decrement(ref active);
            Interlocked.Increment(ref completed);
        }
    }
}
