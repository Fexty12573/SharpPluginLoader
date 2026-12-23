namespace SharpPluginLoader.Core.UI.Instances;

/// <summary>
/// Represents an instance of the cGUIInstChangeNumInput class, which changes a number, e.g. the page of a list.
/// </summary>
public class GuiNumInput : GuiInput
{
    public GuiNumInput(nint instance) : base(instance) { }
    public GuiNumInput() { }

    /// <summary>
    /// The current number, starting at 0.
    /// </summary>
    public int Number => Get<int>(0x240);

    /// <summary>
    /// The amount of numbers to choose from.
    /// </summary>
    public int Count => Get<int>(0x244);
}
