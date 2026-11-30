using System.Threading.Channels;

namespace CastleWars.Server.Infrastructure;

/// <summary>
/// Wakes the WebSocket for one account after a committed city change.
/// This is not a world simulation. The socket then asks the database, which settles from timestamps.
/// </summary>
public sealed class CityNotifier
{
    private readonly object _gate = new();
    private readonly Dictionary<Guid, List<Channel<byte>>> _listeners = new();

    public ChannelReader<byte> Subscribe(Guid accountId)
    {
        var channel = Channel.CreateBounded<byte>(new BoundedChannelOptions(8)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true
        });
        lock (_gate)
        {
            if (!_listeners.TryGetValue(accountId, out var list))
            {
                list = new List<Channel<byte>>();
                _listeners[accountId] = list;
            }
            list.Add(channel);
        }
        return channel.Reader;
    }

    public void Unsubscribe(Guid accountId, ChannelReader<byte> reader)
    {
        lock (_gate)
        {
            if (!_listeners.TryGetValue(accountId, out var list)) return;
            list.RemoveAll(channel => channel.Reader == reader);
            if (list.Count == 0) _listeners.Remove(accountId);
        }
    }

    public void Poke(Guid accountId)
    {
        List<Channel<byte>>? copy;
        lock (_gate)
        {
            if (!_listeners.TryGetValue(accountId, out var list)) return;
            copy = list.ToList();
        }
        foreach (var channel in copy)
        {
            channel.Writer.TryWrite(1);
        }
    }
}
