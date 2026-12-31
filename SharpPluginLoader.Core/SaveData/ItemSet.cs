using System.Text;
using SharpPluginLoader.Core.Memory;

namespace SharpPluginLoader.Core.SaveData;

public class ItemSet : MtObject
{
    public ItemSet(nint instance) : base(instance) { }
    public ItemSet() { }

    public unsafe string Name
    {
        get => Encoding.UTF8.GetString(NamePtr, MemoryUtil.StringLength(NamePtr, 16));
        set
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value.Length, 16);
            var count = Encoding.UTF8.GetBytes(value, NameBytes);
            if (count < 16)
                NameBytes[count] = 0;
        }
    }

    public unsafe Span<Item> Items => new(GetPtrInline(0x28), 24);
    public unsafe Span<Item> Ammo => new(GetPtrInline(0x1A8), 16);

    private unsafe byte* NamePtr => GetPtrInline<byte>(0x8);
    private unsafe Span<byte> NameBytes => new(GetPtrInline(0x8), 16);
}
