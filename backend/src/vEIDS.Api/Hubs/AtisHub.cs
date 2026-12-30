using Microsoft.AspNetCore.SignalR;

namespace vEIDS.Api.Hubs;

public sealed class AtisConnectionTracker
{
    private int _count;

    public int Count => Volatile.Read(ref _count);

    public void OnConnected() => Interlocked.Increment(ref _count);

    public void OnDisconnected()
    {
        int updated;
        do
        {
            updated = Volatile.Read(ref _count);
            if (updated == 0)
                return;
        } while (Interlocked.CompareExchange(ref _count, updated - 1, updated) != updated);
    }
}

public sealed class AtisHub(AtisConnectionTracker tracker) : Hub
{
    public override Task OnConnectedAsync()
    {
        tracker.OnConnected();
        return base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        tracker.OnDisconnected();
        return base.OnDisconnectedAsync(exception);
    }
}
