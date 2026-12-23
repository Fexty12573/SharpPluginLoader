using System.Numerics;
using SharpPluginLoader.Core.Memory;
using SharpPluginLoader.Core.MtTypes;
using SharpPluginLoader.Core.Resources;

namespace SharpPluginLoader.Core.UI.Objects;

/// <summary>
/// Represents an instance of the cGUIObjPolygon class, a colored rectangle. Also the base of all textured objects.
/// </summary>
public class GuiPolygon : GuiObject2D
{
    public GuiPolygon(nint instance) : base(instance) { }
    public GuiPolygon() { }

    /// <summary>
    /// The size of this polygon.
    /// </summary>
    public unsafe Vector2 Size
    {
        get => Get<Vector2>(0xE0);
        set => new NativeAction<nint, nint>(GetVirtualFunction(28)).Invoke(Instance, (nint)(&value));
    }

    /// <summary>
    /// The color of this polygon. For textured objects this is multiplied with the color of the texture.
    /// </summary>
    /// <remarks>
    /// Each corner has its own color. This gets the color of the first corner, and sets the color of all of them.
    /// </remarks>
    public unsafe MtColor Color
    {
        get => Get<MtColor>(0xD0);
        set => new NativeAction<nint, nint>(GetVirtualFunction(25)).Invoke(Instance, (nint)(&value));
    }

    // Textures are entries in the texture table of the layout, objects only point to them
    private protected Texture? GetTableTexture(nint offset)
    {
        var entry = Get<nint>(offset);
        var texture = entry == 0 ? 0 : MemoryUtil.Read<nint>(entry + 0x28);
        return texture == 0 ? null : new Texture(texture);
    }
}
