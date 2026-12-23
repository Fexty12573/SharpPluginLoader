using SharpPluginLoader.Core.Memory;

namespace SharpPluginLoader.Core.UI.Instances;

/// <summary>
/// Represents an instance of the cGUIInstButtonList class, a list of buttons with a cursor.
/// </summary>
public class GuiButtonList : GuiNull
{
    public GuiButtonList(nint instance) : base(instance) { }
    public GuiButtonList() { }

    /// <summary>
    /// The number of buttons in this list.
    /// </summary>
    public int ButtonCount => Get<int>(0x1D8);

    /// <summary>
    /// The buttons in this list.
    /// </summary>
    public IEnumerable<GuiAnimation> Buttons
    {
        get
        {
            for (var i = 0; i < ButtonCount; i++)
            {
                if (GetButton(i) is { } button)
                    yield return button;
            }
        }
    }

    /// <summary>
    /// The index of the button the cursor is on. Setting this to an index outside the list does nothing.
    /// </summary>
    public unsafe int SelectedIndex
    {
        get => Get<int>(0x274);
        set => SetCursorFunc.Invoke(Instance, value);
    }

    /// <summary>
    /// Whether this list ignores all input.
    /// </summary>
    public ref bool Disabled => ref GetRef<bool>(0x173);

    /// <summary>
    /// Gets the button at the specified index.
    /// </summary>
    /// <param name="index">The index of the button.</param>
    /// <returns>The button, or <see langword="null"/> if there is none at that index.</returns>
    public GuiAnimation? GetButton(int index)
    {
        var buttons = Get<nint>(0x1E8);
        if (buttons == 0 || index < 0 || index >= ButtonCount)
            return null;

        var button = MemoryUtil.Read<nint>(buttons + index * 8);
        return button == 0 ? null : new GuiAnimation(button);
    }


    private static readonly NativeAction<nint, int> SetCursorFunc = new(AddressRepository.Get("GuiButtonList:SetCursor"));
}
