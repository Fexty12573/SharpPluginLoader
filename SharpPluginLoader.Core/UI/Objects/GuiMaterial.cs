using System.Numerics;
using SharpPluginLoader.Core.Memory;
using SharpPluginLoader.Core.Resources;

namespace SharpPluginLoader.Core.UI.Objects;

/// <summary>
/// Represents an instance of the cGUIObjMaterial class, a texture with additional effects. Mostly used for icons.
/// </summary>
public class GuiMaterial : GuiPolygon
{
    public GuiMaterial(nint instance) : base(instance) { }
    public GuiMaterial() { }

    /// <summary>
    /// The texture that is shown.
    /// </summary>
    public Texture? Texture => GetTableTexture(0x1B8);

    /// <summary>
    /// The texture that is drawn over <see cref="Texture"/>, e.g. the outline of an icon.
    /// </summary>
    public Texture? EdgeTexture => GetObject<Texture>(0x1E0);

    /// <summary>
    /// The part of the texture that is shown, in pixels (left, top, right, bottom).
    /// </summary>
    public unsafe Vector4 Uv
    {
        get => Get<Vector4>(0x2E4);
        set => SetUvFunc.Invoke(Instance, (nint)(&value));
    }

    /// <summary>
    /// The second UV rectangle, in pixels (left, top, right, bottom).
    /// </summary>
    public unsafe Vector4 Uv2
    {
        get => Get<Vector4>(0x2F4);
        set => SetUv2Func.Invoke(Instance, (nint)(&value));
    }


    private static readonly NativeAction<nint, nint> SetUvFunc = new(AddressRepository.Get("GuiMaterial:SetUv"));
    private static readonly NativeAction<nint, nint> SetUv2Func = new(AddressRepository.Get("GuiMaterial:SetUv2"));
}
