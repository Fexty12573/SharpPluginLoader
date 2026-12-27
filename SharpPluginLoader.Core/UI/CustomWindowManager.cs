using SharpPluginLoader.Core.Memory;
using SharpPluginLoader.Core.UI.Instances;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using SharpPluginLoader.Core.Diagnostics;

namespace SharpPluginLoader.Core.UI;

/// <summary>
/// Creates the native windows of all <see cref="CustomWindow"/>s and connects the two.
/// </summary>
internal static unsafe class CustomWindowManager
{
    /// <summary>
    /// Opens a window during the next <see cref="Update"/>, or once its layout is loaded.
    /// </summary>
    public static void RequestOpen(CustomWindow window, Window? parent)
    {
        lock (Lock)
        {
            window.OpenParent = parent;
            window.OpenRequested = true;

            if (!Windows.Contains(window))
                Windows.Add(window);
        }
    }

    /// <summary>
    /// Closes a window, or stops it from opening if it hasn't started to yet.
    /// </summary>
    public static void RequestClose(CustomWindow window, bool playSound)
    {
        window.OpenRequested = false;
        if (window.Window is not { } native)
            return;

        if (native.IsOpen)
        {
            native.Close(playSound);
            return;
        }

        if (!window.Opened)
            return;

        // The game would drop a close request once the window starts to open
        native.State &= ~NativeOpenRequest;
        WindowGuides.Clear(native.Instance);

        lock (Lock)
            SetClosed(window);
    }

    /// <summary>
    /// Lets go of all windows of a plugin that is unloaded. Their native windows are deleted during the next
    /// <see cref="Update"/>, since plugins are not always unloaded on the main thread.
    /// </summary>
    public static void RemoveWindows(AssemblyLoadContext context)
    {
        lock (Lock)
        {
            foreach (var window in Windows.ToArray())
            {
                if (AssemblyLoadContext.GetLoadContext(window.GetType().Assembly) != context)
                    continue;

                if (window.Window is { } native && NativeWindows.TryRemove(native.Instance, out _))
                    OrphanedWindows.Add(native.Instance);

                Detach(window);
            }

            ClosedWindows.RemoveAll(window => AssemblyLoadContext.GetLoadContext(window.GetType().Assembly) == context);
        }
    }

    public static void Update()
    {
        DeleteOrphanedWindows();
        RaiseInputEvents();
        RaiseClosedEvents();

        CustomWindow[] windows;
        lock (Lock)
        {
            if (Windows.Count == 0)
                return;

            windows = [.. Windows];
        }

        foreach (var window in windows)
            UpdateWindow(window);
    }

    private static void DeleteOrphanedWindows()
    {
        nint[] orphans;
        lock (Lock)
        {
            if (OrphanedWindows.Count == 0)
                return;

            // The game ignores the kill request of a unit that isn't set up yet. The destructor removes them from the set
            orphans = [.. OrphanedWindows.Where(instance => (new Unit(instance).UnitParam & 0xE) != 0)];
        }

        foreach (var instance in orphans)
            new NativeAction<nint>(new Unit(instance).GetVirtualFunction(18)).Invoke(instance);
    }

    /// <summary>
    /// Resets a window whose native window is gone. Must be called with the lock held.
    /// </summary>
    private static void Detach(CustomWindow window)
    {
        Windows.Remove(window);
        window.OpenRequested = false;
        window.OpenParent = null;
        window.IsLoaded = false;
        window.LayoutLoaded = false;
        window.Window = null;
        SetClosed(window);

        DisconnectInputs(window);
    }

    /// <summary>
    /// Must be called with the lock held.
    /// </summary>
    private static void SetClosed(CustomWindow window)
    {
        if (!window.Opened)
            return;

        window.Opened = false;
        ClosedWindows.Add(window);
    }

    private static void RaiseClosedEvents()
    {
        CustomWindow[] windows;
        lock (Lock)
        {
            if (ClosedWindows.Count == 0)
                return;

            windows = [.. ClosedWindows];
            ClosedWindows.Clear();
        }

        foreach (var window in windows)
            window.OnClosed();
    }

    private static void RaiseInputEvents()
    {
        CustomWindow? cancelled = null;

        // Events that are caused by the handlers have to wait for the next update, else they could keep this going forever
        for (var count = InputEvents.Count; count > 0 && InputEvents.TryDequeue(out var e); count--)
        {
            // The native instance can be gone by now
            if (!NativeInputs.TryGetValue(e.NativeInput, out var target))
                continue;

            var (window, input) = target;
            switch (e.Type)
            {
                case InputEventType.Decide:
                    window.OnDecide(input, e.Index);
                    break;
                case InputEventType.Cancel when cancelled != window: // Several instances can get the same key press
                    cancelled = window;
                    window.OnCancel(input);
                    break;
                case InputEventType.Action:
                    window.OnAction(input, e.Slot, e.Index);
                    break;
                case InputEventType.CursorMoved:
                    var control = (GuiButtonControl)input;
                    window.OnCursorMoved(control, e.OldIndex, e.Index, control.GetButton(e.OldIndex), control.GetButton(e.Index));
                    break;
            }
        }
    }

    private static void UpdateWindow(CustomWindow window)
    {
        if (window.Window is not { } native)
        {
            // The game starts the new unit and loads its layout before the unit's first update
            if (window.OpenRequested)
                CreateNativeWindow(window);

            return;
        }

        if (window.LayoutLoaded)
        {
            window.LayoutLoaded = false;

            ConnectInputs(window, native.Instance);

            window.IsLoaded = true;
            window.OnLoad(native);
        }

        if (!window.IsLoaded || !window.OpenRequested)
            return;

        // A window that is closing opens again once it is closed
        if (native.Phase == WindowPhase.Out || window.Opened && (native.State & NativeCloseRequest) != 0)
            return;

        window.OpenRequested = false;
        if (window.Opened || native.IsOpen)
            return;

        window.Opened = true;
        window.OnOpen();

        // OnOpen can close the window again
        if (!window.Opened)
            return;

        if (window.ButtonGuide is { } guide)
            WindowGuides.SetButtonGuide(native, guide);
        if (window.HelpText is { } text)
            WindowGuides.SetHelpLine(native, window.HelpTextId, text);

        native.Open(window.OpenParent);
    }

    private static void ConnectInputs(CustomWindow window, nint instance)
    {
        DisconnectInputs(window);

        var count = MemoryUtil.Read<long>(instance + 0x1370);
        for (var i = 0; i < count; i++)
        {
            var input = WrapInput(MemoryUtil.Read<nint>(instance + 0x470 + i * 0x28));

            // The game reads the button at the cursor before it calls a callback, so without buttons there can't be any
            if (input is GuiButtonControl { ButtonCount: 0 })
                continue;

            NativeInputs[input.Instance] = (window, input);

            // The game only passes the owner on to the callbacks, which need it to know the instance
            input.GetRef<nint>(0x120) = input.Instance;
            input.GetRef<nint>(0x128) = (nint)(delegate* unmanaged<nint, nint, nint, void>)&OnDecide;
            input.GetRef<nint>(0x130) = (nint)(delegate* unmanaged<nint, nint, nint, void>)&OnCancel;
            input.GetRef<nint>(0x138) = (nint)(delegate* unmanaged<nint, int, int, nint, void>)&OnAction;

            if (input is GuiButtonControl)
                input.GetRef<nint>(0x210) = (nint)(delegate* unmanaged<nint, int, int, nint, nint, void>)&OnCursorMoved;
        }
    }

    private static void DisconnectInputs(CustomWindow window)
    {
        foreach (var (instance, target) in NativeInputs)
        {
            if (target.Window == window)
                NativeInputs.TryRemove(instance, out _);
        }
    }

    private static GuiInput WrapInput(nint instance)
    {
        return MtDti.OfMtObject(instance)?.Name switch
        {
            "cGUIInstButtonList" => new GuiButtonList(instance),
            "cGUIInstButtonGrid" => new GuiButtonGrid(instance),
            "cGUIInstButtonGridLink" => new GuiButtonGridLink(instance),
            "cGUIInstButtonTree" => new GuiButtonTree(instance),
            "cGUIInstChangeNumInput" => new GuiNumInput(instance),
            _ => new GuiInput(instance)
        };
    }

    private static void CreateNativeWindow(CustomWindow window)
    {
        // uMhGUI is an abstract class so we gotta create it manually.
        var dti = MtDti.Find("uMhGUI")!;
        var instance = (nint)dti.Allocator.Allocate((nint)dti.Size);
        Constructor.Invoke(instance);

        if (_vtable.Address == 0)
            CreateVTable(MemoryUtil.Read<nint>(instance));

        MemoryUtil.GetRef<nint>(instance) = _vtable.Address;

        var native = new Window(instance)
        {
            Layer = window.Info.Layer,
            FocusLevel = window.Info.FocusLevel,
        };

        LayoutPaths[instance] = window.PathPtr;
        NativeWindows[instance] = window;
        window.Window = native;

        UnitManager.AddBottom(native, UnitLine, UnitGroup);
    }

    private static void CreateVTable(nint baseVTable)
    {
        _baseDestructor = (delegate* unmanaged<nint, uint, nint>)MemoryUtil.Read<nint>(baseVTable);

        var vtable = NativeArray<nint>.Create(VTableSize);
        for (var i = 0; i < VTableSize; i++)
            vtable[i] = MemoryUtil.Read<nint>(baseVTable + i * sizeof(nint));

        _baseSetResource = (delegate* unmanaged<nint, nint, void>)vtable[39];
        _baseFinishClose = (delegate* unmanaged<nint, void>)vtable[87];

        vtable[0] = (nint)(delegate* unmanaged<nint, uint, nint>)&Destructor;
        vtable[39] = (nint)(delegate* unmanaged<nint, nint, void>)&SetResource;
        vtable[71] = (nint)(delegate* unmanaged<nint, nint>)&GetLayoutPath;
        vtable[74] = (nint)(delegate* unmanaged<nint, void>)&OnLayoutLoaded;
        vtable[76] = (nint)(delegate* unmanaged<nint, void>)&OnMove;
        vtable[87] = (nint)(delegate* unmanaged<nint, void>)&FinishClose;
        _vtable = vtable;
    }

    [UnmanagedCallersOnly]
    private static nint Destructor(nint instance, uint flags)
    {
        try
        {
            lock (Lock)
            {
                LayoutPaths.TryRemove(instance, out _);
                OrphanedWindows.Remove(instance);

                if (NativeWindows.TryRemove(instance, out var window))
                    Detach(window);
            }

            return _baseDestructor(instance, flags);
        }
        catch (Exception e)
        {
            EntryPointGuard.Report(e, "CustomWindowManager.Destructor");
            throw;
        }
    }

    [UnmanagedCallersOnly]
    private static nint GetLayoutPath(nint instance)
    {
        try
        {
            return LayoutPaths.GetValueOrDefault(instance);
        }
        catch (Exception e)
        {
            EntryPointGuard.Report(e, "CustomWindowManager.GetLayoutPath");
            throw;
        }
    }

    [UnmanagedCallersOnly]
    private static void SetResource(nint instance, nint resource)
    {
        try
        {
            _baseSetResource(instance, resource);

            MemoryUtil.GetRef<long>(instance + 0x1370) = 0;

            var layout = MemoryUtil.Read<nint>(instance + 0x290);
            if (layout == 0)
                return;

            var file = MemoryUtil.Read<nint>(layout + 0xA8);
            var count = MemoryUtil.Read<int>(file + 0x44);
            var entries = MemoryUtil.Read<nint>(file + 0xD8);
            var instances = MemoryUtil.Read<nint>(instance + 0x2A0);
            var registered = 0;

            for (var i = 0; i < count; i++)
            {
                var dti = MtDti.OfMtObject(MemoryUtil.Read<nint>(instances + i * sizeof(nint)));
                if (dti is null || !dti.InheritsFrom("cGUIInstInput"))
                    continue;

                if (registered++ == MaxInputs)
                {
                    Log.Warn($"[CustomWindow] The layout has more than {MaxInputs} input instances, the others won't get any input");
                    return;
                }

                RegisterInput.Invoke(instance, MemoryUtil.Read<nint>(entries + i * 0x38 + 0x18), 0);
            }
        }
        catch (Exception e)
        {
            EntryPointGuard.Report(e, "CustomWindowManager.SetResource");
            throw;
        }
    }

    [UnmanagedCallersOnly]
    private static void OnLayoutLoaded(nint instance)
    {
        try
        {
            if (NativeWindows.TryGetValue(instance, out var window))
                window.LayoutLoaded = true;
        }
        catch (Exception e)
        {
            EntryPointGuard.Report(e, "CustomWindowManager.OnLayoutLoaded");
            throw;
        }
    }

    [UnmanagedCallersOnly]
    private static void OnMove(nint instance)
    {
        try
        {
            if (!NativeWindows.TryGetValue(instance, out var window) || !window.Info.BlocksGameInput)
                return;

            // This only lasts for the current frame. The game's windows do it here too, under the same condition
            if ((MemoryUtil.Read<uint>(instance + 0x2298) & 0x80000011) != 0)
                BlockGameInput.Invoke(SingletonManager.GetSingleton("sMhSteamController")!.Instance, 0, 0);
        }
        catch (Exception e)
        {
            EntryPointGuard.Report(e, "CustomWindowManager.OnMove");
            throw;
        }
    }

    [UnmanagedCallersOnly]
    private static void FinishClose(nint instance)
    {
        try
        {
            _baseFinishClose(instance);
            WindowGuides.Clear(instance);

            lock (Lock)
            {
                if (NativeWindows.TryGetValue(instance, out var window))
                    SetClosed(window);
            }
        }
        catch (Exception e)
        {
            EntryPointGuard.Report(e, "CustomWindowManager.FinishClose");
            throw;
        }
    }

    [UnmanagedCallersOnly]
    private static void OnDecide(nint input, nint index, nint button)
    {
        try
        {
            // Queue input events so callbacks can run on the main thread
            InputEvents.Enqueue(new InputEvent(InputEventType.Decide, input, (int)index));
        }
        catch (Exception e)
        {
            EntryPointGuard.Report(e, "CustomWindowManager.OnDecide");
            throw;
        }
    }

    [UnmanagedCallersOnly]
    private static void OnCancel(nint input, nint index, nint button)
    {
        try
        {
            InputEvents.Enqueue(new InputEvent(InputEventType.Cancel, input, (int)index));
        }
        catch (Exception e)
        {
            EntryPointGuard.Report(e, "CustomWindowManager.OnCancel");
            throw;
        }
    }

    [UnmanagedCallersOnly]
    private static void OnAction(nint input, int slot, int index, nint button)
    {
        try
        {
            InputEvents.Enqueue(new InputEvent(InputEventType.Action, input, index, Slot: slot));
        }
        catch (Exception e)
        {
            EntryPointGuard.Report(e, "CustomWindowManager.OnAction");
            throw;
        }
    }

    [UnmanagedCallersOnly]
    private static void OnCursorMoved(nint input, int oldIndex, int newIndex, nint oldButton, nint newButton)
    {
        try
        {
            InputEvents.Enqueue(new InputEvent(InputEventType.CursorMoved, input, newIndex, OldIndex: oldIndex));
        }
        catch (Exception e)
        {
            EntryPointGuard.Report(e, "CustomWindowManager.OnCursorMoved");
            throw;
        }
    }

    private readonly record struct InputEvent(InputEventType Type, nint NativeInput, int Index, int Slot = 0, int OldIndex = 0);

    private enum InputEventType
    {
        Decide,
        Cancel,
        Action,
        CursorMoved
    }


    private const int VTableSize = 93;
    private const int MaxInputs = 96;

    // In Window.State, until the window starts to open or close
    private const uint NativeOpenRequest = 0x10;
    private const uint NativeCloseRequest = 0x20;

    // Same as what the game uses
    private const int UnitLine = 20;
    private const ulong UnitGroup = 0x40000000;

    private static readonly Lock Lock = new();
    private static readonly List<CustomWindow> Windows = [];
    private static readonly ConcurrentDictionary<nint, CustomWindow> NativeWindows = [];
    private static readonly ConcurrentDictionary<nint, nint> LayoutPaths = []; // Also has the orphaned windows
    private static readonly HashSet<nint> OrphanedWindows = []; // Their plugin was unloaded
    private static readonly List<CustomWindow> ClosedWindows = []; // OnClosed is called during the next update
    private static readonly ConcurrentDictionary<nint, (CustomWindow Window, GuiInput Input)> NativeInputs = [];
    private static readonly ConcurrentQueue<InputEvent> InputEvents = [];

    private static NativeArray<nint> _vtable;
    private static delegate* unmanaged<nint, uint, nint> _baseDestructor;
    private static delegate* unmanaged<nint, nint, void> _baseSetResource;
    private static delegate* unmanaged<nint, void> _baseFinishClose;

    private static readonly NativeFunction<nint, nint> Constructor = new(AddressRepository.Get("Gui:Ctor"));
    private static readonly NativeAction<nint, nint, int> RegisterInput = new(AddressRepository.Get("Gui:RegisterInput"));
    private static readonly NativeAction<nint, uint, uint> BlockGameInput
        = new(AddressRepository.Get("SteamController:BlockGameInput"));
}
