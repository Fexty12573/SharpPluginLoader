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
