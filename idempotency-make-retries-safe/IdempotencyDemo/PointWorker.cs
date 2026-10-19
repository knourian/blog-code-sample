using System.Threading.Channels;

namespace IdempotencyDemo;

public sealed class PointWorker : IAsyncDisposable
{
    private readonly PointStore store;
    private readonly Channel<Delivery> inbox = Channel.CreateBounded<Delivery>(
        new BoundedChannelOptions(16) { SingleReader = true, FullMode = BoundedChannelFullMode.Wait });
    private readonly Task processing;

    public PointWorker(PointStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        this.store = store;
        processing = ConsumeAsync();
    }

    public async Task<GrantResult> ProcessAsync(GrantPoints grant, bool loseAcknowledgement = false)
    {
        var completion = new TaskCompletionSource<GrantResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        await inbox.Writer.WriteAsync(new Delivery(grant, loseAcknowledgement, completion));
        return await completion.Task;
    }

    private async Task ConsumeAsync()
    {
        await foreach (var delivery in inbox.Reader.ReadAllAsync())
        {
            try
            {
                var result = store.Apply(delivery.Grant);
                if (delivery.LoseAcknowledgement)
                    throw new TimeoutException("Simulated acknowledgement loss after the grant succeeded.");

                delivery.Completion.SetResult(result);
            }
            catch (Exception error) when (error is ArgumentException or InvalidOperationException or OverflowException or TimeoutException)
            {
                delivery.Completion.SetException(error);
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        inbox.Writer.TryComplete();
        await processing;
    }

    private sealed record Delivery(
        GrantPoints Grant,
        bool LoseAcknowledgement,
        TaskCompletionSource<GrantResult> Completion);
}
