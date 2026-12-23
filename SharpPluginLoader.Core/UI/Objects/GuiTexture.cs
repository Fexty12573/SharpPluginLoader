using System.Numerics;
using SharpPluginLoader.Core.Memory;
using SharpPluginLoader.Core.Resources;

namespace SharpPluginLoader.Core.UI.Objects;

/// <summary>
/// Represents an instance of the cGUIObjTexture class, a rectangle that shows a part of a texture.
/// </summary>
public class GuiTexture : GuiPolygon
{
    public GuiTexture(nint instance) : base(instance) { }
    public GuiTexture() { }

    /// <summary>
    /// The texture that is shown.
    /// </summary>
    public Texture? Texture => GetTableTexture(0x148);

    /// <summary>
    /// The part of the texture that is shown, in pixels (left, top, right, bottom).
    /// </summary>
    public unsafe Vector4 TextureRect
    {
        get => Get<Vector4>(0x15C);
        set => SetTextureRectFunc.Invoke(Instance, (nint)(&value));
    }


    private static readonly NativeAction<nint, nint> SetTextureRectFunc
        = new(AddressRepository.Get("GuiTexture:SetTextureRect"));
}
