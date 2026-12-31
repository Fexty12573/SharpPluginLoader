using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace SharpPluginLoader.Core.Networking
{
    /// <summary>
    /// Represents a game packet.
    /// </summary>
    /// <remarks>
    /// <b>Warning:</b> Do not inherit from this class for the purpose of creating custom packets!
    /// Inherit from <see cref="CustomPacket"/> or implement the <see cref="IPacket"/> interface instead.
    /// </remarks>
    public class Packet : MtObject, IPacket
    {
        public Packet(nint instance) : base(instance) { }
        public Packet() { }

        /// <inheritdoc />
        public uint Id => IsCustom
            ? BinaryPrimitives.ReverseEndianness(Get<uint>(PacketBuilder.HeaderOffset))
            : Get<uint>(0x8);

        /// <inheritdoc />
        public SessionIndex Session => Get<SessionIndex>(IsCustom ? PacketBuilder.HeaderOffset + 4 : 0xC);

        /// <inheritdoc />
        public PacketType Type => (PacketType)Get<byte>(IsCustom ? PacketBuilder.HeaderOffset + 5 : 0xD);

        /// <inheritdoc />
        public unsafe int RequiredSize => IsCustom
            ? Get<int>(PacketBuilder.PayloadSizeOffset)
            : new NativeFunction<nint, int>(GetVirtualFunction(5)).InvokeUnsafe(Instance);

        /// <inheritdoc />
        public unsafe void Serialize(NetBuffer buffer)
        {
            // InvokeUnsafe can't call the functions of custom packets, since those are managed
            if (IsCustom)
            {
                buffer.WriteBytes(new ReadOnlySpan<byte>(GetPtrInline(PacketBuilder.PayloadOffset), RequiredSize));
                return;
            }

            // The game writes the header too, unless it's disabled for this packet
            var headerSize = Get<byte>(0x10) != 0 ? PacketBuilder.HeaderSize : 0;

            var nativeBuffer = NetBuffer.CreateNative(headerSize + RequiredSize);
            new NativeAction<nint, nint>(GetVirtualFunction(6)).InvokeUnsafe(Instance, nativeBuffer.Instance);

            buffer.WriteBytes(new NetBuffer(nativeBuffer).Buffer[headerSize..]);
            NetBuffer.FreeNative(nativeBuffer);
        }

        /// <inheritdoc />
        public unsafe void Deserialize(NetBuffer buffer)
        {
            var nativeBuffer = NetBuffer.CreateNative(buffer.Buffer);
            new NativeAction<nint, nint>(GetVirtualFunction(7)).InvokeUnsafe(Instance, nativeBuffer.Instance);
            NetBuffer.FreeNative(nativeBuffer);
        }

        private bool IsCustom => PacketBuilder.IsCustomPacket(Instance);
    }
}
