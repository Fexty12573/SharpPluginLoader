using SharpPluginLoader.Core.Memory;

namespace SharpPluginLoader.Core.UI.Instances;

/// <summary>
/// Represents an instance of the cGUIInstInput class, the base of all instances that react to input.
/// </summary>
public class GuiInput : GuiNull
{
    public GuiInput(nint instance) : base(instance) { }
    public GuiInput() { }

    /// <summary>
    /// Whether this instance ignores all input.
    /// </summary>
    public ref bool Disabled => ref GetRef<bool>(0x173);

    /// <summary>
    /// The input group of this instance, -1 if its window doesn't give it any input. All visible and enabled instances
    /// in the highest group get the input at the same time.
    /// </summary>
    public int InputGroup
    {
        get
        {
            var entry = FindInputEntry();
            return entry != 0 ? MemoryUtil.Read<int>(entry + 0x20) : -1;
        }
        set
        {
            var entry = FindInputEntry();
            if (entry == 0)
                return;

            MemoryUtil.GetRef<int>(entry + 0x20) = value;

            // The window only looks for the highest group again when this changes from whether the instance was active
            MemoryUtil.GetRef<byte>(entry + 0x24) = 0xFF;
        }
    }

    /// <summary>
    /// Assigns an extra action to a button. See <see cref="CustomWindow.OnAction"/>.
    /// </summary>
    /// <param name="slot">The slot of the action, from 0 to 8.</param>
    /// <param name="action">The button, or <see cref="GuiAction.None"/> to remove the action.</param>
    /// <param name="repeat">Whether the action repeats while the button is held.</param>
    public void SetAction(int slot, GuiAction action, bool repeat = false)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(slot);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(slot, 8);

        Set(0xE0 + slot * sizeof(GuiAction), action);

        ref var repeatFlags = ref GetRef<uint>(0x104);
        if (repeat) repeatFlags |= 1u << slot;
        else repeatFlags &= ~(1u << slot);
    }

    private nint FindInputEntry()
    {
        var window = Get<nint>(0x80);
        if (window == 0)
            return 0;

        var count = MemoryUtil.Read<long>(window + 0x1370);
        for (var i = 0; i < count; i++)
        {
            var entry = window + 0x470 + i * 0x28;
            if (MemoryUtil.Read<nint>(entry) == Instance)
                return entry;
        }

        return 0;
    }
}
