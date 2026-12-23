using SharpPluginLoader.Core.Memory;
using System.Numerics;
using System.Runtime.InteropServices;

namespace SharpPluginLoader.Core.UI.Objects;

/// <summary>
/// Represents an instance of the cGUIObjMessage class, a text.
/// </summary>
public class GuiMessage : GuiObject2D
{
    public GuiMessage(nint instance) : base(instance) { }
    public GuiMessage() { }

    /// <summary>
    /// The id of the font style, which determines the color of the text.
    /// </summary>
    public unsafe uint FontStyle
    {
        get => Get<uint>(0xE8);
        set => SetFontStyleFunc.Invoke(Instance, value);
    }

    /// <summary>
    /// The size of the box the text is laid out in. A new size is used the next time the text is set.
    /// </summary>
    public ref Vector2 BoxSize => ref GetRef<Vector2>(0xF8);

    /// <summary>
    /// Sets the text.
    /// </summary>
    /// <param name="text">The text to display. Can contain tags, see <see cref="TextColor"/>.</param>
    public unsafe void SetText(string text)
    {
        var textPtr = Marshal.StringToCoTaskMemUTF8(text);
        SetTextFunc.Invoke(Instance, textPtr);
        Marshal.FreeCoTaskMem(textPtr);
    }


    private static readonly NativeAction<nint, uint> SetFontStyleFunc = new(AddressRepository.Get("GuiMessage:SetFontStyle"));
    private static readonly NativeAction<nint, nint> SetTextFunc = new(AddressRepository.Get("GuiObject:FormatText"));
}
