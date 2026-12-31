using System.Reflection;

namespace SharpPluginLoader.Core.Networking;

/// <summary>
/// Declares the name of a <see cref="CustomPacket"/>.
/// </summary>
/// <param name="name">
/// The name of the packet, which its id is generated from. Should be unique, e.g. "MyMod.MyPacket".
/// </param>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class CustomPacketAttribute(string name) : Attribute
{
    public string Name { get; } = name;
}

/// <summary>
/// The base class of packets that are made by plugins. Derived classes need a <see cref="CustomPacketAttribute"/>.
/// Use <see cref="Network.RegisterHandler{T}"/> to receive them.
/// </summary>
/// <remarks>
/// All public properties that have a setter are sent. They can be numbers, enums, strings, structs without references,
/// and arrays or lists of those. For anything else override <see cref="Serialize"/> and <see cref="Deserialize"/>.
/// </remarks>
public abstract class CustomPacket : IPacket
{
    protected CustomPacket()
    {
        Info = GetType().GetCustomAttribute<CustomPacketAttribute>()
            ?? throw new InvalidOperationException($"{GetType().Name} is missing a [CustomPacket] attribute");
    }

    /// <summary>
    /// Sends the packet to everyone else in the session. Does nothing if there is no such session.
    /// </summary>
    /// <param name="session">The session to send the packet to.</param>
    public void Send(SessionIndex session = SessionIndex.Current) => Network.SendPacket(this, targetSession: session);

    /// <summary>
    /// Sends the packet to a single player.
    /// </summary>
    /// <param name="memberIndex">The index of the player in the session.</param>
    /// <param name="session">The session to send the packet to.</param>
    public void SendTo(uint memberIndex, SessionIndex session = SessionIndex.Current)
        => Network.SendToMember(this, memberIndex, session);

    /// <summary>
    /// Sends the packet to a player that a packet was received from.
    /// </summary>
    public void SendTo(PacketSender player) => SendTo(player.MemberIndex, player.Session);

    /// <summary>
    /// Sends the packet to yourself, e.g. to test a handler without a second player. Does nothing when offline.
    /// </summary>
    /// <param name="session">The session to send the packet to.</param>
    public void SendToSelf(SessionIndex session = SessionIndex.Current) => Network.SendToSelf(this, session);

    /// <summary>
    /// Writes the contents of the packet. The buffer grows as needed.
    /// </summary>
    protected virtual void Serialize(NetBuffer buffer) => PacketLayout.Get(GetType()).Write(buffer, this);

    /// <summary>
    /// Reads what <see cref="Serialize"/> has written.
    /// </summary>
    protected virtual void Deserialize(NetBuffer buffer) => PacketLayout.Get(GetType()).Read(buffer, this);

    internal CustomPacketAttribute Info { get; }

    // Implemented explicitly so that plugins can use these names for their own properties
    uint IPacket.Id => Utility.MakeDtiId(Info.Name);

    PacketType IPacket.Type => PacketType.Custom;

    int IPacket.RequiredSize
    {
        get
        {
            var buffer = new NetBuffer();
            Serialize(buffer);
            return buffer.Size;
        }
    }

    void IPacket.Serialize(NetBuffer buffer) => Serialize(buffer);

    void IPacket.Deserialize(NetBuffer buffer) => Deserialize(buffer);
}
