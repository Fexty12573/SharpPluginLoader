using System.Numerics;

namespace SharpPluginLoader.Core.UI;

/// <summary>
/// The list of buttons and what they do, that the game shows for a window. See <see cref="CustomWindow.ButtonGuide"/>.
/// </summary>
/// <example>
/// <code>
/// ButtonGuide = new ButtonGuide(
///     new(GuiAction.Confirm, "Select"),
///     new(GuiAction.Cancel, "Back")
/// );
/// </code>
/// </example>
public sealed class ButtonGuide
{
    /// <param name="rows">The buttons to show, at most 16.</param>
    public ButtonGuide(params ButtonGuideRow[] rows)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(rows.Length, MaxRows, nameof(rows));
        Rows = [.. rows];
    }

    public IReadOnlyList<ButtonGuideRow> Rows { get; }

    /// <summary>
    /// The name of the instance in the layout that the guide is placed at. Most of the game's layouts have a
    /// "null_button" for this.
    /// </summary>
    public string Anchor { get; init; } = "null_button";

    /// <summary>
    /// The offset from the anchor, or from the top left of the screen if the layout has no such instance.
    /// </summary>
    public Vector2 Offset { get; init; }

    /// <summary>
    /// The width of the guide. Rows that don't fit go on the next line.
    /// </summary>
    public float Width { get; init; } = 900f;

    internal const int MaxRows = 16;
}

/// <summary>
/// A button in a <see cref="ButtonGuide"/>.
/// </summary>
/// <param name="Action">The button. The game shows the icon of the controller button or of the key.</param>
/// <param name="Text">What the button does.</param>
public readonly record struct ButtonGuideRow(GuiAction Action, string Text);
