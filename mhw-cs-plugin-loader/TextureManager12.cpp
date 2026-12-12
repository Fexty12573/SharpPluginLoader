#include "TextureManager.h"
#include "HResultHandler.h"
#include "NativePluginFramework.h"
#include "D3DModule.h"

#include <filesystem>

#include <d3dx12.h>
#include <directxtk12/ResourceUploadBatch.h>
#include <directxtk12/DDSTextureLoader.h>
#include <directxtk12/WICTextureLoader.h>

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

static void wait_on_fence_value(ID3D12Fence* fence, u64 v) {
    HANDLE event = CreateEvent(nullptr, FALSE, FALSE, nullptr);
    HandleResult(fence->SetEventOnCompletion(v, event));
    WaitForSingleObject(event, INFINITE);
    CloseHandle(event);
}

void TextureManager::flush_pending_copies() const {
    uintptr_t renderer = *(uintptr_t*)(m_render_singelton + 0x78);
    ID3D12GraphicsCommandList* copy_command_list = *(ID3D12GraphicsCommandList**)(renderer + 0x1148);
    ID3D12CommandQueue* copy_command_queue = *(ID3D12CommandQueue**)(renderer + 0x1128);
    ID3D12Fence* copy_fence = *(ID3D12Fence**)(renderer + 0x1158);

    CRITICAL_SECTION cs = *(CRITICAL_SECTION*)(renderer + 0x11A8);
    EnterCriticalSection(&cs);
    // copy_command_list is Reset() at the top of record_pending_copies().
    u64 v = record_pending_copies(renderer, false);
    LeaveCriticalSection(&cs);

    if (v) {
        HandleResult(copy_command_list->Close());

        copy_command_queue->ExecuteCommandLists(1, CommandListCast(&copy_command_list));
        HandleResult(copy_command_queue->Signal(copy_fence, v));

        HandleResult(m_command_queue12->Wait(copy_fence, v));
        wait_on_fence_value(copy_fence, v);
    }
}

TextureManager::ComPtr<ID3D12Resource> TextureManager::copy_texture12(const ComPtr<ID3D12Resource>& src, const D3D12_RESOURCE_DESC& desc) const {
    flush_pending_copies();

    const auto d3dmodule = NativePluginFramework::get_module<D3DModule>();
    D3D12_RESOURCE_STATES src_state = d3dmodule->get_resource_state(src.Get());
    if (src_state == (D3D12_RESOURCE_STATES)-1) {
        return nullptr;
    }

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

    ComPtr<ID3D12Fence> fence = nullptr;
    HandleResult(m_device12->CreateFence(0, D3D12_FENCE_FLAG_NONE, IID_PPV_ARGS(fence.GetAddressOf())));

    ComPtr<ID3D12CommandAllocator> command_allocator = nullptr;
    HandleResult(m_device12->CreateCommandAllocator(
        D3D12_COMMAND_LIST_TYPE_DIRECT,
        IID_PPV_ARGS(command_allocator.GetAddressOf())
    ));

    ComPtr<ID3D12GraphicsCommandList> command_list = nullptr;
    HandleResult(m_device12->CreateCommandList(
        0,
        D3D12_COMMAND_LIST_TYPE_DIRECT,
        command_allocator.Get(),
        nullptr,
        IID_PPV_ARGS(command_list.GetAddressOf())
    ));

    D3D12_RESOURCE_BARRIER barriers[2];

    barriers[0] = D3D12_RESOURCE_BARRIER{
        .Type = D3D12_RESOURCE_BARRIER_TYPE_TRANSITION,
        .Flags = D3D12_RESOURCE_BARRIER_FLAG_NONE,
        .Transition = {
            .pResource = src.Get(),
            .Subresource = D3D12_RESOURCE_BARRIER_ALL_SUBRESOURCES,
            .StateBefore = src_state,
            .StateAfter = D3D12_RESOURCE_STATE_COPY_SOURCE
        }
    };

    command_list->ResourceBarrier(1, barriers);

    command_list->CopyResource(texture.Get(), src.Get());

    barriers[0].Transition.StateBefore = D3D12_RESOURCE_STATE_COPY_SOURCE;
    barriers[0].Transition.StateAfter = src_state;

    barriers[1] = D3D12_RESOURCE_BARRIER{
        .Type = D3D12_RESOURCE_BARRIER_TYPE_TRANSITION,
        .Flags = D3D12_RESOURCE_BARRIER_FLAG_NONE,
        .Transition = {
            .pResource = texture.Get(),
            .Subresource = D3D12_RESOURCE_BARRIER_ALL_SUBRESOURCES,
            .StateBefore = D3D12_RESOURCE_STATE_COPY_DEST,
            .StateAfter = D3D12_RESOURCE_STATE_PIXEL_SHADER_RESOURCE
        }
    };

    command_list->ResourceBarrier(2, barriers);

    HandleResult(command_list->Close());

    m_command_queue12->ExecuteCommandLists(1, CommandListCast(command_list.GetAddressOf()));
    HandleResult(m_command_queue12->Signal(fence.Get(), 1));

    wait_on_fence_value(fence.Get(), 1);

    return texture;
}

void TextureManager::get_texture_dimensions(const ComPtr<ID3D12Resource>& texture, u32* width, u32* height) {
    const D3D12_RESOURCE_DESC desc = texture->GetDesc();
    *width = (u32)desc.Width;
    *height = desc.Height;
}
