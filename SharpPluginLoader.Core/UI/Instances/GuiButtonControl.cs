using SharpPluginLoader.Core.Memory;

namespace SharpPluginLoader.Core.UI.Instances;

/// <summary>
/// Represents an instance of the cGUIInstButtonCtrl class, the base of all lists, grids and trees of buttons.
/// </summary>
public class GuiButtonControl : GuiInput
{
    public GuiButtonControl(nint instance) : base(instance) { }
    public GuiButtonControl() { }

    /// <summary>
    /// The number of buttons in this control.
    /// </summary>
    public int ButtonCount => Get<int>(0x1D8);

    /// <summary>
    /// The buttons in this control.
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
    /// The index of the button the cursor is on. Setting this to an index without a button does nothing.
    /// </summary>
    public unsafe int SelectedIndex
    {
        get => Get<int>(0x274);
        set
        {
            // The game calls the cursor callback even if the cursor doesn't move
            if (value != SelectedIndex)
                SetCursorFunc.Invoke(Instance, value);
        }
    }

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
