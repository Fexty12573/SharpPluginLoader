using SharpPluginLoader.Core.UI.Instances;
using System.Reflection;
using System.Runtime.InteropServices;

namespace SharpPluginLoader.Core.UI;

[AttributeUsage(AttributeTargets.Class)]
public class CustomWindowAttribute(string path) : Attribute
{
    /// <summary>
    /// The relative path to the .gui file that this class represents, without the extension.
    ///
    /// <example>
    /// <code>
    /// [CustomWindow(@"ui\my_mod\file")]
    /// public sealed class ...
    /// </code>
    /// </example>
    /// </summary>
    public string Path { get; } = path;

    /// <summary>
    /// The layer this window sits on. Higher is on top, lower is behind.
    /// See <see cref="WindowLayer"/> for commonly used layers.
    /// </summary>
    public int Layer { get; set; } = 0x44; // Unused layer, behind popups

    /// <summary>
    /// The open window with the highest level gets the input, several with the same level all get it. A window with level
    /// 0 never gets any.
    /// </summary>
    public int FocusLevel { get; set; } = 8;

    /// <summary>
    /// Whether the player can't move etc. while the window is open.
    /// </summary>
    public bool BlocksGameInput { get; set; }
}

/// <summary>
/// The base class of windows that are made by plugins. Derived classes need a <see cref="CustomWindowAttribute"/>.
/// </summary>
/// <remarks>
/// The game deletes all windows when the stage changes. This object stays, and creates a new native window
/// the next time it is opened. The native window is also deleted when the plugin is unloaded.
/// </remarks>
public abstract class CustomWindow
{
    protected CustomWindow()
    {
        Info = GetType().GetCustomAttribute<CustomWindowAttribute>()
            ?? throw new InvalidOperationException($"{GetType().Name} is missing a [CustomWindow] attribute");
        PathPtr = Marshal.StringToCoTaskMemUTF8(Info.Path);
        HelpTextId = WindowGuides.NewTextId();
    }

    /// <summary>
    /// The native window. Null until the first Open and after a stage change.
    /// </summary>
    public Window? Window { get; internal set; }

    public bool IsOpen => Window?.IsOpen ?? false;
    public bool HasFocus => IsOpen && Window!.HasFocus; // The game also gives it to closed windows

    /// <summary>
    /// The buttons that are shown while this window has the focus.
    /// </summary>
    public ButtonGuide? ButtonGuide
    {
        get;
        set
        {
            field = value;
            if (Opened && Window is { } window)
                WindowGuides.SetButtonGuide(window, value);
        }
    }

    /// <summary>
    /// The help text that is shown at the bottom of the screen while this window has the focus.
    /// </summary>
    public string? HelpText
    {
        get;
        set
        {
            if (field == value)
                return;

            field = value;
            if (Opened && Window is { } window)
                WindowGuides.SetHelpLine(window, HelpTextId, value);
        }
    }

    /// <inheritdoc cref="UI.Window.Open"/>
    /// <remarks>
    /// The first time after a stage change this also creates the native window, which opens once its layout is loaded.
    /// </remarks>
    public void Open(Window? parent = null) => CustomWindowManager.RequestOpen(this, parent);

    /// <inheritdoc cref="UI.Window.Close"/>
    public void Close(bool playSound = true)
    {
        OpenRequested = false;
        Window?.Close(playSound);
    }

    /// <summary>
    /// Called when the layout was loaded, before the window opens. This happens again every time the native window is
    /// recreated, so instances and objects of the layout should be looked up here.
    /// </summary>
    /// <param name="window">The native window.</param>
    protected internal virtual void OnLoad(Window window) { }

    /// <summary>
    /// Called right before the window opens.
    /// </summary>
    protected internal virtual void OnOpen() { }

    /// <summary>
    /// Called when the window is closed and its closing animation is over. Also called when the game closes the window,
    /// e.g. because the stage changes. In that case <see cref="Window"/> can already be null.
    /// </summary>
    protected internal virtual void OnClosed() { }

    /// <summary>
    /// Called when the player confirms.
    /// </summary>
    /// <param name="input">The instance that had the input, e.g. a <see cref="GuiButtonList"/>.</param>
    /// <param name="index">
    /// The index of the button, the number of a <see cref="GuiNumInput"/>, or -1 if the instance has neither.
    /// </param>
    protected internal virtual void OnDecide(GuiInput input, int index) { }

    /// <summary>
    /// Called when the player presses cancel. Closes the window by default.
    /// </summary>
    /// <param name="input">The instance that had the input.</param>
    protected internal virtual void OnCancel(GuiInput input) => Close();

    /// <summary>
    /// Called when the player presses the button of an extra action.
    /// </summary>
    /// <param name="input">The instance that had the input.</param>
    /// <param name="slot">The slot of the action, see <see cref="GuiInput.SetAction"/>.</param>
    /// <param name="index"><inheritdoc cref="OnDecide" path="/param[@name='index']"/></param>
    protected internal virtual void OnAction(GuiInput input, int slot, int index) { }

    /// <summary>
    /// Called when the cursor of a button list, grid, etc. moves to another button, also if that is because
    /// <see cref="GuiButtonControl.SelectedIndex"/> was set. Both indices are the same if the cursor didn't actually move,
    /// e.g. when it is put on the first button the first time the window opens. After that the cursor stays where it was
    /// when the window was closed.
    /// </summary>
    /// <param name="input">The instance the cursor belongs to.</param>
    /// <param name="oldIndex">The index of the button the cursor was on.</param>
    /// <param name="newIndex">The index of the button the cursor is on now.</param>
    /// <param name="oldButton">The button the cursor was on.</param>
    /// <param name="newButton">The button the cursor is on now.</param>
    protected internal virtual void OnCursorMoved(GuiButtonControl input, int oldIndex, int newIndex,
        GuiAnimation? oldButton, GuiAnimation? newButton)
    { }


    internal CustomWindowAttribute Info { get; }

    // The game reads the path through this pointer, so we keep it alive
    internal nint PathPtr { get; }

    internal int HelpTextId { get; }

    internal Window? OpenParent;
    internal volatile bool OpenRequested;
    internal volatile bool LayoutLoaded; // Set by the game's threads, OnLoad is then called during the next update
    internal volatile bool Opened; // From OnOpen until the game is done closing the window
    internal bool IsLoaded;
}
