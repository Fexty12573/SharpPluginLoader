using System.Numerics;

namespace SharpPluginLoader.Core.UI.Instances;

/// <summary>
/// Represents an instance of the cGUIInstNull class, the base of all instances that have a position.
/// </summary>
public class GuiNull : GuiInstance
{
    public GuiNull(nint instance) : base(instance) { }
    public GuiNull() { }

    /// <summary>
    /// The position of this instance.
    /// </summary>
    public Vector3 Position
    {
        get => Get<Vector3>(0xB0);
        set
        {
            Set(0xB0, value);
            SetMatrixDirty();
        }
    }

    /// <summary>
    /// The scale of this instance.
    /// </summary>
    public Vector3 Scale
    {
        get => Get<Vector3>(0xC0);
        set
        {
            Set(0xC0, value);
            SetMatrixDirty();
        }
    }

    // Without this bit the game doesn't apply the new values
    private void SetMatrixDirty() => GetRef<uint>(0x58) |= 0x10000;
}
