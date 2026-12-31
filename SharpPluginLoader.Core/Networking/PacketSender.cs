using SharpPluginLoader.Core.Entities;

namespace SharpPluginLoader.Core.Networking;

/// <summary>
/// The player who sent a packet.
/// </summary>
/// <param name="MemberIndex">The index of the player in the session. It can be a different one in another session.</param>
/// <param name="Session">
/// The session the packet was sent in. Always correct for a <see cref="CustomPacket"/>, but other packets made by plugins
/// usually have <see cref="SessionIndex.Current"/> here.
/// </param>
public readonly record struct PacketSender(uint MemberIndex, SessionIndex Session)
{
    /// <summary>
    /// Replies to the sender with the given packet. Equivalent to: <code>packet.SendTo(sender)</code>
    /// </summary>
    /// <param name="packet">The packet to reply with.</param>
    public void ReplyWith(IPacket packet) => Network.SendToMember(packet, MemberIndex, Session);

    /// <summary>
    /// Gets the player who sent the packet. Equivalent to: <code>Network.GetPlayer(sender.MemberIndex, sender.Session)</code>
    /// </summary>
    /// <returns>The player, or <see langword="null"/> if their character isn't loaded.</returns>
    public Player? GetPlayer() => Network.GetPlayer(MemberIndex, Session);
}
