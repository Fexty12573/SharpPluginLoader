using SharpPluginLoader.Core.Memory;
using SharpPluginLoader.Core.UI.Instances;

namespace SharpPluginLoader.Core.UI.Objects;

/// <summary>
/// Represents an instance of the cGUIObject class, e.g. a text or a texture inside a <see cref="GuiAnimation"/>.
/// </summary>
public class GuiObject : MtObject
{
    public GuiObject(nint instance) : base(instance) { }
    public GuiObject() { }

    /// <summary>
    /// The id of this object.
    /// </summary>
    public uint Id => Get<uint>(0x54);

    /// <summary>
    /// The name of this object.
    /// </summary>
    public string Name
    {
        get
        {
            var info = Get<nint>(0x98);
            var name = info == 0 ? 0 : MemoryUtil.Read<nint>(info + 0x10);
            return name == 0 ? "" : MemoryUtil.ReadString(name);
        }
    }

    /// <summary>
    /// The parent of this object.
    /// </summary>
    public GuiObject? Parent => GetObject<GuiObject>(0x80);

    /// <summary>
    /// The direct children of this object.
    /// </summary>
    public IEnumerable<GuiObject> Children
    {
        get
        {
            for (var child = GetObject<GuiObject>(0x70); child is not null; child = child.GetObject<GuiObject>(0x78))
                yield return child;
        }
    }

    /// <summary>
    /// Whether this object is visible. The initial value comes from the layout.
    /// </summary>
    /// <remarks>
    /// An object is only drawn if it is visible and not <see cref="Hidden"/>.
    /// </remarks>
    public unsafe bool Visible
    {
        get => (Get<uint>(0x58) & 0x1) != 0;
        set => SetVisibleFunc.Invoke(Instance, value);
    }

    /// <summary>
    /// Whether this object and its children are hidden. This is separate from <see cref="Visible"/>, so setting it
    /// to false does not show an object that the layout hides.
    /// </summary>
    public unsafe bool Hidden
    {
        get => (Get<uint>(0x58) & 0x4000000) != 0;
        set => SetHiddenFunc.Invoke(Instance, value);
    }


    private static readonly NativeAction<nint, bool> SetVisibleFunc = new(AddressRepository.Get("GuiObject:SetVisible"));
    private static readonly NativeAction<nint, bool> SetHiddenFunc = new(AddressRepository.Get("GuiObject:SetHidden"));
}
