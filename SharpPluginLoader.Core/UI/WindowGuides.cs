using SharpPluginLoader.Core.Memory;
using System.Collections.Concurrent;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace SharpPluginLoader.Core.UI;

/// <summary>
/// Shows the button guides and help lines of <see cref="CustomWindow"/>s.
/// </summary>
/// <remarks>
/// The game only has room for 16 button guides and 8 help lines and doesn't check it, so <see cref="Clear"/> must be called
/// for every window that closes.
/// </remarks>
internal static unsafe class WindowGuides
{
    public static void SetButtonGuide(Window window, ButtonGuide? guide)
    {
        var gui = Gui.SingletonInstance.Instance;
        if (guide is null)
        {
            ClearButtonGuideFunc.Invoke(gui, window.Instance);
            return;
        }

        var native = new NativeButtonGuide
        {
            Offset = guide.Offset,
            Width = guide.Width,
            Anchor = window.FindInstance(guide.Anchor)?.Instance ?? 0,
            Layer = 1, // The one above the window
            RowCount = guide.Rows.Count
        };

        for (var i = 0; i < guide.Rows.Count; i++)
        {
            var (action, text) = guide.Rows[i];
            native.Rows[i] = new NativeRow
            {
                Icon = GetButtonIconFrame.Invoke(action, false),
                SecondIcon = NoIcon,
                Text = GuideTexts.GetOrAdd(text, Marshal.StringToCoTaskMemUTF8)
            };
        }

        SetButtonGuideFunc.Invoke(gui, window.Instance, (nint)(&native));
    }

    /// <param name="window">The window to set the help line for.</param>
    /// <param name="textId">Identifies the text of this window, see <see cref="NewTextId"/>.</param>
    /// <param name="text">The text, or null for none.</param>
    public static void SetHelpLine(Window window, int textId, string? text)
    {
        var gui = Gui.SingletonInstance.Instance;
        if (text is null)
        {
            ClearHelpLineFunc.Invoke(gui, window.Instance);
            return;
        }

        lock (HelpTexts)
        {
            _getMessageHook ??= Hook.Create<GetMessageDelegate>(AddressRepository.Get("Gui:GetMessage"), GetMessageHook);

            // The game could still be reading the current text, so only the one before that is freed
            var (current, old) = HelpTexts.GetValueOrDefault(textId);
            Marshal.FreeCoTaskMem(old);
            HelpTexts[textId] = (Marshal.StringToCoTaskMemUTF8(text), current);

            // The game only updates the help line when the id of the message changes
            _messageId = (_messageId + 1) % MaxMessageId;
            SetHelpLineFunc.Invoke(gui, window.Instance, _messageId, textId, 0, false);
        }
    }

    public static void Clear(nint window)
    {
        var gui = Gui.SingletonInstance.Instance;
        ClearButtonGuideFunc.Invoke(gui, window);
        ClearHelpLineFunc.Invoke(gui, window);
    }

    /// <summary>
    /// Creates the id for the help texts of a window. The game takes it for the number of a message file.
    /// </summary>
    public static int NewTextId() => Interlocked.Increment(ref _lastTextId);

    private static nint GetMessageHook(int file, uint id)
    {
        return file > FirstTextId && HelpTexts.TryGetValue(file, out var texts)
            ? texts.Current
            : _getMessageHook!.Original(file, id);
    }


    private const int FirstTextId = 0x10000;
    private const int MaxMessageId = 10000; // Higher ones are from another file
    private const int NoIcon = 0x1F;

    private static readonly ConcurrentDictionary<int, (nint Current, nint Old)> HelpTexts = [];

    // The game keeps the pointers and compares them to find out what has changed, so these are never freed
    private static readonly ConcurrentDictionary<string, nint> GuideTexts = [];

    private static int _lastTextId = FirstTextId;
    private static int _messageId;
    private static Hook<GetMessageDelegate>? _getMessageHook;

    private delegate nint GetMessageDelegate(int file, uint id);

    private static readonly NativeAction<nint, nint, nint> SetButtonGuideFunc
        = new(AddressRepository.Get("Gui:SetButtonGuide"));
    private static readonly NativeAction<nint, nint> ClearButtonGuideFunc
        = new(AddressRepository.Get("Gui:ClearButtonGuide"));
    private static readonly NativeAction<nint, nint, int, int, int, bool> SetHelpLineFunc
        = new(AddressRepository.Get("Gui:QueueCommonTextOperation"));
    private static readonly NativeAction<nint, nint> ClearHelpLineFunc
        = new(AddressRepository.Get("Gui:ClearHelpLine"));
    private static readonly NativeFunction<GuiAction, bool, int> GetButtonIconFrame
        = new(AddressRepository.Get("Gui:GetButtonIconFrame"));

    [StructLayout(LayoutKind.Explicit, Size = 0x200)]
    private struct NativeButtonGuide
    {
        [FieldOffset(0x08)] public Vector2 Offset;
        [FieldOffset(0x10)] public float Width;
        [FieldOffset(0x18)] public nint Anchor;
        [FieldOffset(0x28)] public int Layer;
        [FieldOffset(0x30)] public RowArray Rows;
        [FieldOffset(0x1B0)] public long RowCount;
    }

    [StructLayout(LayoutKind.Sequential, Size = 0x18)]
    private struct NativeRow
    {
        public int Icon;
        public int SecondIcon;
        public nint Text;
    }

    [InlineArray(ButtonGuide.MaxRows)]
    private struct RowArray
    {
        private NativeRow _row;
    }
}
