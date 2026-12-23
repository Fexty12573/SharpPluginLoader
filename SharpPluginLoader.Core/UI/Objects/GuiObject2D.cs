using System.Numerics;

namespace SharpPluginLoader.Core.UI.Objects;

/// <summary>
/// Represents an instance of the cGUIObj2D class, the base of all objects that have a position.
/// </summary>
public class GuiObject2D : GuiObject
{
    public GuiObject2D(nint instance) : base(instance) { }
    public GuiObject2D() { }

    /// <summary>
    /// The position of this object, relative to its parent.
    /// </summary>
    public Vector3 Position
    {
        get => Get<Vector3>(0xA0);
        set
        {
            Set(0xA0, value);

            // Without this bit the game doesn't apply the new position
            GetRef<uint>(0x58) |= 0x20000;
        }
    }
}
