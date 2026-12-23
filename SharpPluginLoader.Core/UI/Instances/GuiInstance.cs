using SharpPluginLoader.Core.Memory;

namespace SharpPluginLoader.Core.UI.Instances;

/// <summary>
/// Represents an instance of the cGUIInstance class. A window's layout is made up of a tree of these.
/// </summary>
public class GuiInstance : MtObject
{
    public GuiInstance(nint instance) : base(instance) { }
    public GuiInstance() { }

    /// <summary>
    /// The id of this instance.
    /// </summary>
    public uint Id => Get<uint>(0x8);

    /// <summary>
    /// The name of this instance in the layout. Empty if it isn't part of the layout, e.g. the copies that a list makes
    /// of its first button.
    /// </summary>
    public string Name
    {
        get
        {
            var layout = Get<nint>(0x88);
            if (layout == 0)
                return "";

            var file = MemoryUtil.Read<nint>(layout + 0xA8);
            var count = MemoryUtil.Read<int>(file + 0x44);
            var entry = MemoryUtil.Read<nint>(file + 0xD8);

            for (var i = 0; i < count; i++, entry += 0x38)
            {
                if (MemoryUtil.Read<uint>(entry) == Id)
                    return MemoryUtil.ReadString(MemoryUtil.Read<nint>(entry + 0x18));
            }

            return "";
        }
    }

    /// <summary>
    /// The parent of this instance.
    /// </summary>
    public GuiInstance? Parent => GetObject<GuiInstance>(0x78);

    /// <summary>
    /// The direct children of this instance.
    /// </summary>
    public IEnumerable<GuiInstance> Children
    {
        get
        {
            for (var child = GetObject<GuiInstance>(0x68); child is not null; child = child.GetObject<GuiInstance>(0x70))
                yield return child;
        }
    }

    /// <summary>
    /// Whether this instance is playing. See <see cref="SetPlay"/>.
    /// </summary>
    public bool IsPlaying => (Get<uint>(0x58) & 0x2) != 0;

    /// <summary>
    /// Shows and plays this instance, or hides and stops it.
    /// </summary>
    /// <param name="play">Whether to play the instance.</param>
    public unsafe void SetPlay(bool play) => SetPlayFunc.Invoke(Instance, play);


    private static readonly NativeAction<nint, bool> SetPlayFunc = new(AddressRepository.Get("GuiInstance:SetPlay"));
}
