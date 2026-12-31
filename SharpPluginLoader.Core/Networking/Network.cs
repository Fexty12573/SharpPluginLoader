using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using SharpPluginLoader.Core.Entities;
using SharpPluginLoader.Core.Memory;

namespace SharpPluginLoader.Core.Networking
{
    /// <summary>
    /// Provides access to the game's networking system.
    /// </summary>
    public static class Network
    {
        /// <summary>
        /// The sMhNetwork singleton instance.
        /// </summary>
        public static MtObject SingletonInstance => SingletonManager.GetSingleton("sMhNetwork")!;

        /// <summary>
        /// Checks if you are connected to the specified session.
        /// </summary>
        /// <param name="session">The session to check.</param>
        /// <remarks>You can still be connected to the quest session for a while after a quest is over.</remarks>
        public static unsafe bool IsOnline(SessionIndex session = SessionIndex.Current)
            => IsOnlineFunc.InvokeUnsafe(SingletonInstance.Instance, (uint)session) != 0;

        /// <summary>
        /// Checks if you are the host of the specified session. Always false when you are not connected to it.
        /// </summary>
        /// <param name="session">The session to check.</param>
        public static unsafe bool IsHost(SessionIndex session = SessionIndex.Current)
            => IsHostFunc.InvokeUnsafe(SingletonInstance.Instance, (uint)session) != 0;

        /// <summary>
        /// Gets your own member index in the specified session.
        /// </summary>
        /// <param name="session">The session to get the index for.</param>
        /// <returns>Your member index, or <see langword="null"/> if you are not connected to the session.</returns>
        public static unsafe uint? GetMemberIndex(SessionIndex session = SessionIndex.Current)
        {
            if (!IsOnline(session))
                return null;

            var index = GetMemberIndexFunc.InvokeUnsafe(Player.SingletonInstance.Instance, (uint)session);
            return index >= 0 ? (uint)index : null;
        }

        /// <summary>
        /// Gets the player with the given member index.
        /// </summary>
        /// <param name="memberIndex">The index of the player in the session.</param>
        /// <param name="session">The session the index belongs to.</param>
        /// <returns>
        /// The player, or <see langword="null"/> if there is no such member or their character isn't loaded, e.g. because
        /// they are in a different area.
        /// </returns>
        public static unsafe Player? GetPlayer(uint memberIndex, SessionIndex session = SessionIndex.Current)
        {
            if (memberIndex >= MaxMembers)
                return null;

            var player = GetPlayerFunc.InvokeUnsafe(Player.SingletonInstance.Instance, memberIndex, (uint)session);
            return player != 0 ? new Player(player) : null;
        }

        /// <summary>
        /// Sends a packet to other people in the specified session.
        /// </summary>
        /// <param name="packet">The packet to send.</param>
        /// <param name="broadcast">Whether or not to broadcast the packet to everyone in the session.</param>
        /// <param name="memberIndex">If <paramref name="broadcast"/> is false, the index of the member to send the packet to.</param>
        /// <param name="targetSession">The session to send the packet to.</param>
        public static void SendPacket(IPacket packet, bool broadcast = true, uint memberIndex = 0, SessionIndex targetSession = SessionIndex.Current)
        {
            if (broadcast)
                Send(packet, 0xC0, targetSession);
            else if (memberIndex < MaxMembers) // Invalid indices were always ignored here
                SendToMember(packet, memberIndex, targetSession);
        }

        /// <summary>
        /// Registers a function that is called for every packet of the given type that is received.
        /// </summary>
        /// <typeparam name="T">The type of the packet. Can be a <see cref="CustomPacket"/> or any other <see cref="IPacket"/>.</typeparam>
        /// <param name="handler">The function to call, with the packet and the player who sent it.</param>
        /// <remarks>
        /// Handlers are called on the main thread, after <see cref="IPlugin.OnUpdate"/>. They are removed when the plugin is unloaded.
        /// </remarks>
        public static void RegisterHandler<T>(Action<T, PacketSender> handler) where T : IPacket, new()
            => PacketHandlers.Add(handler);

        #region Internal
        internal static void SendToMember(IPacket packet, uint memberIndex, SessionIndex targetSession)
        {
            // The game takes higher values for groups of players
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(memberIndex, MaxMembers);

            Send(packet, memberIndex, targetSession);
        }

        internal static void SendToSelf(IPacket packet, SessionIndex targetSession) => Send(packet, 0x40, targetSession);

        private static unsafe void Send(IPacket packet, uint dst, SessionIndex targetSession)
        {
            var network = SingletonInstance;
            var session = packet.Session;
            if (packet is CustomPacket)
            {
                // The receiver needs to know the actual session to be able to reply
                if (targetSession == SessionIndex.Current)
                    targetSession = (SessionIndex)network.Get<uint>(0x549BC);

                session = targetSession;
            }

            var assembledPacket = PacketBuilder.Build(packet, session);

            fixed (byte* ptr = assembledPacket.Buffer)
                SendPacketFunc.Invoke(network.Instance, (nint)ptr, dst, 0x10, (uint)targetSession);
        }

        private static void SendPacketHook(nint instance, nint packet, uint dst,
            uint option, uint sessionIndex)
        {
            var packetObj = new Packet(packet);
            var isBroadcast = (option & 0x20) == 0 && dst > 0x40;

            foreach (var plugin in PluginManager.Instance.GetPlugins(p => p.OnSendPacket))
            {
                try
                {
                    plugin.OnSendPacket(packetObj, isBroadcast, (SessionIndex)sessionIndex);
                }
                catch (Exception e)
                {
                    LogPluginException(plugin, nameof(IPlugin.OnSendPacket), packetObj.Id, e);
                }
            }

            _sendPacketHook.Original(instance, packet, dst, option, sessionIndex);
        }

        private static void ReceivePacketHook(nint instance, int src, nint data, int dataSize)
        {
            try
            {
                RaiseReceivePacket(src, data, dataSize);
            }
            catch (Exception e)
            {
                // The data comes from other players, so it can be too short to even contain the headers
                Log.Error($"[Core] Failed to read a received packet ({dataSize} bytes): {e}");
            }

            _receivePacketHook.Original(instance, src, data, dataSize);
        }

        private static unsafe void RaiseReceivePacket(int src, nint data, int dataSize)
        {
            var dataOffset = 6;
            var buffer = new NetBuffer(new ReadOnlySpan<byte>((void*)data, dataSize));
            var id = buffer.ReadUInt32();
            var session = buffer.ReadByte();
            var type = buffer.ReadByte();

            if (id == Utility.MakeDtiId("cPacketBase")) // Decoy Header
            {
                id = buffer.ReadUInt32();
                session = buffer.ReadByte();
                type = buffer.ReadByte();
                dataOffset += 6;
            }

            var offsettedData = new ReadOnlySpan<byte>((void*)(data + dataOffset), dataSize - dataOffset);

            foreach (var plugin in PluginManager.Instance.GetPlugins(p => p.OnReceivePacket))
            {
                try
                {
                    plugin.OnReceivePacket(id, (PacketType)type, (SessionIndex)session, new NetBuffer(offsettedData));
                }
                catch (Exception e)
                {
                    LogPluginException(plugin, nameof(IPlugin.OnReceivePacket), id, e);
                }
            }

            PacketHandlers.Enqueue(id, new PacketSender((uint)src, (SessionIndex)session), offsettedData);
        }

        private static void LogPluginException(IPlugin plugin, string callback, uint packetId, Exception e)
        {
            Log.Error($"Unhandled exception in {callback} of plugin {plugin.Name} (packet 0x{packetId:X8}): {e}");
        }

        internal static void Initialize()
        {
            _sendPacketHook = new Hook<SendPacketDelegate>(SendPacketHook, AddressRepository.Get("Network:SendPacket"));
            _receivePacketHook = new Hook<ReceivePacketDelegate>(ReceivePacketHook, AddressRepository.Get("Network:ReceivePacket"));
        }

        private const uint MaxMembers = 16;

        private delegate void SendPacketDelegate(nint instance, nint packet, uint dst, uint option, uint sessionIndex);
        private delegate void ReceivePacketDelegate(nint instance, int src, nint data, int dataSize);

        private static Hook<SendPacketDelegate> _sendPacketHook = null!;
        private static Hook<ReceivePacketDelegate> _receivePacketHook = null!;
        private static readonly NativeAction<nint, nint, uint, uint, uint> SendPacketFunc = new(AddressRepository.Get("Network:SendPacket"));
        private static readonly NativeFunction<nint, uint, byte> IsOnlineFunc = new(AddressRepository.Get("Network:IsOnline"));
        private static readonly NativeFunction<nint, uint, byte> IsHostFunc = new(AddressRepository.Get("Network:IsHost"));
        private static readonly NativeFunction<nint, uint, int> GetMemberIndexFunc = new(AddressRepository.Get("Player:GetMemberIndex"));
        private static readonly NativeFunction<nint, uint, uint, nint> GetPlayerFunc = new(AddressRepository.Get("Player:GetPlayerAt"));
        #endregion
    }
}
