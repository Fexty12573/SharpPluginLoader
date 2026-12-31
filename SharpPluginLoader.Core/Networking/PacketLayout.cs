using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;

namespace SharpPluginLoader.Core.Networking;

/// <summary>
/// Reads and writes the properties of a <see cref="CustomPacket"/>.
/// </summary>
internal sealed class PacketLayout
{
    public static PacketLayout Get(Type type) => Layouts.GetValue(type, static type => new PacketLayout(type));

    private PacketLayout(Type type)
    {
        var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .OrderBy(property => property.Name, StringComparer.Ordinal);

        var description = new StringBuilder();
        foreach (var info in properties)
        {
            if (!info.CanRead || !info.CanWrite || info.GetIndexParameters().Length != 0)
                continue;

            var codec = CreateCodec(info.PropertyType)
                ?? throw new NotSupportedException(
                    $"{type.Name}.{info.Name} can't be sent automatically, override Serialize and Deserialize");

            _properties.Add(Create<Property>(typeof(Property<,>), [type, info.PropertyType], info, codec));
            description.Append($"{info.Name}: {codec.Description}\n");
        }

        _hash = BitConverter.ToUInt32(SHA256.HashData(Encoding.UTF8.GetBytes(description.ToString())));
    }

    public void Write(NetBuffer buffer, CustomPacket packet)
    {
        buffer.WriteUInt32(_hash);
        foreach (var property in _properties)
            property.Write(buffer, packet);
    }

    public void Read(NetBuffer buffer, CustomPacket packet)
    {
        if (buffer.ReadUInt32() != _hash)
        {
            throw new InvalidDataException(
                "The packet has different properties, the sender probably uses another version of the plugin");
        }

        foreach (var property in _properties)
            property.Read(buffer, packet);
    }

    private static Codec? CreateCodec(Type type)
    {
        if (type == typeof(string))
            return new StringCodec();

        if (IsUnmanaged(type))
            return Create<Codec>(typeof(UnmanagedCodec<>), [type]);

        var isList = type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>);
        if (!isList && !type.IsSZArray)
            return null;

        var elementType = isList ? type.GetGenericArguments()[0] : type.GetElementType()!;
        return CreateCodec(elementType) is { } codec
            ? Create<Codec>(isList ? typeof(ListCodec<>) : typeof(ArrayCodec<>), [elementType], codec)
            : null;
    }

    private static bool IsUnmanaged(Type type)
    {
        return type.IsPrimitive || type.IsEnum
            || type.IsValueType && type.GetFields(AllFields).All(field => IsUnmanaged(field.FieldType));
    }

    private static T Create<T>(Type genericType, Type[] typeArguments, params object[] args)
        => (T)Activator.CreateInstance(genericType.MakeGenericType(typeArguments), args)!;

    private abstract class Property
    {
        public abstract void Write(NetBuffer buffer, CustomPacket packet);
        public abstract void Read(NetBuffer buffer, CustomPacket packet);
    }

    private sealed class Property<TPacket, TValue>(PropertyInfo info, Codec<TValue> codec) : Property
        where TPacket : CustomPacket
    {
        private readonly Func<TPacket, TValue> _get = info.GetMethod!.CreateDelegate<Func<TPacket, TValue>>();
        private readonly Action<TPacket, TValue> _set = info.SetMethod!.CreateDelegate<Action<TPacket, TValue>>();

        public override void Write(NetBuffer buffer, CustomPacket packet) => codec.Write(buffer, _get((TPacket)packet));
        public override void Read(NetBuffer buffer, CustomPacket packet) => _set((TPacket)packet, codec.Read(buffer));
    }

    private abstract class Codec
    {
        public abstract string Description { get; }
    }

    private abstract class Codec<T> : Codec
    {
        public abstract void Write(NetBuffer buffer, T value);
        public abstract T Read(NetBuffer buffer);
    }

    private sealed class UnmanagedCodec<T> : Codec<T>
    {
        // Has the fields too, since a struct can also change between versions
        public override string Description
            => $"{typeof(T)} {Unsafe.SizeOf<T>()} {string.Join<FieldInfo>(", ", typeof(T).GetFields(AllFields))}";

        public override void Write(NetBuffer buffer, T value)
        {
            var bytes = new byte[Unsafe.SizeOf<T>()];
            Unsafe.WriteUnaligned(ref bytes[0], value);
            buffer.WriteBytes(bytes);
        }

        public override T Read(NetBuffer buffer) => Unsafe.ReadUnaligned<T>(ref buffer.ReadBytes(Unsafe.SizeOf<T>())[0]);
    }

    private sealed class StringCodec : Codec<string?>
    {
        public override string Description => "string";

        public override void Write(NetBuffer buffer, string? value)
        {
            if (value is null)
            {
                buffer.WriteInt32(-1);
                return;
            }

            buffer.WriteInt32(Encoding.UTF8.GetByteCount(value));
            buffer.WriteString(value);
        }

        public override string? Read(NetBuffer buffer)
        {
            var length = buffer.ReadInt32();
            return length < 0 ? null : buffer.ReadString(length);
        }
    }

    private sealed class ArrayCodec<T>(Codec<T> codec) : Codec<T[]?>
    {
        public override string Description => $"{codec.Description}[]";

        public override void Write(NetBuffer buffer, T[]? value)
        {
            buffer.WriteInt32(value?.Length ?? -1);
            foreach (var item in value ?? [])
                codec.Write(buffer, item);
        }

        public override T[]? Read(NetBuffer buffer)
        {
            var count = buffer.ReadInt32();
            if (count < 0)
                return null;

            // Every item has at least one byte. Without this a broken packet could make us allocate gigabytes
            if (count > buffer.Remaining)
                throw new InvalidDataException($"The packet is too short for {count} items");

            var items = new T[count];
            for (var i = 0; i < count; i++)
                items[i] = codec.Read(buffer);

            return items;
        }
    }

    private sealed class ListCodec<T>(Codec<T> codec) : Codec<List<T>?>
    {
        private readonly ArrayCodec<T> _array = new(codec);

        public override string Description => _array.Description;

        public override void Write(NetBuffer buffer, List<T>? value) => _array.Write(buffer, value?.ToArray());
        public override List<T>? Read(NetBuffer buffer) => _array.Read(buffer)?.ToList();
    }


    private const BindingFlags AllFields = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

    // Doesn't keep the types alive, so plugins can still be unloaded
    private static readonly ConditionalWeakTable<Type, PacketLayout> Layouts = [];

    private readonly List<Property> _properties = [];
    private readonly uint _hash;
}
