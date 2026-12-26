#include "TextureManager.h"
#include "HResultHandler.h"
#include "NativePluginFramework.h"

#include <filesystem>

#include <d3dx12.h>
#include <directxtk12/ResourceUploadBatch.h>
#include <directxtk12/DDSTextureLoader.h>
#include <directxtk12/WICTextureLoader.h>

TextureManager::TextureManager(ID3D12Device* device, ID3D12CommandQueue* cmd_queue, const ComPtr<ID3D12DescriptorHeap>& heap, uintptr_t render_singleton)
    : m_is_d3d12(true), m_device12(device), m_command_queue12(cmd_queue)
    , m_descriptor_heap12(std::make_unique<DirectX::DescriptorHeap>(heap.Get()))
    , m_render_singleton(render_singleton) {
    D3D12_FEATURE_DATA_D3D12_OPTIONS3 options3{};
    if (SUCCEEDED(m_device12->CheckFeatureSupport(D3D12_FEATURE_D3D12_OPTIONS3, &options3, sizeof(options3)))) {
        m_supports_type_cast = options3.CastingFullyTypedFormatSupported;
    }

    HandleResult(m_device12->CreateCommandAllocator(
        D3D12_COMMAND_LIST_TYPE_DIRECT,
        IID_PPV_ARGS(m_command_allocator12.GetAddressOf())
    ));

    HandleResult(m_device12->CreateCommandList(
        0,
        D3D12_COMMAND_LIST_TYPE_DIRECT,
        m_command_allocator12.Get(),
        nullptr,
        IID_PPV_ARGS(m_command_list12.GetAddressOf())
    ));

    HandleResult(m_command_list12->Close());

    HandleResult(m_device12->CreateFence(0, D3D12_FENCE_FLAG_NONE, IID_PPV_ARGS(m_fence12.GetAddressOf())));

    m_record_pending_copies = (UINT64(*)(uintptr_t, bool))NativePluginFramework::get_repository_address("D3DRender12:RecordPendingCopies");
}

TextureManager::ComPtr<ID3D12Resource> TextureManager::load_texture12(std::string_view path, u32* width, u32* height) const {
    namespace fs = std::filesystem;

    const auto file = fs::path(path);
    if (!fs::exists(file)) {
        dlog::error("Failed to load texture: {} does not exist", path);
        return nullptr;
    }

    const auto ext = file.extension().string();
    if (ext == ".dds") {
        ComPtr<ID3D12Resource> texture;
        DirectX::ResourceUploadBatch resource_upload(m_device12);
        resource_upload.Begin();

        HandleResult(DirectX::CreateDDSTextureFromFileEx(
            m_device12,
            resource_upload,
            file.c_str(),
            0,
            D3D12_RESOURCE_FLAG_NONE,
            DirectX::DDS_LOADER_IGNORE_SRGB,
            texture.GetAddressOf()
        ));

        resource_upload.End(m_command_queue12).wait();

        if (width && height) {
            get_texture_dimensions(texture, width, height);
        }

        return texture;
    }

    if (ext == ".png" || ext == ".jpg" || ext == ".jpeg") {
        ComPtr<ID3D12Resource> texture;
        DirectX::ResourceUploadBatch resource_upload(m_device12);
        resource_upload.Begin();

        HandleResult(DirectX::CreateWICTextureFromFileEx(
            m_device12,
            resource_upload,
            file.c_str(),
            0,
            D3D12_RESOURCE_FLAG_NONE,
            DirectX::WIC_LOADER_IGNORE_SRGB,
            texture.GetAddressOf()
        ));

        resource_upload.End(m_command_queue12).wait();

        if (width && height) {
            get_texture_dimensions(texture, width, height);
        }

        return texture;
    }

    dlog::error("Failed to load texture: unsupported format {}", ext);
    return nullptr;
}

static void wait_for_fence_value(ID3D12Fence* fence, UINT64 v) {
    HANDLE event = CreateEvent(nullptr, FALSE, FALSE, nullptr);
    HandleResult(fence->SetEventOnCompletion(v, event));
    WaitForSingleObject(event, INFINITE);
    CloseHandle(event);
}

void TextureManager::flush_pending_copies() const {
    uintptr_t renderer = *(uintptr_t*)(m_render_singleton + 0x78);
    ID3D12GraphicsCommandList* copy_command_list = *(ID3D12GraphicsCommandList**)(renderer + 0x1148);
    ID3D12CommandQueue* copy_command_queue = *(ID3D12CommandQueue**)(renderer + 0x1128);
    ID3D12Fence* copy_fence = *(ID3D12Fence**)(renderer + 0x1158);

    CRITICAL_SECTION* cs = (CRITICAL_SECTION*)(renderer + 0x11A8);
    EnterCriticalSection(cs);
    // If v is non-zero, copy_command_list was Reset() at the top of m_record_pending_copies().
    UINT64 v = m_record_pending_copies(renderer, false);
    LeaveCriticalSection(cs);

    if (v) {
        HandleResult(copy_command_list->Close());

        copy_command_queue->ExecuteCommandLists(1, CommandListCast(&copy_command_list));
        HandleResult(copy_command_queue->Signal(copy_fence, v));

        wait_for_fence_value(copy_fence, v);
    }
}

TextureManager::ComPtr<ID3D12Resource> TextureManager::clone_texture12(const ComPtr<ID3D12Resource>& src, const D3D12_RESOURCE_DESC& desc) {
    flush_pending_copies();

    D3D12_HEAP_PROPERTIES heap_properties = {
        .Type = D3D12_HEAP_TYPE_DEFAULT,
        .CPUPageProperty = D3D12_CPU_PAGE_PROPERTY_UNKNOWN,
        .MemoryPoolPreference = D3D12_MEMORY_POOL_UNKNOWN
    };

    ComPtr<ID3D12Resource> texture;
    HandleResult(m_device12->CreateCommittedResource(
        &heap_properties,
        D3D12_HEAP_FLAG_NONE,
        &desc,
        D3D12_RESOURCE_STATE_COPY_DEST,
        nullptr,
        IID_PPV_ARGS(texture.GetAddressOf())
    ));

    HandleResult(m_command_list12->Reset(m_command_allocator12.Get(), nullptr));

    m_command_list12->CopyResource(texture.Get(), src.Get());

    D3D12_RESOURCE_BARRIER barrier = {
        .Type = D3D12_RESOURCE_BARRIER_TYPE_TRANSITION,
        .Flags = D3D12_RESOURCE_BARRIER_FLAG_NONE,
        .Transition = {
            .pResource = texture.Get(),
            .Subresource = D3D12_RESOURCE_BARRIER_ALL_SUBRESOURCES,
            .StateBefore = D3D12_RESOURCE_STATE_COPY_DEST,
            .StateAfter = D3D12_RESOURCE_STATE_COMMON
        }
    };

    m_command_list12->ResourceBarrier(1, &barrier);

    HandleResult(m_command_list12->Close());

    m_command_queue12->ExecuteCommandLists(1, CommandListCast(m_command_list12.GetAddressOf()));
    HandleResult(m_command_queue12->Signal(m_fence12.Get(), ++m_fence_value));

    wait_for_fence_value(m_fence12.Get(), m_fence_value);

    return texture;
}

void TextureManager::get_texture_dimensions(const ComPtr<ID3D12Resource>& texture, u32* width, u32* height) {
    const D3D12_RESOURCE_DESC desc = texture->GetDesc();
    *width = (u32)desc.Width;
    *height = desc.Height;
}
