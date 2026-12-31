using System.Collections.Concurrent;
using System.Runtime.Loader;

namespace SharpPluginLoader.Core.Networking;

/// <summary>
/// Keeps track of the handlers from <see cref="Network.RegisterHandler{T}"/> and passes the received packets to them.
/// </summary>
internal static class PacketHandlers
{
    public static void Add<T>(Action<T, PacketSender> callback) where T : IPacket, new()
    {
        var handler = new Handler<T>(new T().Id, callback);
        lock (Lock)
            Handlers.Add(handler);
    }

    public static void Remove(AssemblyLoadContext context)
    {
        lock (Lock)
            Handlers.RemoveAll(handler => handler.Context == context);
    }

    public static void Enqueue(uint id, PacketSender sender, ReadOnlySpan<byte> data)
    {
        lock (Lock)
        {
            if (!Handlers.Exists(handler => handler.Id == id))
                return;
        }

        Packets.Enqueue(new ReceivedPacket(id, sender, data.ToArray()));
    }

    public static void Update()
    {
        // Handlers can send packets to their own player, those have to wait for the next update
        for (var count = Packets.Count; count > 0 && Packets.TryDequeue(out var packet); count--)
        {
            Handler[] handlers;
            lock (Lock)
                handlers = [.. Handlers.Where(handler => handler.Id == packet.Id)];

            foreach (var handler in handlers)
                handler.Handle(new NetBuffer(packet.Data), packet.Sender);
        }
    }

    private abstract class Handler(uint id, Delegate callback)
    {
        public uint Id { get; } = id;
        public AssemblyLoadContext? Context { get; } = AssemblyLoadContext.GetLoadContext(callback.Method.Module.Assembly);

        public abstract void Handle(NetBuffer data, PacketSender sender);
    }

    private sealed class Handler<T>(uint id, Action<T, PacketSender> callback) : Handler(id, callback)
        where T : IPacket, new()
    {
        private bool _loggedReadError;

        public override void Handle(NetBuffer data, PacketSender sender)
        {
            T packet;
            try
            {
                packet = PacketBuilder.Build<T>(data);
            }
            catch (Exception e)
            {
                // Only logged once, since usually none of the packets from that player can be read
                if (!_loggedReadError)
                    Log.Error($"Failed to read {typeof(T).Name} from player {sender.MemberIndex}: {e}");

                _loggedReadError = true;
                return;
            }

            try
            {
                callback(packet, sender);
            }
            catch (Exception e)
            {
                Log.Error($"Unhandled exception in the handler of {typeof(T).Name}: {e}");
            }
        }
    }

    private readonly record struct ReceivedPacket(uint Id, PacketSender Sender, byte[] Data);

    private static readonly Lock Lock = new();
    private static readonly List<Handler> Handlers = [];
    private static readonly ConcurrentQueue<ReceivedPacket> Packets = [];
}
