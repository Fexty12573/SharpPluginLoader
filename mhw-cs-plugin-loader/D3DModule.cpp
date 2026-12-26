#include "D3DModule.h"

#include <dxgi1_4.h>
#include <d3dx12.h>
#include <d3dcompiler.h>

#include "CoreClr.h"
#include "Config.h"
#include "Log.h"
#include "NativePluginFramework.h"

#include <Windows.h>
#include <imgui_impl.h>

#include "imgui_impl_dx12.h"
#include "imgui_impl_dx11.h"
#include "imgui_impl_win32.h"

#include "ChunkModule.h"
#include "HResultHandler.h"
#include "PatternScan.h"

// DirectXTK12 References SerializeRootSignature so we need to link this
#pragma comment(lib, "d3d12.lib")

// With multi-viewports enabled, ImGui creates a real OS window per detached ImGui window. Those windows are created on
// the render thread. As such, the messages of those windows are also delivered to the render thread. But since the
// game has its message loop in a different thread, these messages are never actually forwarded to these viewport windows.
// So instead we just do it ourselves.
static void dispatch_viewport_window_messages() {
    if (igGetIO()->ConfigFlags & ImGuiConfigFlags_ViewportsEnable) {
        ImGui_ImplWin32_DispatchPlatformWindowMessages();
    }
}

void D3DModule::initialize(CoreClr* coreclr) {
    if (!preloader::LoaderConfig::get().get_imgui_rendering_enabled()) {
        dlog::debug("Skipping D3D module initialization because ImGui rendering is disabled");
        return;
    }

    // Directory for delay loaded DLLs
    AddDllDirectory(TEXT("nativePC/plugins/CSharp/Loader"));

    m_core_initialize_imgui = coreclr->get_method<ImGuiContext*(MtSize, MtSize, bool, const preloader::LoaderGuiConfig*)>(
        config::SPL_CORE_ASSEMBLY_NAME,
        L"SharpPluginLoader.Core.Rendering.Renderer",
        L"Initialize"
    );
    m_core_render = coreclr->get_method<void()>(
        config::SPL_CORE_ASSEMBLY_NAME,
        L"SharpPluginLoader.Core.Rendering.Renderer",
        L"Render"
    );
    m_core_imgui_render = coreclr->get_method<ImDrawData*()>(
        config::SPL_CORE_ASSEMBLY_NAME,
        L"SharpPluginLoader.Core.Rendering.Renderer",
        L"ImGuiRender"
    );
    m_core_get_custom_fonts = coreclr->get_method<int(CustomFont**)>(
        config::SPL_CORE_ASSEMBLY_NAME,
        L"SharpPluginLoader.Core.Rendering.Renderer",
        L"GetCustomFonts"
    );
    m_core_resolve_custom_fonts = coreclr->get_method<void()>(
        config::SPL_CORE_ASSEMBLY_NAME,
        L"SharpPluginLoader.Core.Rendering.Renderer",
        L"ResolveCustomFonts"
    );
    m_core_create_shader = coreclr->get_method<void(ShaderInfo*)>(
        config::SPL_CORE_ASSEMBLY_NAME,
        L"SharpPluginLoader.Core.Rendering.Renderer",
        L"CreateShader"
    );
    m_get_singleton = coreclr->get_method<void*(const char*)>(
        config::SPL_CORE_ASSEMBLY_NAME,
        L"SharpPluginLoader.Core.SingletonManager",
        L"GetSingletonNative"
    );

    const auto render_assignment = (void*)NativePluginFramework::get_repository_address("sMhRender:Assignment");
    m_create_renderer_hook = safetyhook::create_mid(render_assignment, [](safetyhook::Context& ctx) {
        const auto self = NativePluginFramework::get_module<D3DModule>();
        self->m_render_singleton = ctx.rax;
        self->common_initialize(self->m_render_singleton);
    });

    coreclr->add_internal_call("LoadTexture", load_texture);
    coreclr->add_internal_call("UnloadTexture", unload_texture);
    coreclr->add_internal_call("RegisterTexture", register_texture);

    coreclr->add_internal_call("AllocateShaderReplacement", allocate_shader_replacement);

    coreclr->add_internal_call("SaveGuiConfig", preloader::LoaderConfig::save_gui_config);
}

void D3DModule::shutdown() {
    m_d3d_present_hook.reset();

    if (m_is_d3d12) {
        m_d3d_signal_hook.reset();
    }
}

void D3DModule::common_initialize(const uintptr_t render_singleton) {
    const uintptr_t callIsD3D12 = PatternScanner::find_first(
        Pattern::from_string("E8 05 7D 14 00 4C 8B 8D D8 08 00 00 84 C0 0F B6 85 F0 08 00 00")
    );
    const auto isD3D12 = (bool(*)())(resolve_x86_relative_call(callIsD3D12));
    dlog::debug("Found cD3DRender::isD3D12 at {:p}", (void*)isD3D12);

    m_is_d3d12 = isD3D12();
    dlog::debug("Initializing D3D module for {}", m_is_d3d12 ? "D3D12" : "D3D11");

    const auto game_revision = std::string(NativePluginFramework::get_game_revision());
    if (game_revision != std::string(AddressRepository::UNKNOWN_REVISION)) {
        const auto game_window_name = std::format("MONSTER HUNTER: WORLD({})", game_revision);
        dlog::debug("Looking for game window: {}", game_window_name);

        m_game_window = FindWindowA(nullptr, game_window_name.c_str());
        if (!m_game_window) {
            dlog::warn("Couldn't find game window ({})", GetLastError());
        }
    }

    const auto renderer = *(uintptr_t*)(render_singleton + 0x78);
    if (m_is_d3d12) {
        initialize_for_d3d12(renderer);
    } else {
        initialize_for_d3d11(renderer);
    }
}

void D3DModule::initialize_for_d3d12(const uintptr_t renderer) {
    m_swap_chain = *(IDXGISwapChain**)(renderer + 0x1470);
    m_d3d12_command_queue = *(ID3D12CommandQueue**)(renderer + 0x20);
    dlog::debug("D3D12 Command Queue found at {:p}", (void*)m_d3d12_command_queue);
    if (FAILED(m_swap_chain->GetDevice(IID_PPV_ARGS(&m_d3d12_device)))) {
        dlog::error("Failed to get D3D12 device during initialization");
        return;
    }

    const auto swap_chain_vft = *(void***)m_swap_chain;
    const auto cmd_queue_vft = *(void***)m_d3d12_command_queue;
    const auto device_vft = *(void***)m_d3d12_device;

    const auto present = swap_chain_vft[8];
    const auto resize_buffers = swap_chain_vft[13];
    const auto signal = cmd_queue_vft[14];
    const auto create_graphics_pipeline_state = device_vft[10];
    const auto create_compute_pipeline_state = device_vft[11];

    m_d3d_present_hook = safetyhook::create_inline(present, d3d12_present_hook);
    m_d3d_resize_buffers_hook = safetyhook::create_inline(resize_buffers, d3d_resize_buffers_hook);
    m_d3d_signal_hook = safetyhook::create_inline(signal, d3d12_signal_hook);
    m_d3d_create_graphics_pipeline_hook = safetyhook::create_inline(create_graphics_pipeline_state, d3d12_create_graphics_pipeline_state_hook);
    m_d3d_create_compute_pipeline_hook = safetyhook::create_inline(create_compute_pipeline_state, d3d12_create_compute_pipeline_state_hook);
}

void D3DModule::initialize_for_d3d11(const uintptr_t renderer) {
    m_swap_chain = *(IDXGISwapChain**)(renderer + 0x1488);
    if (FAILED(m_swap_chain->GetDevice(IID_PPV_ARGS(&m_d3d11_device)))) {
        dlog::error("Failed to get D3D11 device during initialization");
        return;
    }

    const auto swap_chain_vft = *(void***)m_swap_chain;
    const auto device_vft = *(void***)m_d3d11_device;

    const auto present = swap_chain_vft[8];
    const auto resize_buffers = swap_chain_vft[13];
    const auto create_vertex_shader = device_vft[12];
    const auto create_pixel_shader = device_vft[15];
    const auto create_compute_shader = device_vft[18];

    m_d3d_present_hook = safetyhook::create_inline(present, d3d11_present_hook);
    m_d3d_resize_buffers_hook = safetyhook::create_inline(resize_buffers, d3d_resize_buffers_hook);
    m_d3d_create_vertex_shader_hook = safetyhook::create_inline(create_vertex_shader, d3d11_create_vertex_shader_hook);
    m_d3d_create_pixel_shader_hook = safetyhook::create_inline(create_pixel_shader, d3d11_create_pixel_shader_hook);
    m_d3d_create_compute_shader_hook = safetyhook::create_inline(create_compute_shader, d3d11_create_compute_shader_hook);
}

void D3DModule::imgui_load_fonts() {
    if (m_fonts_loaded) {
        return;
    }

    const auto& io = *igGetIO();
    ImFontAtlas_Clear(io.Fonts);

    CustomFont* custom_fonts;
    const int custom_font_count = m_core_get_custom_fonts(&custom_fonts);

    const auto& chunk_module = NativePluginFramework::get_module<ChunkModule>();
    const auto& default_chunk = chunk_module->request_chunk("Default");
    const auto& roboto = default_chunk->get_file("/Resources/Roboto-Medium.ttf");
    const auto& noto_sans_jp = default_chunk->get_file("/Resources/NotoSansJP-Regular.ttf");
    const auto& fa6 = default_chunk->get_file("/Resources/fa-solid-900.ttf");

    ImFontConfig* font_cfg = ImFontConfig_ImFontConfig();
    font_cfg->FontDataOwnedByAtlas = false;
    font_cfg->MergeMode = false;

    ImFontAtlas_AddFontFromMemoryTTF(io.Fonts, roboto->Contents.data(), (i32)roboto->size(), 16.0f, font_cfg, nullptr);
    font_cfg->MergeMode = true;
    ImFontAtlas_AddFontFromMemoryTTF(io.Fonts, noto_sans_jp->Contents.data(), (i32)noto_sans_jp->size(), 18.0f, font_cfg, s_japanese_glyph_ranges);
    ImFontAtlas_AddFontFromMemoryTTF(io.Fonts, fa6->Contents.data(), (i32)fa6->size(), 16.0f, font_cfg, icons_ranges);

    for (int i = 0; i < custom_font_count; ++i) {
        auto& font = custom_fonts[i];
        font.Font = ImFontAtlas_AddFontFromFileTTF(io.Fonts, font.Path, font.Size, font.Config, font.GlyphRanges);
        dlog::debug("Loaded custom font: {} - {}", font.Name, font.Path);
    }

    ImFontAtlas_Build(io.Fonts);

    ImFontConfig_destroy(font_cfg);

    m_core_resolve_custom_fonts();

    m_fonts_loaded = true;
}

void D3DModule::common_initialize_imgui(IDXGISwapChain* swap_chain, DXGI_SWAP_CHAIN_DESC* desc, bool d3d12) {
    HandleResult(swap_chain->GetDesc(desc));

    if (m_game_window) {
        assert(m_game_window == desc->OutputWindow);
    } else {
        m_game_window = desc->OutputWindow;
    }

    RECT client_rect;
    GetClientRect(m_game_window, &client_rect);

    const MtSize viewport_size = { desc->BufferDesc.Width, desc->BufferDesc.Height };
    const MtSize window_size = {
        (u32)(client_rect.right - client_rect.left),
        (u32)(client_rect.bottom - client_rect.top)
    };

    const auto& config = preloader::LoaderConfig::get();
    const auto context = m_core_initialize_imgui(viewport_size, window_size, d3d12, config.get_gui_config());
    igSetCurrentContext(context);

    imgui_load_fonts();

    if (!ImGui_ImplWin32_Init(m_game_window)) {
        dlog::fatal_error("Failed to initialize ImGui Win32");
    }

    ImGui_ImplWin32_EnableDpiAwareness();

    if (GetWindowLongPtr(m_game_window, GWLP_WNDPROC) != (LONG_PTR)my_window_proc) {
        m_game_window_proc = (WNDPROC)SetWindowLongPtr(m_game_window, GWLP_WNDPROC, (LONG_PTR)my_window_proc);
    }
}

// DXGI exposes methods to set a swap-chain color space, but not to query the
// active one. MHW uses this back-buffer format for its HDR output path.
static ImGui_ImplDXGI_ColorSpace infer_imgui_color_space(DXGI_FORMAT back_buffer_format) {
    switch (back_buffer_format) {
    case DXGI_FORMAT_R10G10B10A2_UNORM:
        dlog::debug("Using HDR10 color management for ImGui");
        return ImGui_ImplDXGI_ColorSpace_HDR10;
    case DXGI_FORMAT_B8G8R8A8_UNORM:
    default:
        dlog::debug("Using SDR color management for ImGui");
        return ImGui_ImplDXGI_ColorSpace_SDR;
    }
}

void D3DModule::d3d12_create_depth_view() {
    uintptr_t in_game_depth = *(uintptr_t*)(get_cdraw() + 0x4F8);
    in_game_depth = *(uintptr_t*)(in_game_depth + 0x58);
    in_game_depth = *(uintptr_t*)(in_game_depth + 0xF0);
    m_d3d12_depth_stencil_texture = *(ID3D12Resource**)(in_game_depth + 0x20);

    D3D12_DEPTH_STENCIL_VIEW_DESC depth_desc{};
    depth_desc.Format = DXGI_FORMAT_D32_FLOAT;
    depth_desc.ViewDimension = D3D12_DSV_DIMENSION_TEXTURE2D;
    depth_desc.Flags = D3D12_DSV_FLAG_READ_ONLY_DEPTH;
    depth_desc.Texture2D.MipSlice = 0;

    m_d3d12_device->CreateDepthStencilView(
        m_d3d12_depth_stencil_texture.Get(),
        &depth_desc,
        m_d3d12_depth_stencil_view
    );
}

void D3DModule::d3d12_initialize_imgui(IDXGISwapChain* swap_chain) {
    DXGI_SWAP_CHAIN_DESC desc;
    common_initialize_imgui(swap_chain, &desc, true);

    m_d3d12_buffer_count = desc.BufferCount;
    m_d3d12_frame_contexts.resize(desc.BufferCount, FrameContext{});

    ComPtr<ID3D12CommandAllocator> command_allocator;
    HandleResult(m_d3d12_device->CreateCommandAllocator(
        D3D12_COMMAND_LIST_TYPE_DIRECT,
        IID_PPV_ARGS(command_allocator.GetAddressOf())
    ));

    for (auto i = 0u; i < desc.BufferCount; ++i) {
        m_d3d12_frame_contexts[i].CommandAllocator = command_allocator;
    }

    HandleResult(m_d3d12_device->CreateCommandList(
        0,
        D3D12_COMMAND_LIST_TYPE_DIRECT,
        command_allocator.Get(),
        nullptr,
        IID_PPV_ARGS(m_d3d12_command_list.GetAddressOf())
    ));

    // d3d12_present_hook_core() expects the command list to be closed.
    HandleResult(m_d3d12_command_list->Close());

    const D3D12_DESCRIPTOR_HEAP_DESC back_buffer_heap_desc = {
        .Type = D3D12_DESCRIPTOR_HEAP_TYPE_RTV,
        .NumDescriptors = desc.BufferCount,
        .Flags = D3D12_DESCRIPTOR_HEAP_FLAG_NONE,
        .NodeMask = 1
    };

    HandleResult(m_d3d12_device->CreateDescriptorHeap(
        &back_buffer_heap_desc,
        IID_PPV_ARGS(m_d3d12_back_buffer_heap.GetAddressOf())
    ));

    const UINT rtv_descriptor_size = m_d3d12_device->GetDescriptorHandleIncrementSize(D3D12_DESCRIPTOR_HEAP_TYPE_RTV);
    D3D12_CPU_DESCRIPTOR_HANDLE rtv_handle = m_d3d12_back_buffer_heap->GetCPUDescriptorHandleForHeapStart();

    DXGI_FORMAT back_buffer_format = DXGI_FORMAT_UNKNOWN;

    for (auto i = 0u; i < desc.BufferCount; ++i) {
        ComPtr<ID3D12Resource> back_buffer;
        HandleResult(swap_chain->GetBuffer(
            i,
            IID_PPV_ARGS(back_buffer.GetAddressOf())
        ));

        const auto buffer_desc = back_buffer->GetDesc();
        if (i == 0) {
            back_buffer_format = buffer_desc.Format;
        }

        dlog::debug(
            "Creating RTV for back buffer {}, with size {}x{} and format {}",
            i,
            buffer_desc.Width,
            buffer_desc.Height,
            static_cast<u32>(buffer_desc.Format)
        );

        m_d3d12_device->CreateRenderTargetView(back_buffer.Get(), nullptr, rtv_handle);
        m_d3d12_frame_contexts[i].RenderTargetDescriptor = rtv_handle;
        m_d3d12_frame_contexts[i].RenderTarget = back_buffer;

        rtv_handle.ptr += rtv_descriptor_size;
    }

    if (!m_d3d12_srv_heap) {
        const D3D12_DESCRIPTOR_HEAP_DESC srv_heap_desc = {
            .Type = D3D12_DESCRIPTOR_HEAP_TYPE_CBV_SRV_UAV,
            .NumDescriptors = D3D12_DESCRIPTOR_HEAP_SIZE,
            .Flags = D3D12_DESCRIPTOR_HEAP_FLAG_SHADER_VISIBLE,
            .NodeMask = 0
        };

        HandleResult(m_d3d12_device->CreateDescriptorHeap(
            &srv_heap_desc,
            IID_PPV_ARGS(m_d3d12_srv_heap.GetAddressOf())
        ));
    }

    if (!m_d3d12_dsv_heap) {
        const D3D12_DESCRIPTOR_HEAP_DESC dsv_heap_desc = {
            .Type = D3D12_DESCRIPTOR_HEAP_TYPE_DSV,
            .NumDescriptors = 1,
            .Flags = D3D12_DESCRIPTOR_HEAP_FLAG_NONE,
            .NodeMask = 0
        };

        HandleResult(m_d3d12_device->CreateDescriptorHeap(
            &dsv_heap_desc,
            IID_PPV_ARGS(m_d3d12_dsv_heap.GetAddressOf())
        ));

        m_d3d12_depth_stencil_view = m_d3d12_dsv_heap->GetCPUDescriptorHandleForHeapStart();
    }

    d3d12_create_depth_view();

    if (!ImGui_ImplDX12_Init(
        m_d3d12_device,
        desc.BufferCount,
        back_buffer_format,
        m_d3d12_srv_heap.Get(),
        m_d3d12_srv_heap->GetCPUDescriptorHandleForHeapStart(),
        m_d3d12_srv_heap->GetGPUDescriptorHandleForHeapStart(),
        infer_imgui_color_space(back_buffer_format)
    )) {
        dlog::fatal_error("Failed to initialize ImGui D3D12");
    }

    if (!ImGui_ImplDX12_CreateDeviceObjects()) {
        dlog::fatal_error("Failed to create ImGui D3D12 device objects");
    }

    m_is_initialized = true;

    dlog::debug("Initialized D3D12");
}

void D3DModule::d3d11_create_depth_view() {
    uintptr_t in_game_depth = *(uintptr_t*)(get_cdraw() + 0x4F8);
    in_game_depth = *(uintptr_t*)(in_game_depth + 0x58);
    in_game_depth = *(uintptr_t*)(in_game_depth + 0xF0);
    m_d3d11_depth_stencil_texture = *(ID3D11Texture2D**)(in_game_depth + 0x18);

    D3D11_DEPTH_STENCIL_VIEW_DESC depth_stencil_view_desc{};
    depth_stencil_view_desc.Format = DXGI_FORMAT_D32_FLOAT;
    depth_stencil_view_desc.ViewDimension = D3D11_DSV_DIMENSION_TEXTURE2D;
    depth_stencil_view_desc.Flags = D3D11_DSV_READ_ONLY_DEPTH;
    depth_stencil_view_desc.Texture2D.MipSlice = 0;

    HandleResult(m_d3d11_device->CreateDepthStencilView(
        m_d3d11_depth_stencil_texture.Get(),
        &depth_stencil_view_desc,
        m_d3d11_depth_stencil_view.GetAddressOf()
    ));
}

void D3DModule::d3d11_initialize_imgui(IDXGISwapChain* swap_chain) {
    m_d3d11_device->GetImmediateContext(m_d3d11_device_context.GetAddressOf());

    DXGI_SWAP_CHAIN_DESC desc;
    common_initialize_imgui(swap_chain, &desc, false);

    ComPtr<ID3D11Texture2D> back_buffer;
    HandleResult(swap_chain->GetBuffer(
        0,
        IID_PPV_ARGS(back_buffer.GetAddressOf())
    ));

    D3D11_TEXTURE2D_DESC back_buffer_desc;
    back_buffer->GetDesc(&back_buffer_desc);

    d3d11_create_depth_view();

    if (!ImGui_ImplDX11_Init(
        m_d3d11_device,
        m_d3d11_device_context.Get(),
        infer_imgui_color_space(back_buffer_desc.Format)
    )) {
        dlog::fatal_error("Failed to initialize ImGui D3D11");
    }

    m_is_initialized = true;

    dlog::debug("Initialized D3D11");
}

void D3DModule::d3d12_deinitialize_imgui() {
    dlog::debug("Uninitializing D3D12 ImGui");

    ImGui_ImplDX12_Shutdown();
    m_d3d12_fence = nullptr;
    m_d3d12_fence_value = 0;
    m_d3d12_buffer_count = 0;
    m_d3d12_frame_contexts.clear();
    m_d3d12_command_list = nullptr;
    m_d3d12_back_buffer_heap = nullptr;
    m_d3d12_depth_stencil_texture = nullptr;

    ImGui_ImplWin32_Shutdown();
}

void D3DModule::d3d11_deinitialize_imgui() {
    dlog::debug("Uninitializing D3D11 ImGui");

    ImGui_ImplDX11_Shutdown();
    m_d3d11_device_context = nullptr;

    ImGui_ImplWin32_Shutdown();
}

TextureHandle D3DModule::load_texture(const char* path, u32* out_width, u32* out_height) {
    const auto& self = NativePluginFramework::get_module<D3DModule>();
    if (!self->m_texture_manager) {
        dlog::error("Cannot load texture before first D3D present");
        return nullptr;
    }

    return self->m_texture_manager->load_texture(path, out_width, out_height);
}

void D3DModule::unload_texture(TextureHandle handle) {
    const auto& self = NativePluginFramework::get_module<D3DModule>();
    if (!self->m_texture_manager) {
        return;
    }

    self->m_texture_manager->unload_texture(handle);
}

TextureHandle D3DModule::register_texture(void* texture, void* srv) {
    if (!NativePluginFramework::on_main_thread()) {
        dlog::error("Cannot register texture from a thread other than the main thread");
        return nullptr;
    }

    const auto& self = NativePluginFramework::get_module<D3DModule>();
    if (!self->m_texture_manager) {
        dlog::error("Cannot register texture before first D3D present");
        return nullptr;
    }

    return self->m_texture_manager->register_texture(texture, srv);
}

bool D3DModule::is_d3d12() {
    return m_is_d3d12;
}

HRESULT D3DModule::d3d12_present_hook(IDXGISwapChain* swap_chain, UINT sync_interval, UINT flags) {
    const auto self = NativePluginFramework::get_module<D3DModule>();
    const auto prm = NativePluginFramework::get_module<PrimitiveRenderingModule>();
    const auto& config = preloader::LoaderConfig::get();

    bool hook_present = swap_chain == self->m_swap_chain && !self->m_is_inside_present && self->get_cdraw();
    if (hook_present) {
        self->m_is_inside_present = true;

        if (!self->m_is_initialized) {
            self->d3d12_initialize_imgui(swap_chain);

            if (!self->m_texture_manager) {
                self->m_texture_manager = std::make_unique<TextureManager>(
                    self->m_d3d12_device,
                    self->m_d3d12_command_queue,
                    self->m_d3d12_srv_heap,
                    self->m_render_singleton
                );
            }

            if (config.get_primitive_rendering_enabled()) {
                prm->late_init(self.get(), swap_chain);
            }
        }

        if (self->m_d3d12_command_queue) {
            self->d3d12_present_hook_core(swap_chain, prm);
        }
    }

    HRESULT result = self->m_d3d_present_hook.call<HRESULT>(swap_chain, sync_interval, flags);
    if (hook_present) {
        self->m_is_inside_present = false;
    }

    return result;
}

void D3DModule::d3d12_present_hook_core(IDXGISwapChain* swap_chain, const std::shared_ptr<PrimitiveRenderingModule>& prm) {
    const auto swap_chain3 = (IDXGISwapChain3*)swap_chain;
    const auto& config = preloader::LoaderConfig::get();

    // Start new frame
    dispatch_viewport_window_messages();
    ImGui_ImplDX12_NewFrame();
    ImGui_ImplWin32_NewFrame();

    const FrameContext& frame_ctx = m_d3d12_frame_contexts[swap_chain3->GetCurrentBackBufferIndex()];
    HandleResult(frame_ctx.CommandAllocator->Reset());

    HandleResult(m_d3d12_command_list->Reset(frame_ctx.CommandAllocator.Get(), nullptr));

    D3D12_RESOURCE_BARRIER barriers[2];

    barriers[0] = D3D12_RESOURCE_BARRIER{
        .Type = D3D12_RESOURCE_BARRIER_TYPE_TRANSITION,
        .Flags = D3D12_RESOURCE_BARRIER_FLAG_NONE,
        .Transition = {
            .pResource = frame_ctx.RenderTarget.Get(),
            .Subresource = D3D12_RESOURCE_BARRIER_ALL_SUBRESOURCES,
            .StateBefore = D3D12_RESOURCE_STATE_PRESENT,
            .StateAfter = D3D12_RESOURCE_STATE_RENDER_TARGET
        }
    };

    barriers[1] = D3D12_RESOURCE_BARRIER{
        .Type = D3D12_RESOURCE_BARRIER_TYPE_TRANSITION,
        .Flags = D3D12_RESOURCE_BARRIER_FLAG_NONE,
        .Transition = {
            .pResource = m_d3d12_depth_stencil_texture.Get(),
            .Subresource = D3D12_RESOURCE_BARRIER_ALL_SUBRESOURCES,
            .StateBefore = D3D12_RESOURCE_STATE_COPY_SOURCE,
            .StateAfter = D3D12_RESOURCE_STATE_DEPTH_READ
        }
    };

    m_d3d12_command_list->ResourceBarrier(2, barriers);

    m_d3d12_command_list->OMSetRenderTargets(1, &frame_ctx.RenderTargetDescriptor, false, &m_d3d12_depth_stencil_view);

    if (config.get_primitive_rendering_enabled()) {
        m_core_render();
        prm->render_primitives_for_d3d12(swap_chain3, m_d3d12_command_queue, m_d3d12_command_list.Get());
    }

    m_d3d12_command_list->SetDescriptorHeaps(1, m_d3d12_srv_heap.GetAddressOf());

    ImDrawData* draw_data = m_core_imgui_render();
    ImGui_ImplDX12_RenderDrawData(draw_data, m_d3d12_command_list.Get());

    barriers[0].Transition.StateBefore = D3D12_RESOURCE_STATE_RENDER_TARGET;
    barriers[0].Transition.StateAfter = D3D12_RESOURCE_STATE_PRESENT;

    barriers[1].Transition.StateBefore = D3D12_RESOURCE_STATE_DEPTH_READ;
    barriers[1].Transition.StateAfter = D3D12_RESOURCE_STATE_COPY_SOURCE;

    m_d3d12_command_list->ResourceBarrier(2, barriers);

    HandleResult(m_d3d12_command_list->Close());

    m_d3d12_command_queue->ExecuteCommandLists(1, CommandListCast(m_d3d12_command_list.GetAddressOf()));

    if (igGetIO()->ConfigFlags & ImGuiConfigFlags_ViewportsEnable) {
        igUpdatePlatformWindows();
        igRenderPlatformWindowsDefault(nullptr, m_d3d12_command_list.Get());
    }
}

UINT64 D3DModule::d3d12_signal_hook(ID3D12CommandQueue* command_queue, ID3D12Fence* fence, UINT64 value) {
    const auto self = NativePluginFramework::get_module<D3DModule>();

    if (self->m_d3d12_command_queue == command_queue) {
        self->m_d3d12_fence = fence;
        self->m_d3d12_fence_value = value;
    }

    return self->m_d3d_signal_hook.call<UINT64>(command_queue, fence, value);
}

bool D3DModule::maybe_prepare_replacement_shader(ShaderReplacement& re, const char* target, D3D12_SHADER_BYTECODE* out, ID3DBlob** blob) {
    if (!re.Source) return false;
    switch (re.Type) {
    case ShaderSourceType::HLSL: {
        HRESULT hr = D3DCompile(
            re.Source,
            re.Length,
            nullptr,
            nullptr,
            nullptr,
            "main",
            target,
            0,
            0,
            blob,
            nullptr
        );
        if (FAILED(hr)) {
            dlog::error("Failed to compile replacement shader");
            return false;
        }
        *out = CD3DX12_SHADER_BYTECODE(*blob);
        break;
    }
    case ShaderSourceType::Binary:
        *out = CD3DX12_SHADER_BYTECODE(re.Source, re.Length);
        break;
    }
    return true;
}

HRESULT D3DModule::d3d12_create_graphics_pipeline_state_hook(ID3D12Device* device, const D3D12_GRAPHICS_PIPELINE_STATE_DESC* desc, REFIID riid, void** pipeline_state) {
    const auto self = NativePluginFramework::get_module<D3DModule>();

    ShaderInfo vs_info;
    ComPtr<ID3DBlob> vs_blob;
    if (get_shader_info(vs_info, (uint32_t*)desc->VS.pShaderBytecode)) {
        self->m_core_create_shader(&vs_info);
        maybe_prepare_replacement_shader(vs_info.Replacement, "vs_5_0", &((D3D12_GRAPHICS_PIPELINE_STATE_DESC*)desc)->VS, vs_blob.GetAddressOf());
    }

    ShaderInfo ps_info;
    ComPtr<ID3DBlob> ps_blob;
    if (get_shader_info(ps_info, (uint32_t*)desc->PS.pShaderBytecode)) {
        self->m_core_create_shader(&ps_info);
        maybe_prepare_replacement_shader(ps_info.Replacement, "ps_5_0", &((D3D12_GRAPHICS_PIPELINE_STATE_DESC*)desc)->PS, ps_blob.GetAddressOf());
    }

    return self->m_d3d_create_graphics_pipeline_hook.call<HRESULT>(device, desc, riid, pipeline_state);
}

HRESULT D3DModule::d3d12_create_compute_pipeline_state_hook(ID3D12Device* device, const D3D12_COMPUTE_PIPELINE_STATE_DESC* desc, REFIID riid, void** pipeline_state) {
    const auto self = NativePluginFramework::get_module<D3DModule>();

    ShaderInfo cs_info;
    ComPtr<ID3DBlob> cs_blob;
    if (get_shader_info(cs_info, (uint32_t*)desc->CS.pShaderBytecode)) {
        self->m_core_create_shader(&cs_info);
        maybe_prepare_replacement_shader(cs_info.Replacement, "cs_5_0", &((D3D12_COMPUTE_PIPELINE_STATE_DESC*)desc)->CS, cs_blob.GetAddressOf());
    }

    return self->m_d3d_create_compute_pipeline_hook.call<HRESULT>(device, desc, riid, pipeline_state);
}

HRESULT D3DModule::d3d11_present_hook(IDXGISwapChain* swap_chain, UINT sync_interval, UINT flags) {
    const auto self = NativePluginFramework::get_module<D3DModule>();
    const auto prm = NativePluginFramework::get_module<PrimitiveRenderingModule>();
    const auto& config = preloader::LoaderConfig::get();

    bool hook_present = swap_chain == self->m_swap_chain && !self->m_is_inside_present && self->get_cdraw();
    if (hook_present) {
        self->m_is_inside_present = true;

        if (!self->m_is_initialized) {
            self->d3d11_initialize_imgui(swap_chain);

            if (!self->m_texture_manager) {
                self->m_texture_manager = std::make_unique<TextureManager>(
                    self->m_d3d11_device,
                    self->m_d3d11_device_context
                );
            } else {
                self->m_texture_manager->update_context(self->m_d3d11_device_context);
            }

            if (config.get_primitive_rendering_enabled()) {
                prm->late_init(self.get(), swap_chain);
            }
        }

        self->d3d11_present_hook_core(swap_chain, prm);
    }

    HRESULT result = self->m_d3d_present_hook.call<HRESULT>(swap_chain, sync_interval, flags);
    if (hook_present) {
        self->m_is_inside_present = false;
    }

    return result;
}

void D3DModule::d3d11_present_hook_core(IDXGISwapChain* swap_chain, const std::shared_ptr<PrimitiveRenderingModule>& prm) {
    const auto& config = preloader::LoaderConfig::get();

    dispatch_viewport_window_messages();
    ImGui_ImplDX11_NewFrame();
    ImGui_ImplWin32_NewFrame();

    ComPtr<ID3D11RenderTargetView> rtv;
    m_d3d11_device_context->OMGetRenderTargets(1, rtv.GetAddressOf(), nullptr);
    m_d3d11_device_context->OMSetRenderTargets(1, rtv.GetAddressOf(), m_d3d11_depth_stencil_view.Get());

    if (config.get_primitive_rendering_enabled()) {
        m_core_render();
        prm->render_primitives_for_d3d11(m_d3d11_device_context.Get());
    }

    ImDrawData* draw_data = m_core_imgui_render();
    ImGui_ImplDX11_RenderDrawData(draw_data);

    if (igGetIO()->ConfigFlags & ImGuiConfigFlags_ViewportsEnable) {
        igUpdatePlatformWindows();
        igRenderPlatformWindowsDefault(nullptr, nullptr);
    }
}

HRESULT D3DModule::d3d11_create_vertex_shader_hook(ID3D11Device* device, const void* shader_bytecode, SIZE_T bytecode_length, ID3D11ClassLinkage* class_linkage, ID3D11VertexShader** vertex_shader) {
    const auto self = NativePluginFramework::get_module<D3DModule>();

    ShaderInfo info;
    get_shader_info(info, (uint32_t*)shader_bytecode);
    self->m_core_create_shader(&info);

    ComPtr<ID3DBlob> blob;
    CD3DX12_SHADER_BYTECODE sbc;
    if (maybe_prepare_replacement_shader(info.Replacement, "vs_5_0", &sbc, blob.GetAddressOf())) {
        shader_bytecode = sbc.pShaderBytecode;
        bytecode_length = sbc.BytecodeLength;
    }

    return self->m_d3d_create_vertex_shader_hook.call<HRESULT>(device, shader_bytecode, bytecode_length, class_linkage, vertex_shader);
}

HRESULT D3DModule::d3d11_create_pixel_shader_hook(ID3D11Device* device, const void* shader_bytecode, SIZE_T bytecode_length, ID3D11ClassLinkage* class_linkage, ID3D11PixelShader** pixel_shader) {
    const auto self = NativePluginFramework::get_module<D3DModule>();

    ShaderInfo info;
    get_shader_info(info, (uint32_t*)shader_bytecode);
    self->m_core_create_shader(&info);

    ComPtr<ID3DBlob> blob;
    CD3DX12_SHADER_BYTECODE sbc;
    if (maybe_prepare_replacement_shader(info.Replacement, "ps_5_0", &sbc, blob.GetAddressOf())) {
        shader_bytecode = sbc.pShaderBytecode;
        bytecode_length = sbc.BytecodeLength;
    }

    return self->m_d3d_create_pixel_shader_hook.call<HRESULT>(device, shader_bytecode, bytecode_length, class_linkage, pixel_shader);
}

HRESULT D3DModule::d3d11_create_compute_shader_hook(ID3D11Device* device, const void* shader_bytecode, SIZE_T bytecode_length, ID3D11ClassLinkage* class_linkage, ID3D11ComputeShader** compute_shader) {
    const auto self = NativePluginFramework::get_module<D3DModule>();

    ShaderInfo info;
    get_shader_info(info, (uint32_t*)shader_bytecode);
    self->m_core_create_shader(&info);

    ComPtr<ID3DBlob> blob;
    CD3DX12_SHADER_BYTECODE sbc;
    if (maybe_prepare_replacement_shader(info.Replacement, "cs_5_0", &sbc, blob.GetAddressOf())) {
        shader_bytecode = sbc.pShaderBytecode;
        bytecode_length = sbc.BytecodeLength;
    }

    return self->m_d3d_create_compute_shader_hook.call<HRESULT>(device, shader_bytecode, bytecode_length, class_linkage, compute_shader);
}

HRESULT D3DModule::d3d_resize_buffers_hook(IDXGISwapChain* swap_chain, UINT buffer_count, UINT w, UINT h, DXGI_FORMAT format, UINT flags) {
    const auto self = NativePluginFramework::get_module<D3DModule>();
    const auto prm = NativePluginFramework::get_module<PrimitiveRenderingModule>();

    if (swap_chain != self->m_swap_chain) {
        return self->m_d3d_resize_buffers_hook.call<HRESULT>(swap_chain, buffer_count, w, h, format, flags);
    }

    dlog::debug("ResizeBuffers called, resetting...");

    if (self->m_is_initialized) {
        self->m_is_initialized = false;
        if (self->m_is_d3d12) {
            self->d3d12_deinitialize_imgui();
        } else {
            self->d3d11_deinitialize_imgui();
        }
    }

    prm->shutdown();

    return self->m_d3d_resize_buffers_hook.call<HRESULT>(swap_chain, buffer_count, w, h, format, flags);
}

extern IMGUI_IMPL_API LRESULT ImGui_ImplWin32_WndProcHandler(HWND hWnd, UINT msg, WPARAM wParam, LPARAM lParam);

LRESULT D3DModule::my_window_proc(HWND hwnd, UINT msg, WPARAM wparam, LPARAM lparam) {
    const auto self = NativePluginFramework::get_module<D3DModule>();
    if (self->m_is_initialized) {
        ImGui_ImplWin32_WndProcHandler(hwnd, msg, wparam, lparam);
    }
    return CallWindowProc(self->m_game_window_proc, hwnd, msg, wparam, lparam);
}
