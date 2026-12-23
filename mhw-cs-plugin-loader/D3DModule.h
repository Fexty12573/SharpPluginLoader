#pragma once
#include "NativeModule.h"
#include "TextureManager.h"
#include "PrimitiveRenderingModule.h"
#include "LoaderConfig.h"

#include <dxgi.h>
#include <d3d11.h>
#include <d3d12.h>
#include <IconsFontAwesome6.h>
#include <wrl.h>

#include <imgui_impl.h>
#include <safetyhook/safetyhook.hpp>

#include <vector>
#include <format>

class D3DModule final : public NativeModule {
    template<typename T> using ComPtr = Microsoft::WRL::ComPtr<T>;

public:
    void initialize(CoreClr* coreclr) override;
    void shutdown() override;

    D3D12_RESOURCE_STATES get_resource_state(ID3D12Resource* resource) {
        std::lock_guard lock(m_resource_lock);
        auto state = m_resource_state_map.find(resource);
        if (state == m_resource_state_map.end()) {
            return (D3D12_RESOURCE_STATES)-1;
        }
        return state->second;
    }

private:
    void common_initialize(const uintptr_t render_singleton);
    void initialize_for_d3d12(const uintptr_t renderer);
    void initialize_for_d3d11(const uintptr_t renderer);

    void imgui_load_fonts();
    bool common_initialize_imgui(IDXGISwapChain* swap_chain, DXGI_SWAP_CHAIN_DESC* desc, bool d3d12);
    void d3d12_initialize_imgui(IDXGISwapChain* swap_chain);
    void d3d11_initialize_imgui(IDXGISwapChain* swap_chain);

    void initialize_resource_tracking(ID3D12Device* device);

    void d3d12_deinitialize_imgui();
    void d3d11_deinitialize_imgui();

    static TextureHandle register_texture(void* texture, void* srv);
    static TextureHandle load_texture(const char* path, u32* out_width, u32* out_height);
    static void unload_texture(TextureHandle handle);

    static bool is_d3d12();

    static HRESULT d3d12_present_hook(IDXGISwapChain* swap_chain, UINT sync_interval, UINT flags);
    void d3d12_present_hook_core(IDXGISwapChain* swap_chain, const std::shared_ptr<PrimitiveRenderingModule>& prm);
    static UINT64 d3d12_signal_hook(ID3D12CommandQueue* command_queue, ID3D12Fence* fence, UINT64 value);

    static HRESULT d3d12_create_committed_resource_hook(ID3D12Device* device, const D3D12_HEAP_PROPERTIES* heap_properties, D3D12_HEAP_FLAGS heap_flags, const D3D12_RESOURCE_DESC* desc, D3D12_RESOURCE_STATES initial_state, const D3D12_CLEAR_VALUE* optimized_clear_value, REFIID riid, void** resource);
    static HRESULT d3d12_create_placed_resource_hook(ID3D12Device* device, ID3D12Heap* heap, UINT64 heap_offset, const D3D12_RESOURCE_DESC* desc, D3D12_RESOURCE_STATES initial_state, const D3D12_CLEAR_VALUE* optimized_clear_value, REFIID riid, void** resource);
    static HRESULT d3d12_create_reserved_resource_hook(ID3D12Device* device, const D3D12_RESOURCE_DESC* desc, D3D12_RESOURCE_STATES initial_state, const D3D12_CLEAR_VALUE* optimized_clear_value, REFIID riid, void** resource);
    static void d3d12_resource_barrier_hook(ID3D12GraphicsCommandList* command_list, UINT num_barriers, const D3D12_RESOURCE_BARRIER* barriers);
    static ULONG d3d12_resource_release_hook(IUnknown* object);

    static HRESULT d3d12_create_graphics_pipeline_state_hook(ID3D12Device* device, const D3D12_GRAPHICS_PIPELINE_STATE_DESC* desc, REFIID riid, void** pipeline_state);
    static HRESULT d3d12_create_compute_pipeline_state_hook(ID3D12Device* device, const D3D12_COMPUTE_PIPELINE_STATE_DESC* desc, REFIID riid, void** pipeline_state);

    static HRESULT d3d11_present_hook(IDXGISwapChain* swap_chain, UINT sync_interval, UINT flags);
    void d3d11_present_hook_core(IDXGISwapChain* swap_chain, const std::shared_ptr<PrimitiveRenderingModule>& prm) const;

    static HRESULT d3d11_create_vertex_shader_hook(ID3D11Device* device, const void* shader_bytecode, SIZE_T bytecode_length, ID3D11ClassLinkage* class_linkage, ID3D11VertexShader** vertex_shader);
    static HRESULT d3d11_create_pixel_shader_hook(ID3D11Device* device, const void* shader_bytecode, SIZE_T bytecode_length, ID3D11ClassLinkage* class_linkage, ID3D11PixelShader** pixel_shader);
    static HRESULT d3d11_create_compute_shader_hook(ID3D11Device* device, const void* shader_bytecode, SIZE_T bytecode_length, ID3D11ClassLinkage* class_linkage, ID3D11ComputeShader** compute_shader);

    static HRESULT d3d_resize_buffers_hook(IDXGISwapChain* swap_chain, UINT buffer_count, UINT w, UINT h, DXGI_FORMAT format, UINT flags);

    static LRESULT my_window_proc(HWND hwnd, UINT msg, WPARAM wparam, LPARAM lparam);

    struct FrameContext {
        ComPtr<ID3D12CommandAllocator> CommandAllocator = nullptr;
        ComPtr<ID3D12Resource> RenderTarget = nullptr;
        D3D12_CPU_DESCRIPTOR_HANDLE RenderTargetDescriptor = { 0 };
    };

    struct CustomFont {
        const char* Path;
        const char* Name;
        float Size;
        ImFontConfig* Config;
        const ImWchar* GlyphRanges;
        ImFont* Font;
    };

    enum ShaderSourceType {
        HLSL = 0,
        Binary = 1
    };

    struct ShaderReplacement {
        int Type;
        int Length;
        unsigned char* Source = nullptr;
        ~ShaderReplacement() { if (Source) delete[] Source; }
    };

    struct ShaderInfo {
        char DxbcHash[36];
        ShaderReplacement Replacement;
    };

private:
    static inline bool m_is_d3d12 = false;
    bool m_is_initialized = false;
    bool m_is_inside_present = false;
    bool m_fonts_loaded = false;

    safetyhook::MidHook m_create_renderer_hook;

    safetyhook::InlineHook m_d3d_present_hook;
    safetyhook::InlineHook m_d3d_signal_hook;

    safetyhook::InlineHook m_d3d_create_committed_resource_hook;
    safetyhook::InlineHook m_d3d_create_placed_resource_hook;
    safetyhook::InlineHook m_d3d_create_reserved_resource_hook;
    safetyhook::InlineHook m_d3d_resource_barrier_hook;
    safetyhook::InlineHook m_d3d_resource_release_hook;

    safetyhook::InlineHook m_d3d_create_graphics_pipeline_hook;
    safetyhook::InlineHook m_d3d_create_compute_pipeline_hook;
    safetyhook::InlineHook m_d3d_create_vertex_shader_hook;
    safetyhook::InlineHook m_d3d_create_pixel_shader_hook;
    safetyhook::InlineHook m_d3d_create_compute_shader_hook;

    safetyhook::InlineHook m_d3d_resize_buffers_hook;

    std::mutex m_resource_lock;
    std::unordered_map<ID3D12Resource*, D3D12_RESOURCE_STATES> m_resource_state_map;

    std::unique_ptr<TextureManager> m_texture_manager;

    static inline bool get_shader_info(ShaderInfo& info, uint32_t* dxbc) {
        if (!dxbc) return false;
        std::string hash = std::format("{:08x}-{:08x}-{:08x}-{:08x}", dxbc[1], dxbc[2], dxbc[3], dxbc[4]);
        std::memcpy(info.DxbcHash, hash.c_str(), 35);
        info.DxbcHash[35] = '\0';
        return true;
    }

    static void allocate_shader_replacement(ShaderReplacement* re, unsigned char* source, int length) {
        if (re->Source) delete[] re->Source;
        re->Source = new unsigned char[length];
        std::memcpy(re->Source, source, length);
    }

    static bool maybe_prepare_replacement_shader(ShaderReplacement& re, const char* target, D3D12_SHADER_BYTECODE* out, ID3DBlob** blob);

    #pragma region D3D12

    ID3D12Device* m_d3d12_device = nullptr;
    ID3D12CommandQueue* m_d3d12_command_queue = nullptr;
    ID3D12Fence* m_d3d12_fence = nullptr;
    UINT64 m_d3d12_fence_value = 0;

    UINT32 m_d3d12_buffer_count = 0;
    std::vector<FrameContext> m_d3d12_frame_contexts;
    ComPtr<ID3D12GraphicsCommandList> m_d3d12_command_list = nullptr;
    ComPtr<ID3D12DescriptorHeap> m_d3d12_back_buffer_heap = nullptr;
    ComPtr<ID3D12DescriptorHeap> m_d3d12_srv_heap = nullptr;

    static constexpr u32 D3D12_DESCRIPTOR_HEAP_SIZE = TextureManager::DESCRIPTOR_HEAP_SIZE;

    #pragma endregion

    #pragma region D3D11

    ID3D11Device* m_d3d11_device = nullptr;
    ComPtr<ID3D11DeviceContext> m_d3d11_device_context = nullptr;

    #pragma endregion

    uintptr_t m_render_singelton = 0;

    IDXGISwapChain* m_swap_chain = nullptr;

    HWND m_game_window = nullptr;
    WNDPROC m_game_window_proc = nullptr;

    ImGuiContext*(*m_core_initialize_imgui)(MtSize viewport_size, MtSize window_size, bool d3d12, const preloader::LoaderGuiConfig* config) = nullptr;
    void(*m_core_render)() = nullptr;
    ImDrawData*(*m_core_imgui_render)() = nullptr;
    int(*m_core_get_custom_fonts)(CustomFont** out_fonts) = nullptr;
    void(*m_core_resolve_custom_fonts)() = nullptr;
    void(*m_core_create_shader)(ShaderInfo* info) = nullptr;
    void*(*m_get_singleton)(const char* name) = nullptr;

    friend class PrimitiveRenderingModule;

    static constexpr const char* s_game_window_name = "MONSTER HUNTER: WORLD(421652)";

    static constexpr ImWchar s_japanese_glyph_ranges[] = {
        0x0080, 0x00FF, // Latin-1 Supplement
        0x2190, 0x21FF, // Arrows
        0x25A0, 0x25FF, // Geometric Shapes
        0x3000, 0x30FF, // CJK Symbols and Punctuations, Hiragana, Katakana
        0x31F0, 0x31FF, // Katakana Phonetic Extensions
        0x4e00, 0x9FAF, // CJK Ideograms
        0xFF00, 0xFFEF, // Half-width characters
        0,
    };
    static constexpr ImWchar icons_ranges[] = { ICON_MIN_FA, ICON_MAX_FA, 0 };
};
