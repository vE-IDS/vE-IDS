using Microsoft.AspNetCore.SignalR;

namespace vEIDS.Api.Hubs;

public interface IAtisClient
{
    Task AtisChanged(string[] airports);
}

public sealed class AtisConnectionTracker
{
    private int _count;
    public bool HasClients => Volatile.Read(ref _count) > 0;
    public void Connect() => Interlocked.Increment(ref _count);
    public void Disconnect() => Interlocked.Decrement(ref _count);
}

public sealed class AtisHub(AtisConnectionTracker tracker) : Hub<IAtisClient>
{
    public const string Route = "/hubs/atis";

    public override Task OnConnectedAsync()
    {
        tracker.Connect();
        return Task.CompletedTask;
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        tracker.Disconnect();
        return Task.CompletedTask;
    }
}
