#pragma once

#include "SharpPluginLoader.h"

#include <vector>
#include <unordered_map>

#include <d3d11.h>
#include <d3d12.h>
#include <memory>
#include <queue>
#include <mutex>
#include <wrl.h>
#include <directxtk12/DescriptorHeap.h>

typedef void* TextureHandle;

class TextureManager {
    template <typename T> using ComPtr = Microsoft::WRL::ComPtr<T>;

    struct TextureEntry {
        std::string Path;
        ComPtr<IUnknown> Source;
        u32 RefCount = 1;
        ComPtr<ID3D11ShaderResourceView> Texture11 = nullptr;
        ComPtr<ID3D12Resource> Texture12 = nullptr;
        u32 DescriptorIndex;
    };

public:
    explicit TextureManager(ID3D11Device* device, const ComPtr<ID3D11DeviceContext>& context);
    explicit TextureManager(ID3D12Device* device, ID3D12CommandQueue* cmd_queue, const ComPtr<ID3D12DescriptorHeap>& heap, uintptr_t render_singleton);

    TextureHandle register_texture(void* texture, void* srv_from_game);
    TextureHandle load_texture(std::string_view path, u32* out_width, u32* out_height);
    void unload_texture(TextureHandle handle);

    // Has to be called once per frame
    void release_textures();

    void update_context(const ComPtr<ID3D11DeviceContext>& context) { m_context11 = context; }

    static constexpr u32 DESCRIPTOR_HEAP_SIZE = 1024;

private:
    ComPtr<ID3D11ShaderResourceView> load_texture11(std::string_view path, u32* width, u32* height) const;
    ComPtr<ID3D12Resource> load_texture12(std::string_view path, u32* width, u32* height) const;

    ComPtr<ID3D11Resource> clone_texture11(const ComPtr<ID3D11Resource>& src, const D3D11_TEXTURE2D_DESC& desc);
    ComPtr<ID3D12Resource> clone_texture12(const ComPtr<ID3D12Resource>& src, const D3D12_RESOURCE_DESC& desc);

    void unregister_texture(TextureHandle handle);

    static void get_texture_dimensions(const ComPtr<ID3D11Resource>& texture, u32* width, u32* height);
    static void get_texture_dimensions(const ComPtr<ID3D12Resource>& texture, u32* width, u32* height);
    static D3D11_RESOURCE_DIMENSION get_resource_dimension(const ComPtr<ID3D11Resource>& texture);
    static D3D11_TEXTURE2D_DESC get_desc_2d(const ComPtr<ID3D11Resource>& texture);

    D3D12_GPU_DESCRIPTOR_HANDLE get_gpu_descriptor_handle(TextureEntry& entry, const D3D12_RESOURCE_DESC& desc);

    void flush_pending_copies() const;

private:
    bool m_is_d3d12;
    bool m_supports_type_cast = false;
    ID3D11Device* m_device11 = nullptr;
    ID3D12Device* m_device12 = nullptr;
    ComPtr<ID3D11DeviceContext> m_context11 = nullptr;
    ID3D12CommandQueue* m_command_queue12 = nullptr;
    std::unique_ptr<DirectX::DescriptorHeap> m_descriptor_heap12;

    std::mutex m_lock;
    std::unordered_map<TextureHandle, TextureEntry> m_textures;
    std::unordered_map<void*, TextureHandle> m_registered_textures;

    // Delay texture releases by a couple frames in case they're still being drawn
    static constexpr u32 RELEASE_DELAY = 8;
    std::queue<std::pair<u64, TextureEntry>> m_released_textures;
    u64 m_frame = 0;

    u32 m_next_descriptor_index = 1; // 0 is reserved for the ImGui font texture
    std::queue<u32> m_free_descriptor_indices;

    ComPtr<ID3D12CommandAllocator> m_command_allocator12 = nullptr;
    ComPtr<ID3D12GraphicsCommandList> m_command_list12 = nullptr;
    ComPtr<ID3D12Fence> m_fence12 = nullptr;
    UINT64 m_fence_value = 0;

    uintptr_t m_render_singleton = 0;

    UINT64 (*m_record_pending_copies)(uintptr_t, bool) = nullptr;
};
