using SharpPluginLoader.Core.Memory;
using SharpPluginLoader.Core.Resources;
using SharpPluginLoader.Core.UI.Instances;
using System.Runtime.InteropServices;

namespace SharpPluginLoader.Core.UI;

/// <summary>
/// Represents an instance of the uMhGUI class
/// </summary>
public class Window : Unit
{
    public Window(nint instance) : base(instance) { }
    public Window() { }

    /// <summary>
    /// The resource of this window, which defines its layout.
    /// </summary>
    public Resource? Layout => GetObject<Resource>(0x290);

    /// <summary>
    /// The root instance of this window. Actual type is cGUIInstRoot.
    /// </summary>
    public MtObject? Root => GetObject<MtObject>(0x298);

    /// <summary>
    /// The currently active flow.
    /// </summary>
    public unsafe Flow? CurrentFlow
    {
        get
        {
            var ptr = GetPtr<Flow>(0x2E0);
            return ptr != null ? *ptr : null;
        }
    }

    /// <summary>
    /// The frame the current flow is in.
    /// </summary>
    public ref float FlowFrame => ref GetRef<float>(0x2D4);

    /// <summary>
    /// The current phase of the window.
    /// </summary>
    public WindowPhase Phase => Get<WindowPhase>(0x1D04);

    /// <summary>
    /// Whether the window is currently open.
    /// </summary>
    public bool IsOpen => Phase != WindowPhase.Closed;

    public ref bool HasFocus => ref GetRef<bool>(0x22C2);

    public ref int FocusLevel => ref GetRef<int>(0x1CC0);

    /// <summary>
    /// The layer this window resides on. See <see cref="WindowLayer"/>.
    /// </summary>
    public unsafe int Layer
    {
        get => Get<int>(0x2038);
        set => SetLayer.Invoke(Instance, value);
    }

    /// <summary>
    /// The parent of this window.
    /// </summary>
    public Window? Parent => GetObject<Window>(0x2100);

    /// <summary>
    /// Whether this window closes when the stage changes. On by default.
    /// </summary>
    public bool ClosesOnStageChange
    {
        get => (State & 0x40000) != 0;
        set
        {
            if (value) State |= 0x40000;
            else State &= ~0x40000u;
        }
    }

    /// <summary>
    /// Whether this window shows the money window in the top right.
    /// </summary>
    public bool ShowsMoney
    {
        get => (State & 0x400000) != 0;
        set
        {
            if (value) State |= 0x400000;
            else State &= ~0x400000u;
        }
    }

    /// <summary>
    /// Whether this window shows the research points window in the top right.
    /// </summary>
    public bool ShowsResearchPoints
    {
        get => (State & 0x800000) != 0;
        set
        {
            if (value) State |= 0x800000;
            else State &= ~0x800000u;
        }
    }

    public ref uint State => ref GetRef<uint>(0x2298);

    /// <summary>
    /// Opens the window.
    /// </summary>
    /// <param name="parent">The parent window, if any.</param>
    public unsafe void Open(Window? parent = null) => RequestOpen.Invoke(Instance, parent?.Instance ?? 0);

    /// <summary>
    /// Closes the window.
    /// </summary>
    /// <param name="playSound">Whether to play the closing sound of the window.</param>
    public unsafe void Close(bool playSound = true) => RequestClose.InvokeUnsafe(Instance, playSound);

    public GuiInstance? FindInstance(string name) => FindInstance<GuiInstance>(name);

    public unsafe T? FindInstance<T>(string name) where T : GuiInstance, new()
    {
        var inst = FindInstanceByName.Invoke(Instance, name);
        return inst != 0 ? new T { Instance = inst } : null;
    }

    public unsafe bool HasFlow(string name) => FindFlowByName.Invoke(Instance, name) != 0;

    public unsafe bool PlayFlow(string name, bool notify = true)
    {
        var flow = FindFlowByName.Invoke(Instance, name);
        if (flow == 0)
            return false;

        new NativeAction<nint, nint, bool>(GetVirtualFunction(58)).Invoke(Instance, flow, notify);
        return true;
    }

    private static readonly NativeFunction<nint, string, nint> FindInstanceByName
        = new(AddressRepository.Get("Gui:FindInstance"));
    private static readonly NativeFunction<nint, string, nint> FindFlowByName
        = new(AddressRepository.Get("Gui:FindFlow"));
    private static readonly NativeAction<nint, int> SetLayer
        = new(AddressRepository.Get("Gui:SetLayer"));
    private static readonly NativeAction<nint, nint> RequestOpen
        = new(AddressRepository.Get("Gui:RequestOpen"));
    private static readonly NativeAction<nint, bool> RequestClose
        = new(AddressRepository.Get("Gui:RequestClose"));
}

[StructLayout(LayoutKind.Sequential, Size = 0x20)]
public struct Flow
{
    public uint Id;
    public uint Type;
    public uint Attr;
    public nint NamePtr;
    public unsafe Flow* Next;

    public string Name => MemoryUtil.ReadString(NamePtr);
}

/// <summary>
/// The different phases of a <see cref="Window"/>.
/// </summary>
public enum WindowPhase
{
    /// <summary>
    /// The window is closed and not visible.
    /// </summary>
    Closed = 0,

    /// <summary>
    /// The window is opening, the "in" flow plays.
    /// </summary>
    In = 1,

    /// <summary>
    /// The window is open, the "main" flow plays.
    /// </summary>
    Main = 2,

    /// <summary>
    /// The window is closing, the "out" flow plays.
    /// </summary>
    Out = 3,
}

