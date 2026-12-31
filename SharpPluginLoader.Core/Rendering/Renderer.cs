using ImGuiNET;
using SharpPluginLoader.Core.IO;
using SharpPluginLoader.Core.Memory;
using System.Drawing;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using SharpPluginLoader.Core.Diagnostics;

namespace SharpPluginLoader.Core.Rendering
{
    public static class Renderer
    {
        /// <summary>
        /// Indicates whether the main SPL menu is currently shown.
        /// </summary>
        public static bool MenuShown => _showMenu;

#if DEBUG
        /// <summary>
        /// Indicates whether the ImGui demo window is currently shown.
        /// </summary>
        public static bool DemoShown => _showDemo;
#endif

        /// <summary>
        /// Indicates whether the game is currently running in DirectX 12 mode.
        /// </summary>
        public static bool IsDirectX12 { get; private set; }

        /// <summary>
        /// Loads a texture from the specified path.
        /// </summary>
        /// <param name="path">The path to the texture.</param>
        /// <param name="width">The width of the loaded texture.</param>
        /// <param name="height">The height of the loaded texture.</param>
        /// <returns>A handle to the loaded texture.</returns>
        /// <remarks>
        /// Textures can be any of the following formats: PNG, JPG, DDS
        /// </remarks>
        ///
        /// <example>
        /// <code>
        ///     var texture = Renderer.LoadTexture("./path/to/texture.png");
        ///     if (texture == TextureHandle.Invalid)
        ///         // handle error
        ///     ...
        ///     ImGui.Image(texture, new Vector2(100, 100));
        /// </code>
        /// </example>
        public static TextureHandle LoadTexture(string path, out uint width, out uint height)
        {
            return new TextureHandle(InternalCalls.LoadTexture(path, out width, out height));
        }

        /// <summary>
        /// Registers a custom font to be used by ImGui. This font can later be retrieved using <see cref="GetFont"/>.
        /// </summary>
        /// <param name="name">The name of the font.</param>
        /// <param name="path">The path to the font file.</param>
        /// <param name="size">The size of the font, in pixels.</param>
        /// <param name="glyphRanges">The glyph ranges to include in the font.</param>
        /// <param name="merge">Whether to merge the font with the default fonts.</param>
        /// <param name="oversampleV">The vertical oversampling factor.</param>
        /// <param name="oversampleH">The horizontal oversampling factor.</param>
        /// <remarks>
        /// Fonts must be registered before the first call to <see cref="IPlugin.OnImGuiRender"/>.
        /// Ideally, fonts should be registered in the <see cref="IPlugin.OnLoad"/> method.
        /// </remarks>
        public static unsafe void RegisterFont(string name, string path, float size, nint glyphRanges = 0,
            bool merge = false, int oversampleV = 0, int oversampleH = 0)
        {
            if (_fontsSubmitted)
            {
                Log.Error("Fonts have already been submitted.");
                return;
            }

            ImFontConfig* config;
            if (merge || oversampleV != 0 || oversampleH != 0)
            {
                config = MemoryUtil.Alloc<ImFontConfig>();
                NativeMemory.Clear(config, (nuint)sizeof(ImFontConfig));

                config->SizePixels = size;
                config->OversampleV = oversampleV == 0 ? 1 : oversampleV;
                config->OversampleH = oversampleH == 0 ? 2 : oversampleH;
                config->MergeMode = merge ? (byte)1 : (byte)0;
                config->GlyphRanges = (ushort*)glyphRanges;
                config->FontDataOwnedByAtlas = 1;
                config->RasterizerMultiply = 1.0f;
                config->RasterizerDensity = 1.0f;
                config->EllipsisChar = 0xFFFF;
                config->GlyphMaxAdvanceX = float.MaxValue;
            }
            else
            {
                config = null;
            }

            if (CustomFonts.Length == 0)
                CustomFonts = NativeArray<CustomFontNative>.Create(1);
            else
                CustomFonts.Resize(CustomFonts.Length + 1);

            CustomFonts[^1] = new CustomFontNative
            {
                Path = Utf8StringMarshaller.ConvertToUnmanaged(path),
                Name = Utf8StringMarshaller.ConvertToUnmanaged(name),
                Size = size,
                Config = config,
                GlyphRanges = (ushort*)glyphRanges,
                Font = null
            };

            Fonts[name] = null;
        }

        /// <summary>
        /// Retrieves a font by its name.
        /// </summary>
        /// <param name="name">The name of the font.</param>
        /// <returns>The font with the specified name, or <c>null</c> if the font was not found.</returns>
        /// <remarks>
        /// You can register custom fonts using <see cref="RegisterFont"/>.
        /// Registered fonts can only be retrieved after the first call to <see cref="IPlugin.OnImGuiRender"/>.
        /// </remarks>
        public static ImFontPtr GetFont(string name)
        {
            if (!Fonts.TryGetValue(name, out var font))
            {
                Log.Error($"Font '{name}' not found.");
                return null;
            }

            unsafe
            {
                if (font.NativePtr == null)
                {
                    Log.Error($"Font '{name}' has not been loaded yet.");
                    return null;
                }
            }

            return font;
        }

        public static nint GetGlyphRanges(GlyphRanges ranges)
        {
            if (ranges is < 0 or >= GlyphRanges.Count)
            {
                Log.Error($"Invalid glyph range: {ranges}");
                return 0;
            }

            return BuiltinGlyphRanges[(int)ranges];
        }

        [UnmanagedCallersOnly]
        internal static unsafe int GetCustomFonts(CustomFontNative** fonts)
        {
            try
            {
                if (_fontsSubmitted)
                {
                    *fonts = null;
                    return 0;
                }

                *fonts = CustomFonts.Pointer;
                return CustomFonts.Length;
            }
            catch (Exception e)
            {
                EntryPointGuard.Report(e, "Renderer.GetCustomFonts");
                throw;
            }
        }

        [UnmanagedCallersOnly]
        internal static unsafe void ResolveCustomFonts()
        {
            try
            {
                if (_fontsSubmitted)
                {
                    return;
                }

                foreach (var font in CustomFonts)
                {
                    var name = Utf8StringMarshaller.ConvertToManaged(font.Name);
                    if (name is null)
                    {
                        Log.Error("Failed to convert font name to managed string.");
                        continue;
                    }

                    Fonts[name] = font.Font;

                    Utf8StringMarshaller.Free(font.Name);
                    Utf8StringMarshaller.Free(font.Path);

                    MemoryUtil.Free(font.Config);
                }

                CustomFonts.Dispose();
                _fontsSubmitted = true;
            }
            catch (Exception e)
            {
                EntryPointGuard.Report(e, "Renderer.ResolveCustomFonts");
                throw;
            }
        }

        private static unsafe void SaveConfig()
        {
            LoaderGuiConfig* config = MemoryUtil.Alloc<LoaderGuiConfig>();
            config->MenuKey = Utf8StringMarshaller.ConvertToUnmanaged(_menuKey.ToString());
            var io = ImGui.GetIO();
            config->KeyboardNavigation = (io.ConfigFlags & ImGuiConfigFlags.NavEnableKeyboard) != 0;
            config->FontScale = io.FontGlobalScale;
            config->WindowTransparency = _baseAlpha;
            config->Viewports = _viewportsEnabled;
            InternalCalls.SaveGuiConfig(config);
            Utf8StringMarshaller.Free(config->MenuKey);
            MemoryUtil.Free(config);
        }

        [UnmanagedCallersOnly]
        internal static unsafe nint Initialize(Size viewportSize, Size windowSize, byte d3d12, LoaderGuiConfig* config)
        {
            try
            {
                IsDirectX12 = d3d12 != 0;

                string? keyStr = Utf8StringMarshaller.ConvertToManaged(config->MenuKey);
                if (keyStr != null && Enum.TryParse<Key>(keyStr, out var key))
                {
                    _menuKey = key;
                    _menuKeyStr = keyStr;
                }
                else
                {
                    Log.Warn($"Invalid menu key: {keyStr}, falling back to {DefaultMenuKey}");
                }

                _viewportSize = new Vector2(viewportSize.Width, viewportSize.Height);
                _windowSize = new Vector2(windowSize.Width, windowSize.Height);
                Log.Debug($"""
                           Initializing Renderer with
                               Viewport Size: {viewportSize.Width}x{viewportSize.Height}
                               Window Size: {windowSize.Width}x{windowSize.Height}
                           """);

                _mousePosScalingFactor = new Vector2(
                    _viewportSize.X / _windowSize.X,
                    _viewportSize.Y / _windowSize.Y
                );

                if (ImGui.GetCurrentContext() != 0)
                    return ImGui.GetCurrentContext();

                ImGui.CreateContext();
                var io = ImGui.GetIO();
                io.ConfigFlags |= ImGuiConfigFlags.DockingEnable;
                // Set NavNoCaptureKeyboard because it doesn't include ctrl+tab and handle it by
                // checking io.NavActive when deciding to block keyboard or not.
                io.ConfigFlags |= ImGuiConfigFlags.NavNoCaptureKeyboard;

                _viewportsEnabled = config->Viewports;
                if (_viewportsEnabled)
                {
                    io.ConfigFlags |= ImGuiConfigFlags.ViewportsEnable;
                }
                if (config->KeyboardNavigation)
                {
                    io.ConfigFlags |= ImGuiConfigFlags.NavEnableKeyboard;
                }

                io.FontGlobalScale = config->FontScale;
                _baseAlpha = config->WindowTransparency;

                SetupImGuiStyle();

                var sMhMouse = SingletonManager.GetSingleton("sMhMouse");
                if (sMhMouse is not null)
                {
                    _mouseUpdateHook = Hook.Create<MouseUpdateDelegate>(sMhMouse.GetVirtualFunction(6), m =>
                    {
                        var anyFocused = ImGui.IsWindowFocused(ImGuiFocusedFlags.AnyWindow);
                        var anyHovered = ImGui.IsWindowHovered(ImGuiHoveredFlags.AnyWindow);

                        if (anyFocused || anyHovered)
                        {
                            // Tell the game to not reset the cursor to the middle of the screen
                            // when Camera Mouse Controls are on.
                            // MonsterHunterWorld.exe+4898F0 - cmp [rax+000147A8],r15b(0)
                            MemoryUtil.GetRef<byte>(Gui.SingletonInstance.Instance + 0x147A8) = 0x1;
                        }

                        _mouseUpdateHook.Original(m);

                        if (anyFocused || anyHovered)
                        {
                            MemoryUtil.GetRef<int>(m + 0x17C) = 0; // Scroll wheel.
                        }

                        if (anyFocused)
                        {
                            // Zero mouse delta used for camera movement.
                            MemoryUtil.GetRef<ulong>(m + 0xFC) = 0L; // dX(int), dY(int).
                            MemoryUtil.GetRef<byte>(m + 0x108) = 0x0; // Combat.
                            MemoryUtil.GetRef<byte>(m + 0x188) = 0x0; // Menu.
                            MemoryUtil.GetRef<byte>(m + 0x194) = 0x0; // Dialogue.
                            _lastUpdateHadFocus = true;
                        }
                        else if (anyHovered || _lastUpdateHadFocus)
                        {
                            // Block mouse1 clicks. Use _lastUpdateHadFocus to more consistently block
                            // a click used to unfocus the ImGui window.
                            ref byte m1Combat = ref MemoryUtil.GetRef<byte>(m + 0x108);
                            ref byte m1Menu = ref MemoryUtil.GetRef<byte>(m + 0x188);
                            ref byte m1Dialogue = ref MemoryUtil.GetRef<byte>(m + 0x194);
                            if ((m1Combat & 0x1) == 0 && (m1Menu & 0x1) == 0 && (m1Dialogue & 0x1) == 0) // Wait for release.
                            {
                                _lastUpdateHadFocus = false;
                            }
                            m1Combat &= 0xFE;
                            m1Menu &= 0xFE;
                            m1Dialogue &= 0xFE;
                        }
                    });
                }

                var sMhKeyboard = SingletonManager.GetSingleton("sMhKeyboard");
                if (sMhKeyboard is not null)
                {
                    _keyboardUpdateHook = Hook.Create<KeyboardUpdateDelegate>(AddressRepository.Get("Keyboard:WriteInput"), (kb, kbState) =>
                    {
                        _keyboardUpdateHook.Original(kb, kbState);

                        if (_lastUpdateHadKeyboard)
                        {
                            // Block Escape/Enter if they were presumably used to exit an input field.
                            // If for some reason the menu key is being held here, this will supersede it
                            // and cause the menu to be re-toggled on the release of Escape or Enter.
                            if (Input.IsDown(Key.Escape))
                            {
                                _waitForRelease = Key.Escape;
                            }
                            else if (Input.IsDown(Key.Enter))
                            {
                                _waitForRelease = Key.Enter;
                            }
                        }

                        if (_waitForRelease == null)
                        {
                            // Block the key used to bring up the menu.
                            if (Input.IsDown(_menuKey))
                            {
                                _showMenu = !_showMenu;
                                if (!_showMenu && _optionsChanged)
                                {
                                    SaveConfig();
                                    _optionsChanged = false;
                                }
                                _waitForRelease = _menuKey;
                            }
    #if DEBUG
                            else if (Input.IsDown(_demoKey))
                            {
                                _showDemo = !_showDemo;
                                _waitForRelease = _demoKey;
                            }
    #endif
                        }

                        unsafe
                        {
                            KeyboardState* state = (KeyboardState*)kbState;

                            if (_waitForRelease != null)
                            {
                                byte* vkTable = (byte*)(kb + 0x38);
                                byte vk = vkTable[(int)_waitForRelease];
                                uint vkMask = 1u << (vk & 0x1F);
                                // No longer down = Released.
                                if ((state->On[vk >> 5] & vkMask) == 0)
                                {
                                    _waitForRelease = null;
                                }
                                else
                                {
                                    // On the update a key is first "Down", it seems to only be set in
                                    // KeyboardState::On. So negating that should effectively block it.
                                    state->On[vk >> 5] &= ~vkMask;
                                }
                            }

                            var io = ImGui.GetIO();
                            _lastUpdateHadKeyboard = io.WantCaptureKeyboard || io.NavActive;
                            if (_lastUpdateHadKeyboard)
                            {
                                NativeMemory.Clear((byte*)state, (nuint)Marshal.SizeOf<KeyboardState>());
                            }
                        }
                    });
                }

                Log.Debug("Renderer.Initialize");

                return ImGui.GetCurrentContext();
            }
            catch (Exception e)
            {
                EntryPointGuard.Report(e, "Renderer.Initialize");
                throw;
            }
        }

        [UnmanagedCallersOnly]
        internal static void Render()
        {
            try
            {
                foreach (var plugin in PluginManager.Instance.GetPlugins(p => p.OnRender))
                    plugin.OnRender();
            }
            catch (Exception e)
            {
                EntryPointGuard.Report(e, "Renderer.Render");
                throw;
            }
        }

        [UnmanagedCallersOnly]
        internal static unsafe nint ImGuiRender()
        {
            try
            {
                var io = ImGui.GetIO();
                var anyFocused = ImGui.IsWindowFocused(ImGuiFocusedFlags.AnyWindow);
                var anyHovered = ImGui.IsWindowHovered(ImGuiHoveredFlags.AnyWindow);
                io.MouseDrawCursor = anyFocused || anyHovered;
                io.DisplaySize = _viewportSize;

                if (_showMenu)
                    ImGui.GetStyle().Alpha = anyFocused ? _baseAlpha : Math.Max(_baseAlpha - 0.5f, 0.25f);

                ImGui.NewFrame();
                if (_showMenu)
                {
                    if (ImGui.Begin("SharpPluginLoader", ref _showMenu, ImGuiWindowFlags.MenuBar))
                    {
                        if (ImGui.BeginMenuBar())
                        {
                            if (ImGui.BeginMenu("Options"))
                            {
                                Key parsedKey;
                                bool typedKeyValid = Enum.TryParse<Key>(_menuKeyStr, true, out parsedKey);
                                if (!typedKeyValid)
                                {
                                    ImGui.PushStyleColor(ImGuiCol.Text, 0xFF0000FF);
                                }
                                if (ImGui.InputText("Menu Key", ref _menuKeyStr, 12, ImGuiInputTextFlags.EnterReturnsTrue))
                                {
                                    if (Enum.TryParse<Key>(_menuKeyStr, true, out parsedKey))
                                    {
                                        _menuKey = parsedKey;
                                        _optionsChanged = true;
                                    }
                                }
                                if (!typedKeyValid)
                                {
                                    ImGui.PopStyleColor();
                                }

                                bool keyboardNav = (io.ConfigFlags & ImGuiConfigFlags.NavEnableKeyboard) != 0;
                                if (ImGui.Checkbox("Keyboard Navigation", ref keyboardNav))
                                {
                                    if (keyboardNav)
                                    {
                                        io.ConfigFlags |= ImGuiConfigFlags.NavEnableKeyboard;
                                    }
                                    else
                                    {
                                        io.ConfigFlags &= ~ImGuiConfigFlags.NavEnableKeyboard;
                                    }
                                    _optionsChanged = true;
                                }

                                if (ImGui.SliderFloat("Font Scale",
                                    ref io.FontGlobalScale,
                                    0.5f, 2.0f, null, ImGuiSliderFlags.NoRoundToFormat))
                                {
                                    _optionsChanged = true;
                                }

                                if (ImGui.SliderFloat("Window Transparency",
                                    ref _baseAlpha,
                                    0.25f, 1.0f, null, ImGuiSliderFlags.NoRoundToFormat))
                                {
                                    ImGui.GetStyle().DisabledAlpha = _baseAlpha;
                                    _optionsChanged = true;
                                }

                                if (ImGui.Checkbox("Multi-Viewport (Restart Required)", ref _viewportsEnabled))
                                {
                                    _optionsChanged = true;
                                }

                                ImGui.Checkbox("Draw Primitives as Wireframe",
                                    ref MemoryUtil.AsRef(_renderingOptionPointers.DrawPrimitivesAsWireframe));

                                ImGui.SliderFloat("Line Thickness",
                                    ref MemoryUtil.AsRef(_renderingOptionPointers.LineThickness),
                                    1.0f, 10.0f);

                                ImGui.EndMenu();
                            }
                            else if (_optionsChanged)
                            {
                                SaveConfig();
                                _optionsChanged = false;
                            }

                            // Right-aligned, unless the window is too narrow
                            var versionPos = ImGui.GetWindowWidth() - ImGui.CalcTextSize(BuildInfo.Version).X - ImGui.GetStyle().WindowPadding.X;
                            ImGui.SetCursorPosX(Math.Max(ImGui.GetCursorPosX(), versionPos));
                            ImGui.Text(BuildInfo.Version);

                            ImGui.EndMenuBar();
                        }

                        foreach (var plugin in PluginManager.Instance.GetPlugins(pluginData => pluginData.OnImGuiRender))
                        {
                            if (plugin.PluginData.ImGuiWrappedInTreeNode)
                            {
                                if (ImGui.TreeNodeEx(plugin.Name,
                                        ImGuiTreeNodeFlags.FramePadding | ImGuiTreeNodeFlags.SpanAvailWidth))
                                {
                                    plugin.OnImGuiRender();
                                    ImGui.TreePop();
                                }
                            }
                            else
                            {
                                plugin.OnImGuiRender();
                            }
                        }
                    }

                    ImGui.End();
                }

                foreach (var plugin in PluginManager.Instance.GetPlugins(p => p.OnImGuiFreeRender))
                    plugin.OnImGuiFreeRender();

    #if DEBUG
                if (_showDemo)
                    ImGui.ShowDemoWindow(ref _showDemo);
    #endif

                ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, 5.0f);
                InternalCalls.RenderNotifications();
                ImGui.PopStyleVar();

                ImGui.EndFrame();
                ImGui.Render();

                return (nint)ImGui.GetDrawData().NativePtr;
            }
            catch (Exception e)
            {
                EntryPointGuard.Report(e, "Renderer.ImGuiRender");
                throw;
            }
        }

        [UnmanagedCallersOnly]
        internal static unsafe void CreateShader(ShaderInfo* info)
        {
            try
            {
                foreach (var plugin in PluginManager.Instance.GetPlugins(p => p.OnCreateShader))
                    plugin.OnCreateShader(info);
            }
            catch (Exception e)
            {
                EntryPointGuard.Report(e, "Renderer.CreateShader");
                throw;
            }
        }

        internal static void Shutdown()
        {
            ImGui.DestroyContext();
            Log.Debug("Renderer.Shutdown");
        }

        [UnmanagedCallersOnly]
        internal static unsafe void SetRenderingOptions(RenderingOptionPointers* pointers)
        {
            try
            {
                _renderingOptionPointers = *pointers;
            }
            catch (Exception e)
            {
                EntryPointGuard.Report(e, "Renderer.SetRenderingOptions");
                throw;
            }
        }

        private static void SetupImGuiStyle()
        {
            var style = ImGui.GetStyle();

            style.Alpha = _baseAlpha;
            style.DisabledAlpha = _baseAlpha;
            style.WindowPadding = new Vector2(12.0f, 12.0f);
            style.WindowRounding = 2.0f;
            style.WindowBorderSize = 1.0f;
            style.WindowMinSize = new Vector2(20.0f, 20.0f);
            style.WindowTitleAlign = new Vector2(0.5f, 0.5f);
            style.WindowMenuButtonPosition = ImGuiDir.None;
            style.ChildRounding = 0.0f;
            style.ChildBorderSize = 1.0f;
            style.PopupRounding = 0.0f;
            style.PopupBorderSize = 1.0f;
            style.FramePadding = new Vector2(6.0f, 6.0f);
            style.FrameRounding = 1.0f;
            style.FrameBorderSize = 0.0f;
            style.ItemSpacing = new Vector2(8.0f, 6.0f);
            style.ItemInnerSpacing = new Vector2(6.0f, 3.0f);
            style.CellPadding = new Vector2(12.0f, 6.0f);
            style.IndentSpacing = 14.0f;
            style.ColumnsMinSpacing = 6.0f;
            style.ScrollbarSize = 12.0f;
            style.ScrollbarRounding = 0.0f;
            style.GrabMinSize = 12.0f;
            style.GrabRounding = 1.0f;
            style.TabRounding = 0.0f;
            style.TabBorderSize = 0.0f;
            style.TabMinWidthForCloseButton = 0.0f;
            style.ColorButtonPosition = ImGuiDir.Right;
            style.ButtonTextAlign = new Vector2(0.5f, 0.5f);
            style.SelectableTextAlign = new Vector2(0.0f, 0.0f);

            style.Colors[(int)ImGuiCol.Text] = new Vector4(1.0f, 1.0f, 1.0f, 1.0f);
            style.Colors[(int)ImGuiCol.TextDisabled] = new Vector4(0.2745098173618317f, 0.3176470696926117f, 0.4509803950786591f, 1.0f);
            style.Colors[(int)ImGuiCol.WindowBg] = new Vector4(0.0784313753247261f, 0.08627451211214066f, 0.1019607856869698f, 1.0f);
            style.Colors[(int)ImGuiCol.ChildBg] = new Vector4(0.0784313753247261f, 0.08627451211214066f, 0.1019607856869698f, 1.0f);
            style.Colors[(int)ImGuiCol.PopupBg] = new Vector4(0.0784313753247261f, 0.08627451211214066f, 0.1019607856869698f, 1.0f);
            style.Colors[(int)ImGuiCol.Border] = new Vector4(0.1568627506494522f, 0.168627455830574f, 0.1921568661928177f, 1.0f);
            style.Colors[(int)ImGuiCol.BorderShadow] = new Vector4(0.0784313753247261f, 0.08627451211214066f, 0.1019607856869698f, 1.0f);
            style.Colors[(int)ImGuiCol.FrameBg] = new Vector4(0.1176470592617989f, 0.1333333402872086f, 0.1490196138620377f, 1.0f);
            style.Colors[(int)ImGuiCol.FrameBgHovered] = new Vector4(0.1568627506494522f, 0.168627455830574f, 0.1921568661928177f, 1.0f);
            style.Colors[(int)ImGuiCol.FrameBgActive] = new Vector4(0.2352941185235977f, 0.2156862765550613f, 0.5960784554481506f, 1.0f);
            style.Colors[(int)ImGuiCol.TitleBg] = new Vector4(0.0470588244497776f, 0.05490196123719215f, 0.07058823853731155f, 1.0f);
            style.Colors[(int)ImGuiCol.TitleBgActive] = new Vector4(0.0470588244497776f, 0.05490196123719215f, 0.07058823853731155f, 1.0f);
            style.Colors[(int)ImGuiCol.TitleBgCollapsed] = new Vector4(0.0784313753247261f, 0.08627451211214066f, 0.1019607856869698f, 1.0f);
            style.Colors[(int)ImGuiCol.MenuBarBg] = new Vector4(0.09803921729326248f, 0.105882354080677f, 0.1215686276555061f, 1.0f);
            style.Colors[(int)ImGuiCol.ScrollbarBg] = new Vector4(0.0470588244497776f, 0.05490196123719215f, 0.07058823853731155f, 1.0f);
            style.Colors[(int)ImGuiCol.ScrollbarGrab] = new Vector4(0.1176470592617989f, 0.1333333402872086f, 0.1490196138620377f, 1.0f);
            style.Colors[(int)ImGuiCol.ScrollbarGrabHovered] = new Vector4(0.1568627506494522f, 0.168627455830574f, 0.1921568661928177f, 1.0f);
            style.Colors[(int)ImGuiCol.ScrollbarGrabActive] = new Vector4(0.1176470592617989f, 0.1333333402872086f, 0.1490196138620377f, 1.0f);
            style.Colors[(int)ImGuiCol.CheckMark] = new Vector4(0.4980392158031464f, 0.5137255191802979f, 1.0f, 1.0f);
            style.Colors[(int)ImGuiCol.SliderGrab] = new Vector4(0.4980392158031464f, 0.5137255191802979f, 1.0f, 1.0f);
            style.Colors[(int)ImGuiCol.SliderGrabActive] = new Vector4(0.5372549295425415f, 0.5529412031173706f, 1.0f, 1.0f);
            style.Colors[(int)ImGuiCol.Button] = new Vector4(0.257f, 0.267f, 0.554f, 1.0f);
            style.Colors[(int)ImGuiCol.ButtonHovered] = new Vector4(0.196078434586525f, 0.1764705926179886f, 0.5450980663299561f, 1.0f);
            style.Colors[(int)ImGuiCol.ButtonActive] = new Vector4(0.2352941185235977f, 0.2156862765550613f, 0.5960784554481506f, 1.0f);
            style.Colors[(int)ImGuiCol.Header] = new Vector4(0.1176470592617989f, 0.1333333402872086f, 0.1490196138620377f, 1.0f);
            style.Colors[(int)ImGuiCol.HeaderHovered] = new Vector4(0.196078434586525f, 0.1764705926179886f, 0.5450980663299561f, 1.0f);
            style.Colors[(int)ImGuiCol.HeaderActive] = new Vector4(0.2352941185235977f, 0.2156862765550613f, 0.5960784554481506f, 1.0f);
            style.Colors[(int)ImGuiCol.Separator] = new Vector4(0.1568627506494522f, 0.1843137294054031f, 0.250980406999588f, 1.0f);
            style.Colors[(int)ImGuiCol.SeparatorHovered] = new Vector4(0.1568627506494522f, 0.1843137294054031f, 0.250980406999588f, 1.0f);
            style.Colors[(int)ImGuiCol.SeparatorActive] = new Vector4(0.1568627506494522f, 0.1843137294054031f, 0.250980406999588f, 1.0f);
            style.Colors[(int)ImGuiCol.ResizeGrip] = new Vector4(0.1176470592617989f, 0.1333333402872086f, 0.1490196138620377f, 1.0f);
            style.Colors[(int)ImGuiCol.ResizeGripHovered] = new Vector4(0.196078434586525f, 0.1764705926179886f, 0.5450980663299561f, 1.0f);
            style.Colors[(int)ImGuiCol.ResizeGripActive] = new Vector4(0.2352941185235977f, 0.2156862765550613f, 0.5960784554481506f, 1.0f);
            style.Colors[(int)ImGuiCol.Tab] = new Vector4(0.0470588244497776f, 0.05490196123719215f, 0.07058823853731155f, 1.0f);
            style.Colors[(int)ImGuiCol.TabHovered] = new Vector4(0.1176470592617989f, 0.1333333402872086f, 0.1490196138620377f, 1.0f);
            style.Colors[(int)ImGuiCol.TabActive] = new Vector4(0.09803921729326248f, 0.105882354080677f, 0.1215686276555061f, 1.0f);
            style.Colors[(int)ImGuiCol.TabUnfocused] = new Vector4(0.0470588244497776f, 0.05490196123719215f, 0.07058823853731155f, 1.0f);
            style.Colors[(int)ImGuiCol.TabUnfocusedActive] = new Vector4(0.0784313753247261f, 0.08627451211214066f, 0.1019607856869698f, 1.0f);
            style.Colors[(int)ImGuiCol.PlotLines] = new Vector4(0.5215686559677124f, 0.6000000238418579f, 0.7019608020782471f, 1.0f);
            style.Colors[(int)ImGuiCol.PlotLinesHovered] = new Vector4(0.03921568766236305f, 0.9803921580314636f, 0.9803921580314636f, 1.0f);
            style.Colors[(int)ImGuiCol.PlotHistogram] = new Vector4(1.0f, 0.2901960909366608f, 0.5960784554481506f, 1.0f);
            style.Colors[(int)ImGuiCol.PlotHistogramHovered] = new Vector4(0.9960784316062927f, 0.4745098054409027f, 0.6980392336845398f, 1.0f);
            style.Colors[(int)ImGuiCol.TableHeaderBg] = new Vector4(0.0470588244497776f, 0.05490196123719215f, 0.07058823853731155f, 1.0f);
            style.Colors[(int)ImGuiCol.TableBorderStrong] = new Vector4(0.0470588244497776f, 0.05490196123719215f, 0.07058823853731155f, 1.0f);
            style.Colors[(int)ImGuiCol.TableBorderLight] = new Vector4(0.0f, 0.0f, 0.0f, 1.0f);
            style.Colors[(int)ImGuiCol.TableRowBg] = new Vector4(0.1176470592617989f, 0.1333333402872086f, 0.1490196138620377f, 1.0f);
            style.Colors[(int)ImGuiCol.TableRowBgAlt] = new Vector4(0.09803921729326248f, 0.105882354080677f, 0.1215686276555061f, 1.0f);
            style.Colors[(int)ImGuiCol.TextSelectedBg] = new Vector4(0.2352941185235977f, 0.2156862765550613f, 0.5960784554481506f, 1.0f);
            style.Colors[(int)ImGuiCol.DragDropTarget] = new Vector4(0.4980392158031464f, 0.5137255191802979f, 1.0f, 1.0f);
            style.Colors[(int)ImGuiCol.NavHighlight] = new Vector4(0.4980392158031464f, 0.5137255191802979f, 1.0f, 1.0f);
            style.Colors[(int)ImGuiCol.NavWindowingHighlight] = new Vector4(0.4980392158031464f, 0.5137255191802979f, 1.0f, 1.0f);
            style.Colors[(int)ImGuiCol.NavWindowingDimBg] = new Vector4(0.196078434586525f, 0.1764705926179886f, 0.5450980663299561f, 0.501960813999176f);
            style.Colors[(int)ImGuiCol.ModalWindowDimBg] = new Vector4(0.196078434586525f, 0.1764705926179886f, 0.5450980663299561f, 0.501960813999176f);
        }

        private static nint GetCursorPositionHook(nint app, out Point pos)
        {
            var result = _getCursorPositionHook.Original(app, out pos);
            _mousePos = new Vector2(pos.X, pos.Y);
            if (ImGui.GetCurrentContext() == 0)
                return result;

            if (ImGui.GetIO().MouseDrawCursor)
            {
                pos.X = 0;
                pos.Y = 0;
            }

            return result;
        }

        private delegate nint GetCursorPositionDelegate(nint app, out Point pos);
        private delegate void MouseUpdateDelegate(nint sMhMouse);
        private static Hook<GetCursorPositionDelegate> _getCursorPositionHook = null!;
        private static Hook<MouseUpdateDelegate> _mouseUpdateHook = null!;
        private delegate void KeyboardUpdateDelegate(nint sMhKeyboard, nint kbState);
        private static Hook<KeyboardUpdateDelegate> _keyboardUpdateHook = null!;
        private static bool _lastUpdateHadFocus = false;
        private static bool _lastUpdateHadKeyboard = false;
        private static Key? _waitForRelease = null;
        private static bool _showMenu = false;
        private static Key _menuKey = DefaultMenuKey;
        private static string _menuKeyStr = DefaultMenuKey.ToString();
#if DEBUG
        private static bool _showDemo = false;
        private static Key _demoKey = DefaultDemoKey;
#endif
        private static float _baseAlpha = 1.0f;
        private static RenderingOptionPointers _renderingOptionPointers;
        private static bool _optionsChanged = false;
        private static bool _viewportsEnabled = false;
        private static Vector2 _viewportSize;
        private static Vector2 _windowSize;
        private static Vector2 _mousePos;
        private static Vector2 _mousePosScalingFactor;
        private static bool _fontsSubmitted = false;

        private static NativeArray<CustomFontNative> CustomFonts;
        private static readonly Dictionary<string, ImFontPtr> Fonts = [];

        private static readonly nint[] BuiltinGlyphRanges =
        [
            GlyphRangeFactory.CreateGlyphRanges(GlyphRanges.Default),
            GlyphRangeFactory.CreateGlyphRanges(GlyphRanges.Greek),
            GlyphRangeFactory.CreateGlyphRanges(GlyphRanges.Korean),
            GlyphRangeFactory.CreateGlyphRanges(GlyphRanges.Japanese),
            GlyphRangeFactory.CreateGlyphRanges(GlyphRanges.ChineseFull),
            GlyphRangeFactory.CreateGlyphRanges(GlyphRanges.ChineseSimplifiedCommon),
            GlyphRangeFactory.CreateGlyphRanges(GlyphRanges.Cyrillic),
            GlyphRangeFactory.CreateGlyphRanges(GlyphRanges.Thai),
            GlyphRangeFactory.CreateGlyphRanges(GlyphRanges.Vietnamese)
        ];

        private const Key DefaultMenuKey = Key.F9;
        private const Key DefaultDemoKey = Key.F10;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal unsafe struct RenderingOptionPointers
    {
        public float* LineThickness;
        public bool* DrawPrimitivesAsWireframe;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal unsafe struct CustomFontNative
    {
        public byte* Path;
        public byte* Name;
        public float Size;
        public ImFontConfig* Config;
        public ushort* GlyphRanges;
        public ImFont* Font;
    }

    [StructLayout(LayoutKind.Sequential)]
    public unsafe struct LoaderGuiConfig
    {
        public byte* MenuKey;
        public bool KeyboardNavigation;
        public float FontScale;
        public float WindowTransparency;
        public bool Viewports;
    }

    public enum ShaderSourceType : int
    {
        HLSL = 0,
        Binary = 1
    }

    [StructLayout(LayoutKind.Sequential)]
    public unsafe struct ShaderReplacement
    {
        public ShaderSourceType Type;
        public int Length;
        public byte* Source;
        public unsafe void Set(byte[] source, ShaderSourceType type)
        {
            Type = type;
            Length = source.Length;
            fixed (ShaderReplacement* thisPtr = &this)
            {
                fixed (byte* sourcePtr = source)
                {
                    InternalCalls.AllocateShaderReplacement(thisPtr, sourcePtr, source.Length);
                }
            }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    public unsafe struct ShaderInfo
    {
        public fixed sbyte DxbcHash[36];
        public ShaderReplacement Replacement;
    }
}
