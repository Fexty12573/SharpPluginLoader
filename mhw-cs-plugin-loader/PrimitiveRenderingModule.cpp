#include "PrimitiveRenderingModule.h"

#include <d3dcompiler.h>
#include <strstream>

#include "HResultHandler.h"
#include "D3DModule.h"

#include <d3dx12.h>
#include <dxgi1_4.h>
#include <tiny_obj_loader.h>
#include <dti/sMhCamera.h>

#include "Config.h"
#include "ChunkModule.h"
#include "LoaderConfig.h"
#include "NativePluginFramework.h"

PrimitiveRenderingModule::PrimitiveRenderingModule() = default;

void PrimitiveRenderingModule::initialize(CoreClr* coreclr) {
    struct RenderingOptionPointers {
        float* LineThickness;
        bool* DrawPrimitivesAsLines;
    } rendering_option_pointers = {
        &m_line_thickness,
        &m_draw_primitives_as_lines
    };

    m_retrieve_primitives = coreclr->get_method<std::remove_pointer_t<decltype(m_retrieve_primitives)>>(
        config::SPL_CORE_ASSEMBLY_NAME,
        L"SharpPluginLoader.Core.Rendering.Primitives",
        L"RetrievePrimitives"
    );
    m_release_primitives = coreclr->get_method<std::remove_pointer_t<decltype(m_release_primitives)>>(
        config::SPL_CORE_ASSEMBLY_NAME,
        L"SharpPluginLoader.Core.Rendering.Primitives",
        L"ReleasePrimitives"
    );
    m_get_singleton = coreclr->get_method<void*(const char*)>(
        config::SPL_CORE_ASSEMBLY_NAME,
        L"SharpPluginLoader.Core.SingletonManager",
        L"GetSingletonNative"
    );
    const auto set_rendering_options = coreclr->get_method<void(RenderingOptionPointers*)>(
        config::SPL_CORE_ASSEMBLY_NAME,
        L"SharpPluginLoader.Core.Rendering.Renderer",
        L"SetRenderingOptions"
    );

    set_rendering_options(&rendering_option_pointers);

    coreclr->add_internal_call("SupplyCustomMesh", static_cast<MeshHandle(*)(const CustomMesh*)>(&supply_mesh));
    coreclr->add_internal_call("SupplyCustomMeshFromFile", static_cast<MeshHandle(*)(const char*)>(&supply_mesh));
}

void PrimitiveRenderingModule::shutdown() {
    dlog::debug("[PrimitiveRenderingModule] Shutting down");
}

void PrimitiveRenderingModule::late_init(D3DModule* d3dmodule, IDXGISwapChain* swap_chain) {
    dlog::debug("[PrimitiveRenderingModule] Late init");

    if (D3DModule::is_d3d12()) {
        late_init_d3d12(d3dmodule, swap_chain);
    } else {
        late_init_d3d11(d3dmodule);
    }

    m_camera = (sMhCamera*)m_get_singleton("sMhCamera");
}

void PrimitiveRenderingModule::render_sphere(const MtSphere& sphere, MtVector4 color) {
    throw std::runtime_error("Not implemented");
}

void PrimitiveRenderingModule::render_obb(const MtOBB& obb, MtVector4 color) {
    throw std::runtime_error("Not implemented");
}

void PrimitiveRenderingModule::render_capsule(const MtCapsule& capsule, MtVector4 color) {
    throw std::runtime_error("Not implemented");
}

void PrimitiveRenderingModule::render_line(const MtLineSegment& line, MtVector4 color) {
    throw std::runtime_error("Not implemented");
}

void PrimitiveRenderingModule::render_primitives_for_d3d11(ID3D11DeviceContext* context) {
    using namespace DirectX;

    primitives::Sphere* spheres = nullptr;
    primitives::OBB* cubes = nullptr;
    primitives::Capsule* capsules = nullptr;
    primitives::Line* lines = nullptr;
    MeshDrawCall* draw_calls = nullptr;
    u32 draw_call_count = 0;

    m_retrieve_primitives(
        &spheres, &m_sphere_count,
        &cubes, &m_cube_count,
        &capsules, &m_capsule_count,
        &lines, &m_line_count,
        &draw_calls, &draw_call_count
    );

    m_sphere_count = std::min<u32>(m_sphere_count, MAX_INSTANCES);
    m_cube_count = std::min<u32>(m_cube_count, MAX_INSTANCES);
    m_capsule_count = std::min<u32>(m_capsule_count, MAX_INSTANCES);
    m_line_count = std::min<u32>(m_line_count, MAX_LINES);
    draw_call_count = std::min<u32>(draw_call_count, MAX_INSTANCES);

    m_spheres = std::span(spheres, m_sphere_count);
    m_cubes = std::span(cubes, m_cube_count);
    m_capsules = std::span(capsules, m_capsule_count);
    m_lines = std::span(lines, m_line_count);
    m_mesh_draw_calls = std::span(draw_calls, draw_call_count);

    if (m_sphere_count == 0 &&
        m_cube_count == 0 &&
        m_capsule_count == 0 &&
        m_line_count == 0 &&
        draw_call_count == 0) {
        return;
    }

    // Set up common pipeline state
    context->IASetPrimitiveTopology(D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST);
    context->IASetInputLayout(m_d3d11_input_layout.Get());
    context->VSSetShader(m_d3d11_vertex_shader.Get(), nullptr, 0);
    context->PSSetShader(m_d3d11_pixel_shader.Get(), nullptr, 0);
    context->RSSetState(m_draw_primitives_as_lines ? m_d3d11_rasterizer_state_wireframe.Get() : m_d3d11_rasterizer_state.Get());
    context->OMSetDepthStencilState(m_d3d11_depth_stencil_state.Get(), 0);
    context->OMSetBlendState(m_d3d11_blend_state.Get(), nullptr, 0xFFFFFFFF);

    D3D11_MAPPED_SUBRESOURCE msr{};

    // Store VP data
    ViewProj vp;
    vp.View = XMMATRIX(m_camera->mViewports[0].mViewMat.ptr());
    vp.Proj = XMMATRIX(m_camera->mViewports[0].mProjMat.ptr());
    // Swap near and far
    vp.Proj.r[2].m128_f32[2] =  vp.Proj.r[2].m128_f32[2] + 1.0f;
    vp.Proj.r[3].m128_f32[2] = -vp.Proj.r[3].m128_f32[2];
    vp.View = XMMatrixTranspose(vp.View);
    vp.Proj = XMMatrixTranspose(vp.Proj);

    HandleResult(context->Map(m_d3d11_viewproj_buffer.Get(), 0, D3D11_MAP_WRITE_DISCARD, 0, &msr));
    std::memcpy(msr.pData, &vp, sizeof(vp));
    context->Unmap(m_d3d11_viewproj_buffer.Get(), 0);

    // Set up VP constant buffer
    context->VSSetConstantBuffers(0, 1, m_d3d11_viewproj_buffer.GetAddressOf());

    // Common variables
    constexpr std::array<u32, 2> strides = {
        sizeof(Vertex),
        sizeof(Instance)
    };
    constexpr std::array<u32, 2> offsets = { 0, 0 };
    std::array<ID3D11Buffer*, 2> buffers = {
        nullptr,
        m_d3d11_transform_buffer.Get()
    };

    // Spheres ------------------------------
    if (m_sphere_count != 0) {
        // Build Instance Data
        HandleResult(context->Map(m_d3d11_transform_buffer.Get(), 0, D3D11_MAP_WRITE_DISCARD, 0, &msr));
        auto data = (Instance*)msr.pData;

        prepare_sphere_instances(data);

        context->Unmap(m_d3d11_transform_buffer.Get(), 0);

        // Set up pipeline
        context->IASetIndexBuffer(m_d3d11_sphere.IndexBuffer.Get(), DXGI_FORMAT_R32_UINT, 0);

        buffers[0] = m_d3d11_sphere.VertexBuffer.Get();

        context->IASetVertexBuffers(
            0,
            static_cast<UINT>(buffers.size()),
            buffers.data(),
            strides.data(),
            offsets.data()
        );
        context->DrawIndexedInstanced(
            m_d3d11_sphere.IndexCount,
            m_sphere_count, 0, 0, 0
        );
    }

    // OBBs ---------------------------------
    if (m_cube_count != 0) {
        // Build Instance Data
        HandleResult(context->Map(m_d3d11_transform_buffer.Get(), 0, D3D11_MAP_WRITE_DISCARD, 0, &msr));
        auto data = (Instance*)msr.pData;

        prepare_cube_instances(data);

        context->Unmap(m_d3d11_transform_buffer.Get(), 0);

        // Set up pipeline
        context->IASetIndexBuffer(m_d3d11_cube.IndexBuffer.Get(), DXGI_FORMAT_R32_UINT, 0);

        buffers[0] = m_d3d11_cube.VertexBuffer.Get();

        context->IASetVertexBuffers(
            0,
            static_cast<UINT>(buffers.size()),
            buffers.data(),
            strides.data(),
            offsets.data()
        );
        context->DrawIndexedInstanced(
            m_d3d11_cube.IndexCount,
            m_cube_count, 0, 0, 0
        );
    }

    // Custom Meshes ------------------------
    if (draw_call_count != 0) {
        std::ranges::sort(m_mesh_draw_calls, [](const auto& a, const auto& b) {
            return a.Mesh < b.Mesh;
        });

        auto chunked = std::views::chunk_by(m_mesh_draw_calls, [](const auto& a, const auto& b) {
            return a.Mesh == b.Mesh;
        });

        for (const auto& group : chunked) {
            const auto mesh_iter = m_d3d11_meshes.find(group.front().Mesh);
            if (mesh_iter == m_d3d11_meshes.end()) {
                continue;
            }

            const auto& mesh = mesh_iter->second;

            u32 group_size = (u32)group.size();

            HandleResult(context->Map(m_d3d11_transform_buffer.Get(), 0, D3D11_MAP_WRITE_DISCARD, 0, &msr));
            auto data = (Instance*)msr.pData;

            for (u32 i = 0; i < group_size; i++) {
                const auto& draw_call = group[i];

                const XMMATRIX transform = XMMatrixTranspose(XMMATRIX{ draw_call.Transform.ptr() });

                data[i] = {
                    .Transform = transform,
                    .Color = { draw_call.Color.r, draw_call.Color.g, draw_call.Color.b, draw_call.Color.a }
                };
            }

            context->Unmap(m_d3d11_transform_buffer.Get(), 0);

            // Set up pipeline
            context->IASetIndexBuffer(mesh.IndexBuffer.Get(), DXGI_FORMAT_R32_UINT, 0);

            buffers[0] = mesh.VertexBuffer.Get();

            context->IASetVertexBuffers(
                0,
                static_cast<UINT>(buffers.size()),
                buffers.data(),
                strides.data(),
                offsets.data()
            );
            context->DrawIndexedInstanced(
                mesh.IndexCount,
                group_size, 0, 0, 0
            );
        }
    }

    // Capsules -----------------------------
    if (m_capsule_count != 0) {
        // Build Instance Data
        HandleResult(context->Map(m_d3d11_transform_buffer.Get(), 0, D3D11_MAP_WRITE_DISCARD, 0, &msr));
        auto data = (Instance*)msr.pData;
        HandleResult(context->Map(m_d3d11_htop_transform_buffer.Get(), 0, D3D11_MAP_WRITE_DISCARD, 0, &msr));
        auto data_htop = (Instance*)msr.pData;
        HandleResult(context->Map(m_d3d11_hbottom_transform_buffer.Get(), 0, D3D11_MAP_WRITE_DISCARD, 0, &msr));
        auto data_hbottom = (Instance*)msr.pData;

        prepare_capsule_instances(data, data_htop, data_hbottom);

        context->Unmap(m_d3d11_transform_buffer.Get(), 0);
        context->Unmap(m_d3d11_htop_transform_buffer.Get(), 0);
        context->Unmap(m_d3d11_hbottom_transform_buffer.Get(), 0);

        // Cylinder
        context->IASetIndexBuffer(m_d3d11_cylinder.IndexBuffer.Get(), DXGI_FORMAT_R32_UINT, 0);

        buffers[0] = m_d3d11_cylinder.VertexBuffer.Get();
        buffers[1] = m_d3d11_transform_buffer.Get();
        context->IASetVertexBuffers(
            0,
            static_cast<UINT>(buffers.size()),
            buffers.data(),
            strides.data(),
            offsets.data()
        );
        context->DrawIndexedInstanced(
            m_d3d11_cylinder.IndexCount,
            m_capsule_count, 0, 0, 0
        );

        // Top Hemisphere
        context->IASetIndexBuffer(m_d3d11_hemisphere_top.IndexBuffer.Get(), DXGI_FORMAT_R32_UINT, 0);

        buffers[0] = m_d3d11_hemisphere_top.VertexBuffer.Get();
        buffers[1] = m_d3d11_htop_transform_buffer.Get();
        context->IASetVertexBuffers(
            0,
            static_cast<UINT>(buffers.size()),
            buffers.data(),
            strides.data(),
            offsets.data()
        );
        context->DrawIndexedInstanced(
            m_d3d11_hemisphere_top.IndexCount,
            m_capsule_count, 0, 0, 0
        );

        // Bottom Hemisphere
        context->IASetIndexBuffer(m_d3d11_hemisphere_bottom.IndexBuffer.Get(), DXGI_FORMAT_R32_UINT, 0);

        buffers[0] = m_d3d11_hemisphere_bottom.VertexBuffer.Get();
        buffers[1] = m_d3d11_hbottom_transform_buffer.Get();
        context->IASetVertexBuffers(
            0,
            static_cast<UINT>(buffers.size()),
            buffers.data(),
            strides.data(),
            offsets.data()
        );
        context->DrawIndexedInstanced(
            m_d3d11_hemisphere_bottom.IndexCount,
            m_capsule_count, 0, 0, 0
        );
    }

    // Lines --------------------------------
    if (m_line_count != 0) {
        context->IASetInputLayout(m_d3d11_line_input_layout.Get());
        context->IASetPrimitiveTopology(D3D11_PRIMITIVE_TOPOLOGY_LINELIST);

        context->VSSetShader(m_d3d11_line_vertex_shader.Get(), nullptr, 0);
        context->GSSetShader(m_d3d11_line_geometry_shader.Get(), nullptr, 0);
        context->PSSetShader(m_d3d11_line_pixel_shader.Get(), nullptr, 0);

        HandleResult(context->Map(m_d3d11_line_params_buffer.Get(), 0, D3D11_MAP_WRITE_DISCARD, 0, &msr));
        const auto params = (LineParams*)msr.pData;
        params->Thickness = m_line_thickness;
        context->Unmap(m_d3d11_line_params_buffer.Get(), 0);

        const std::array constant_buffers = {
            m_d3d11_viewproj_buffer.Get(),
            m_d3d11_line_params_buffer.Get()
        };

        context->GSSetConstantBuffers(0, (u32)constant_buffers.size(), constant_buffers.data());

        HandleResult(context->Map(m_d3d11_line_vertex_buffer.Get(), 0, D3D11_MAP_WRITE_DISCARD, 0, &msr));
        auto line_data = (LineVertex*)msr.pData;

        for (u32 i = 0; i < m_line_count; i++) {
            const auto& line = m_lines[i];

            line_data[i * 2] = LineVertex{
                .Position = { line.line.p0.x, line.line.p0.y, line.line.p0.z, 1.0f },
                .Color = { line.color.r, line.color.g, line.color.b, line.color.a }
            };

            line_data[i * 2 + 1] = LineVertex{
                .Position = { line.line.p1.x, line.line.p1.y, line.line.p1.z, 1.0f },
                .Color = { line.color.r, line.color.g, line.color.b, line.color.a }
            };
        }

        context->Unmap(m_d3d11_line_vertex_buffer.Get(), 0);

        constexpr u32 stride = sizeof(LineVertex);
        constexpr u32 offset = 0;
        context->IASetVertexBuffers(0, 1, m_d3d11_line_vertex_buffer.GetAddressOf(), &stride, &offset);

        for (u32 i = 0; i < m_line_count; i++) {
            context->DrawInstanced(2, 1, i * 2, 0);
        }
    }

    m_release_primitives();
}

void PrimitiveRenderingModule::render_primitives_for_d3d12(IDXGISwapChain3* swap_chain, ID3D12CommandQueue* command_queue, ID3D12GraphicsCommandList* command_list) {
    using namespace DirectX;

    primitives::Sphere* spheres = nullptr;
    primitives::OBB* cubes = nullptr;
    primitives::Capsule* capsules = nullptr;
    primitives::Line* lines = nullptr;
    MeshDrawCall* draw_calls = nullptr;
    u32 draw_call_count = 0;

    m_retrieve_primitives(
        &spheres, &m_sphere_count,
        &cubes, &m_cube_count,
        &capsules, &m_capsule_count,
        &lines, &m_line_count,
        &draw_calls, &draw_call_count
    );

    // Restrict MAX_INSTANCES because m_d3d12_transform_buffer is shared as draws
    // are queued together on the command list
    u32 max_instances = MAX_INSTANCES;
    m_sphere_count = std::min<u32>(m_sphere_count, max_instances);
    max_instances -= m_sphere_count;
    m_cube_count = std::min<u32>(m_cube_count, max_instances);
    max_instances -= m_cube_count;
    m_capsule_count = std::min<u32>(m_capsule_count, max_instances);
    max_instances -= m_capsule_count;
    m_line_count = std::min<u32>(m_line_count, MAX_LINES);
    draw_call_count = std::min<u32>(draw_call_count, max_instances);

    m_spheres = std::span(spheres, m_sphere_count);
    m_cubes = std::span(cubes, m_cube_count);
    m_capsules = std::span(capsules, m_capsule_count);
    m_lines = std::span(lines, m_line_count);
    m_mesh_draw_calls = std::span(draw_calls, draw_call_count);

    if (m_sphere_count == 0 &&
        m_cube_count == 0 &&
        m_capsule_count == 0 &&
        m_line_count == 0 &&
        draw_call_count == 0) {
        return;
    }

    // Set up common pipeline state
    command_list->SetGraphicsRootSignature(m_d3d12_root_signature.Get());
    command_list->SetPipelineState(m_draw_primitives_as_lines ? m_d3d12_pipeline_state_wireframe.Get() : m_d3d12_pipeline_state.Get());

    command_list->RSSetViewports(1, &m_d3d12_viewport);
    command_list->RSSetScissorRects(1, &m_d3d12_scissor_rect);

    command_list->IASetPrimitiveTopology(D3D_PRIMITIVE_TOPOLOGY_TRIANGLELIST);

    // The range parameter of Map() is the range we plan to read
    const D3D12_RANGE empty_range{ 0, 0 };

    // Store VP data
    ViewProj vp;
    vp.View = XMMATRIX(m_camera->mViewports[0].mViewMat.ptr());
    vp.Proj = XMMATRIX(m_camera->mViewports[0].mProjMat.ptr());
    // Swap near and far
    vp.Proj.r[2].m128_f32[2] =  vp.Proj.r[2].m128_f32[2] + 1.0f;
    vp.Proj.r[3].m128_f32[2] = -vp.Proj.r[3].m128_f32[2];
    vp.View = XMMatrixTranspose(vp.View);
    vp.Proj = XMMatrixTranspose(vp.Proj);

    ViewProj12* vp12 = nullptr;
    HandleResult(m_d3d12_viewproj_buffer->Map(0, &empty_range, (void**)&vp12));
    vp12->View = vp.View;
    vp12->Proj = vp.Proj;
    m_d3d12_viewproj_buffer->Unmap(0, nullptr);

    // Set up VP constant buffer
    command_list->SetGraphicsRootConstantBufferView(0, m_d3d12_viewproj_buffer->GetGPUVirtualAddress());

    Instance* data = nullptr;
    bool map_transform_buffer = m_sphere_count || m_cube_count || draw_call_count || m_capsule_count;
    if (map_transform_buffer) {
        HandleResult(m_d3d12_transform_buffer->Map(0, &empty_range, (void**)&data));
    }

    const u8* data_head = (u8*)data;
#define data_offset() (D3D12_GPU_VIRTUAL_ADDRESS)((u8*)data - data_head)

    // Common variables
    std::array<D3D12_VERTEX_BUFFER_VIEW, 2> views{};

    // Spheres ------------------------------
    if (m_sphere_count != 0) {
        // Build Instance Data
        prepare_sphere_instances(data);

        // Set up pipeline
        views[0] = m_d3d12_sphere.VertexBufferView;
        views[1] = m_d3d12_transform_buffer_view;
        views[1].BufferLocation = m_d3d12_transform_buffer_view.BufferLocation + data_offset();

        data += m_sphere_count;

        command_list->IASetIndexBuffer(&m_d3d12_sphere.IndexBufferView);
        command_list->IASetVertexBuffers(0, (u32)views.size(), views.data());
        command_list->DrawIndexedInstanced(
            m_d3d12_sphere.IndexCount,
            m_sphere_count, 0, 0, 0
        );
    }

    // OBBs ---------------------------------
    if (m_cube_count != 0) {
        // Build Instance Data
        prepare_cube_instances(data);

        // Set up pipeline
        views[0] = m_d3d12_cube.VertexBufferView;
        views[1] = m_d3d12_transform_buffer_view;
        views[1].BufferLocation = m_d3d12_transform_buffer_view.BufferLocation + data_offset();

        data += m_cube_count;

        command_list->IASetIndexBuffer(&m_d3d12_cube.IndexBufferView);
        command_list->IASetVertexBuffers(0, (u32)views.size(), views.data());
        command_list->DrawIndexedInstanced(
            m_d3d12_cube.IndexCount,
            m_cube_count, 0, 0, 0
        );
    }

    // Custom Meshes ------------------------
    if (draw_call_count != 0) {
        std::ranges::sort(m_mesh_draw_calls, [](const auto& a, const auto& b) {
            return a.Mesh < b.Mesh;
        });

        auto chunked = std::views::chunk_by(m_mesh_draw_calls, [](const auto& a, const auto& b) {
            return a.Mesh == b.Mesh;
        });

        for (const auto& group : chunked) {
            const auto mesh_iter = m_d3d12_meshes.find(group.front().Mesh);
            if (mesh_iter == m_d3d12_meshes.end()) {
                continue;
            }

            const auto& mesh = mesh_iter->second;

            u32 group_size = (u32)group.size();

            for (u32 i = 0; i < group_size; i++) {
                const auto& draw_call = group[i];

                const XMMATRIX transform = XMMatrixTranspose(XMMATRIX{ draw_call.Transform.ptr() });

                data[i] = {
                    .Transform = transform,
                    .Color = { draw_call.Color.r, draw_call.Color.g, draw_call.Color.b, draw_call.Color.a }
                };
            }

            // Set up pipeline
            views[0] = mesh.VertexBufferView;
            views[1] = m_d3d12_transform_buffer_view;
            views[1].BufferLocation = m_d3d12_transform_buffer_view.BufferLocation + data_offset();

            data += group_size;

            command_list->IASetIndexBuffer(&mesh.IndexBufferView);
            command_list->IASetVertexBuffers(0, (u32)views.size(), views.data());
            command_list->DrawIndexedInstanced(
                mesh.IndexCount,
                group_size, 0, 0, 0
            );
        }
    }

    // Capsules -----------------------------
    if (m_capsule_count != 0) {
        // Build Instance Data
        Instance* data_htop = nullptr;
        Instance* data_hbottom = nullptr;
        HandleResult(m_d3d12_htop_transform_buffer->Map(0, &empty_range, (void**)&data_htop));
        HandleResult(m_d3d12_hbottom_transform_buffer->Map(0, &empty_range, (void**)&data_hbottom));

        prepare_capsule_instances(data, data_htop, data_hbottom);

        m_d3d12_htop_transform_buffer->Unmap(0, nullptr);
        m_d3d12_hbottom_transform_buffer->Unmap(0, nullptr);

        // Cylinder
        views[0] = m_d3d12_cylinder.VertexBufferView;
        views[1] = m_d3d12_transform_buffer_view;
        views[1].BufferLocation = m_d3d12_transform_buffer_view.BufferLocation + data_offset();

        command_list->IASetIndexBuffer(&m_d3d12_cylinder.IndexBufferView);
        command_list->IASetVertexBuffers(0, (u32)views.size(), views.data());
        command_list->DrawIndexedInstanced(
            m_d3d12_cylinder.IndexCount,
            m_capsule_count, 0, 0, 0
        );

        data += m_capsule_count;

        // Top Hemisphere
        views[0] = m_d3d12_hemisphere_top.VertexBufferView;
        views[1] = m_d3d12_htop_transform_buffer_view;

        command_list->IASetIndexBuffer(&m_d3d12_hemisphere_top.IndexBufferView);
        command_list->IASetVertexBuffers(0, (u32)views.size(), views.data());
        command_list->DrawIndexedInstanced(
            m_d3d12_hemisphere_top.IndexCount,
            m_capsule_count, 0, 0, 0
        );

        // Bottom Hemisphere
        views[0] = m_d3d12_hemisphere_bottom.VertexBufferView;
        views[1] = m_d3d12_hbottom_transform_buffer_view;

        command_list->IASetIndexBuffer(&m_d3d12_hemisphere_bottom.IndexBufferView);
        command_list->IASetVertexBuffers(0, (u32)views.size(), views.data());
        command_list->DrawIndexedInstanced(
            m_d3d12_hemisphere_bottom.IndexCount,
            m_capsule_count, 0, 0, 0
        );
    }

#undef data_offset

    if (map_transform_buffer) {
        m_d3d12_transform_buffer->Unmap(0, nullptr);
    }

    // Lines --------------------------------
    if (m_line_count != 0) {
        // Set up line pipeline state
        command_list->SetPipelineState(m_draw_primitives_as_lines ? m_d3d12_line_pipeline_state_wireframe.Get() : m_d3d12_line_pipeline_state.Get());
        command_list->SetGraphicsRootSignature(m_d3d12_line_root_signature.Get());

        // Bind ViewProj buffer
        command_list->SetGraphicsRootConstantBufferView(0, m_d3d12_viewproj_buffer->GetGPUVirtualAddress());

        // Set up line params buffer
        LineParams* line_params = nullptr;
        HandleResult(m_d3d12_line_params_buffer->Map(0, &empty_range, (void**)&line_params));
        line_params->Thickness = m_line_thickness;
        m_d3d12_line_params_buffer->Unmap(0, nullptr);

        command_list->SetGraphicsRootConstantBufferView(1, m_d3d12_line_params_buffer->GetGPUVirtualAddress());

        // Set up line vertex buffer
        LineVertex* line_data = nullptr;
        HandleResult(m_d3d12_line_vertex_buffer->Map(0, &empty_range, (void**)&line_data));

        for (u32 i = 0; i < m_line_count; i++) {
            const auto& line = m_lines[i];

            line_data[i * 2] = LineVertex{
                .Position = { line.line.p0.x, line.line.p0.y, line.line.p0.z, 1.0f },
                .Color = { line.color.r, line.color.g, line.color.b, line.color.a }
            };

            line_data[i * 2 + 1] = LineVertex{
                .Position = { line.line.p1.x, line.line.p1.y, line.line.p1.z, 1.0f },
                .Color = { line.color.r, line.color.g, line.color.b, line.color.a }
            };
        }

        m_d3d12_line_vertex_buffer->Unmap(0, nullptr);

        command_list->IASetPrimitiveTopology(D3D_PRIMITIVE_TOPOLOGY_LINELIST);
        command_list->IASetVertexBuffers(0, 1, &m_d3d12_line_vertex_buffer_view);

        for (u32 i = 0; i < m_line_count; i++) {
            command_list->DrawInstanced(2, 1, i * 2, 0);
        }
    }

    m_release_primitives();
}

void PrimitiveRenderingModule::prepare_sphere_instances(Instance* data) {
    using namespace DirectX;

    for (u32 i = 0; i < m_sphere_count; i++) {
        const auto& sphere = m_spheres[i];

        const XMMATRIX scale = XMMatrixScaling(sphere.sphere.r, sphere.sphere.r, sphere.sphere.r);
        const XMMATRIX translation = XMMatrixTranslation(sphere.sphere.pos.x, sphere.sphere.pos.y, sphere.sphere.pos.z);

        data[i] = {
            .Transform = XMMatrixTranspose(scale * translation),
            .Color = { sphere.color.r, sphere.color.g, sphere.color.b, sphere.color.a }
        };
    }
}

void PrimitiveRenderingModule::prepare_cube_instances(Instance* data) {
    using namespace DirectX;

    for (u32 i = 0; i < m_cube_count; i++) {
        const auto& cube = m_cubes[i];

        const XMMATRIX scale = XMMatrixScaling(cube.obb.extent.x, cube.obb.extent.y, cube.obb.extent.z);
        const XMMATRIX translation_rotation{ cube.obb.coord.ptr() };

        data[i] = {
            .Transform = XMMatrixTranspose(scale * translation_rotation),
            .Color = { cube.color.r, cube.color.g, cube.color.b, cube.color.a }
        };
    }
}

void PrimitiveRenderingModule::prepare_capsule_instances(Instance* data, Instance* data_htop, Instance* data_hbottom) {
    using namespace DirectX;

    for (u32 i = 0; i < m_capsule_count; i++) {
        const auto& capsule = m_capsules[i];

        // Translation
        XMVECTOR p0{ capsule.capsule.p0.x, capsule.capsule.p0.y, capsule.capsule.p0.z, 1.0f };
        XMVECTOR p1{ capsule.capsule.p1.x, capsule.capsule.p1.y, capsule.capsule.p1.z, 1.0f };
        if (XMVectorGetY(p0) > XMVectorGetY(p1)) {
            std::swap(p0, p1);
        }

        const XMMATRIX translation_htop = XMMatrixTranslationFromVector(p1);
        const XMMATRIX translation_hbottom = XMMatrixTranslationFromVector(p0);
        const XMMATRIX translation_cylinder = XMMatrixTranslationFromVector((p0 + p1) * 0.5f);

        // Rotation
        // if (ez := {0,1,0}) == (ev := P2-P1/norm(P2-P1)) -> R = Id
        // if (ez := {0,1,0}) == (ev := P1-P2/norm(P2-P1)) -> R = Id (but swap which cap you use for each end)
        // else
        // v = ez x ev
        // s = norm(ev)
        // c = ez . ev
        // R = Id + [v]x + [v]^2x 1/(1+c)
        XMMATRIX rotation = XMMatrixIdentity();
        XMVECTOR ez = XMVectorSet(0, 1, 0, 0); // Y-up coordinate system
        XMVECTOR ev = XMVector3Normalize(XMVectorSubtract(p1, p0));

        // Check if ev is parallel or anti-parallel to ez
        if (XMVector3Equal(ev, ez) || XMVector3Equal(ev, XMVectorNegate(ez))) {
            // No rotation needed
            rotation = XMMatrixIdentity();
        } else {
            // Compute the rotation matrix
            const XMVECTOR v = XMVector3Cross(ez, ev);
            const float c = XMVectorGetX(XMVector3Dot(ez, ev));

            const XMMATRIX vx = {
                0,                XMVectorGetZ(v), XMVectorGetY(v), 0,
               -XMVectorGetZ(v),  0,               XMVectorGetX(v), 0,
               -XMVectorGetY(v), -XMVectorGetX(v), 0,               0,
                0,                0,               0,               0
            };

            const XMMATRIX vx2 = XMMatrixMultiply(vx, vx);

            rotation = XMMatrixAdd(XMMatrixAdd(XMMatrixIdentity(), vx), vx2 * (1.0f / (1.0f + c)));
        }

        // Scale
        const XMMATRIX scale_hemisphere = XMMatrixScaling(capsule.capsule.r, capsule.capsule.r, capsule.capsule.r);
        const XMMATRIX scale_cylinder = XMMatrixScaling(
            capsule.capsule.r,
            XMVectorGetX(XMVector3Length(p1 - p0)) * 0.5f,
            capsule.capsule.r
        );

        data[i] = {
            .Transform = XMMatrixTranspose(scale_cylinder * rotation * translation_cylinder),
            .Color = { capsule.color.r, capsule.color.g, capsule.color.b, capsule.color.a }
        };

        data_htop[i] = {
            .Transform = XMMatrixTranspose(scale_hemisphere * rotation * translation_htop),
            .Color = { capsule.color.r, capsule.color.g, capsule.color.b, capsule.color.a }
        };

        data_hbottom[i] = {
            .Transform = XMMatrixTranspose(scale_hemisphere * rotation * translation_hbottom),
            .Color = { capsule.color.r, capsule.color.g, capsule.color.b, capsule.color.a }
        };
    }
}

void PrimitiveRenderingModule::late_init_d3d11(D3DModule* d3dmodule) {
    if (m_is_initialized) {
        return;
    }

    load_mesh_d3d11(d3dmodule->m_d3d11_device, "chunk:/Resources/Sphere.obj", m_d3d11_sphere);
    load_mesh_d3d11(d3dmodule->m_d3d11_device, "chunk:/Resources/Cube.obj", m_d3d11_cube);
    load_mesh_d3d11(d3dmodule->m_d3d11_device, "chunk:/Resources/Hemisphere.obj", m_d3d11_hemisphere_top);
    load_mesh_d3d11(d3dmodule->m_d3d11_device, "chunk:/Resources/BottomHemisphere.obj", m_d3d11_hemisphere_bottom);
    load_mesh_d3d11(d3dmodule->m_d3d11_device, "chunk:/Resources/Cylinder.obj", m_d3d11_cylinder);

    for (const auto& [handle, mesh] : m_queued_meshes) {
        load_mesh_d3d11(d3dmodule->m_d3d11_device, mesh, m_d3d11_meshes[handle]);
    }

    m_queued_meshes.clear();

    // Create ViewProj Constant Buffer
    D3D11_BUFFER_DESC bd{};
    bd.ByteWidth = sizeof(ViewProj);
    bd.Usage = D3D11_USAGE_DYNAMIC;
    bd.BindFlags = D3D11_BIND_CONSTANT_BUFFER;
    bd.CPUAccessFlags = D3D11_CPU_ACCESS_WRITE;
    bd.StructureByteStride = sizeof(ViewProj);

    HandleResult(d3dmodule->m_d3d11_device->CreateBuffer(&bd, nullptr, m_d3d11_viewproj_buffer.GetAddressOf()));

    // Create Line Params Constant Buffer
    bd.ByteWidth = sizeof(LineParams);
    HandleResult(d3dmodule->m_d3d11_device->CreateBuffer(&bd, nullptr, m_d3d11_line_params_buffer.GetAddressOf()));

    bd.ByteWidth = sizeof(Instance) * MAX_INSTANCES;
    bd.Usage = D3D11_USAGE_DYNAMIC;
    bd.BindFlags = D3D11_BIND_VERTEX_BUFFER;
    bd.CPUAccessFlags = D3D11_CPU_ACCESS_WRITE;
    bd.StructureByteStride = sizeof(Instance);

    HandleResult(d3dmodule->m_d3d11_device->CreateBuffer(&bd, nullptr, m_d3d11_transform_buffer.GetAddressOf()));
    HandleResult(d3dmodule->m_d3d11_device->CreateBuffer(&bd, nullptr, m_d3d11_htop_transform_buffer.GetAddressOf()));
    HandleResult(d3dmodule->m_d3d11_device->CreateBuffer(&bd, nullptr, m_d3d11_hbottom_transform_buffer.GetAddressOf()));

    // Create Line Vertex Buffer
    bd.ByteWidth = sizeof(LineVertex) * MAX_LINES * 2;
    bd.Usage = D3D11_USAGE_DYNAMIC;
    bd.BindFlags = D3D11_BIND_VERTEX_BUFFER;
    bd.CPUAccessFlags = D3D11_CPU_ACCESS_WRITE;
    bd.StructureByteStride = sizeof(LineVertex);

    HandleResult(d3dmodule->m_d3d11_device->CreateBuffer(&bd, nullptr, m_d3d11_line_vertex_buffer.GetAddressOf()));

    ComPtr<ID3DBlob> vs_blob;
    ComPtr<ID3DBlob> ps_blob;

    const auto& chunk = NativePluginFramework::get_module<ChunkModule>()->request_chunk("Default");
    const auto& vs = chunk->get_file("/Resources/PrimitiveRenderingVS.hlsl");
    const auto& ps = chunk->get_file("/Resources/PrimitiveRenderingPS.hlsl");

    const auto load = [&](const Ref<FileSystemFile>& file, const char* target, ComPtr<ID3DBlob>& blob) {
        HandleResult(D3DCompile(
            file->Contents.data(),
            file->size(),
            nullptr,
            nullptr,
            nullptr,
            "main",
            target,
            D3DCOMPILE_DEBUG,
            0,
            blob.GetAddressOf(),
            nullptr
        ));
    };

    load(vs, "vs_5_0", vs_blob);
    load(ps, "ps_5_0", ps_blob);

    HandleResult(d3dmodule->m_d3d11_device->CreateVertexShader(
        vs_blob->GetBufferPointer(),
        vs_blob->GetBufferSize(),
        nullptr,
        m_d3d11_vertex_shader.GetAddressOf()
    ));

    HandleResult(d3dmodule->m_d3d11_device->CreatePixelShader(
        ps_blob->GetBufferPointer(),
        ps_blob->GetBufferSize(),
        nullptr,
        m_d3d11_pixel_shader.GetAddressOf()
    ));

    constexpr D3D11_INPUT_ELEMENT_DESC input_element_desc[] = {
        // Per Vertex (Buffer 1)
        {"POSITION", 0, DXGI_FORMAT_R32G32B32A32_FLOAT, 0, 0, D3D11_INPUT_PER_VERTEX_DATA, 0},
        // Per Instance (Buffer 2)
        {"TRANSFORM", 0, DXGI_FORMAT_R32G32B32A32_FLOAT, 1, 0, D3D11_INPUT_PER_INSTANCE_DATA, 1},
        {"TRANSFORM", 1, DXGI_FORMAT_R32G32B32A32_FLOAT, 1, 16, D3D11_INPUT_PER_INSTANCE_DATA, 1},
        {"TRANSFORM", 2, DXGI_FORMAT_R32G32B32A32_FLOAT, 1, 32, D3D11_INPUT_PER_INSTANCE_DATA, 1},
        {"TRANSFORM", 3, DXGI_FORMAT_R32G32B32A32_FLOAT, 1, 48, D3D11_INPUT_PER_INSTANCE_DATA, 1},
        {"COLOR", 0, DXGI_FORMAT_R32G32B32A32_FLOAT, 1, 64, D3D11_INPUT_PER_INSTANCE_DATA, 1},
    };

    HandleResult(d3dmodule->m_d3d11_device->CreateInputLayout(
        input_element_desc,
        _countof(input_element_desc),
        vs_blob->GetBufferPointer(),
        vs_blob->GetBufferSize(),
        m_d3d11_input_layout.GetAddressOf()
    ));

    vs_blob.Reset();
    ps_blob.Reset();
    ComPtr<ID3DBlob> gs_blob;

    const auto& line_vs = chunk->get_file("/Resources/LineRenderingVS.hlsl");
    const auto& line_gs = chunk->get_file("/Resources/LineRenderingGS.hlsl");
    const auto& line_ps = chunk->get_file("/Resources/LineRenderingPS.hlsl");

    load(line_vs, "vs_5_0", vs_blob);
    load(line_gs, "gs_5_0", gs_blob);
    load(line_ps, "ps_5_0", ps_blob);

    HandleResult(d3dmodule->m_d3d11_device->CreateVertexShader(
        vs_blob->GetBufferPointer(),
        vs_blob->GetBufferSize(),
        nullptr,
        m_d3d11_line_vertex_shader.GetAddressOf()
    ));

    HandleResult(d3dmodule->m_d3d11_device->CreateGeometryShader(
        gs_blob->GetBufferPointer(),
        gs_blob->GetBufferSize(),
        nullptr,
        m_d3d11_line_geometry_shader.GetAddressOf()
    ));

    HandleResult(d3dmodule->m_d3d11_device->CreatePixelShader(
        ps_blob->GetBufferPointer(),
        ps_blob->GetBufferSize(),
        nullptr,
        m_d3d11_line_pixel_shader.GetAddressOf()
    ));

    constexpr D3D11_INPUT_ELEMENT_DESC line_input_element_desc[] = {
        {"POSITION", 0, DXGI_FORMAT_R32G32B32A32_FLOAT, 0, 0, D3D11_INPUT_PER_VERTEX_DATA, 0},
        {"COLOR", 0, DXGI_FORMAT_R32G32B32A32_FLOAT, 0, 16, D3D11_INPUT_PER_VERTEX_DATA, 0},
    };

    HandleResult(d3dmodule->m_d3d11_device->CreateInputLayout(
        line_input_element_desc,
        _countof(line_input_element_desc),
        vs_blob->GetBufferPointer(),
        vs_blob->GetBufferSize(),
        m_d3d11_line_input_layout.GetAddressOf()
    ));

    D3D11_RASTERIZER_DESC rasterizer_desc{};
    rasterizer_desc.FillMode = D3D11_FILL_SOLID;
    rasterizer_desc.CullMode = D3D11_CULL_NONE;
    rasterizer_desc.FrontCounterClockwise = false;
    rasterizer_desc.DepthBias = 0;
    rasterizer_desc.DepthClipEnable = false;
    rasterizer_desc.MultisampleEnable = true;

    HandleResult(d3dmodule->m_d3d11_device->CreateRasterizerState(
        &rasterizer_desc,
        m_d3d11_rasterizer_state.GetAddressOf()
    ));

    rasterizer_desc.FillMode = D3D11_FILL_WIREFRAME;

    HandleResult(d3dmodule->m_d3d11_device->CreateRasterizerState(
        &rasterizer_desc,
        m_d3d11_rasterizer_state_wireframe.GetAddressOf()
    ));

    D3D11_DEPTH_STENCIL_DESC depth_stencil_desc{};
    depth_stencil_desc.DepthEnable = true;
    depth_stencil_desc.DepthWriteMask = D3D11_DEPTH_WRITE_MASK_ZERO;
    depth_stencil_desc.DepthFunc = D3D11_COMPARISON_GREATER;
    depth_stencil_desc.StencilEnable = false;

    HandleResult(d3dmodule->m_d3d11_device->CreateDepthStencilState(
        &depth_stencil_desc,
        m_d3d11_depth_stencil_state.GetAddressOf()
    ));

    D3D11_BLEND_DESC blend_desc{};
    blend_desc.RenderTarget[0].BlendEnable = true;
    blend_desc.RenderTarget[0].SrcBlend = D3D11_BLEND_SRC_ALPHA;
    blend_desc.RenderTarget[0].DestBlend = D3D11_BLEND_INV_SRC_ALPHA;
    blend_desc.RenderTarget[0].BlendOp = D3D11_BLEND_OP_ADD;
    blend_desc.RenderTarget[0].SrcBlendAlpha = D3D11_BLEND_ONE;
    blend_desc.RenderTarget[0].DestBlendAlpha = D3D11_BLEND_ZERO;
    blend_desc.RenderTarget[0].BlendOpAlpha = D3D11_BLEND_OP_ADD;
    blend_desc.RenderTarget[0].RenderTargetWriteMask = D3D11_COLOR_WRITE_ENABLE_ALL;

    HandleResult(d3dmodule->m_d3d11_device->CreateBlendState(
        &blend_desc,
        m_d3d11_blend_state.GetAddressOf()
    ));

    m_is_initialized = true;
}

void PrimitiveRenderingModule::late_init_d3d12(D3DModule* d3dmodule, IDXGISwapChain* swap_chain) {
    if (m_is_initialized) {
        return;
    }

    load_mesh_d3d12(d3dmodule->m_d3d12_device, "chunk:/Resources/Sphere.obj", m_d3d12_sphere);
    load_mesh_d3d12(d3dmodule->m_d3d12_device, "chunk:/Resources/Cube.obj", m_d3d12_cube);
    load_mesh_d3d12(d3dmodule->m_d3d12_device, "chunk:/Resources/Hemisphere.obj", m_d3d12_hemisphere_top);
    load_mesh_d3d12(d3dmodule->m_d3d12_device, "chunk:/Resources/BottomHemisphere.obj", m_d3d12_hemisphere_bottom);
    load_mesh_d3d12(d3dmodule->m_d3d12_device, "chunk:/Resources/Cylinder.obj", m_d3d12_cylinder);

    for (const auto& [handle, mesh] : m_queued_meshes) {
        load_mesh_d3d12(d3dmodule->m_d3d12_device, mesh, m_d3d12_meshes[handle]);
    }

    m_queued_meshes.clear();

    // Mesh Root Signature ----------------------------------------------
    CD3DX12_ROOT_PARAMETER root_parameters[3]{};

    // ViewProj Constant Buffer
    root_parameters[0].InitAsConstantBufferView(0);

    // Vertex Buffer
    root_parameters[1].InitAsShaderResourceView(0);

    // Instance Buffer
    root_parameters[2].InitAsShaderResourceView(1);

    CD3DX12_ROOT_SIGNATURE_DESC root_signature_desc{};
    root_signature_desc.Init(
        _countof(root_parameters),
        root_parameters,
        0,
        nullptr,
        D3D12_ROOT_SIGNATURE_FLAG_ALLOW_INPUT_ASSEMBLER_INPUT_LAYOUT
    );

    ComPtr<ID3DBlob> signature_blob;
    ComPtr<ID3DBlob> error_blob;

    // d3d12.lib linked in D3DModule.cpp
    HandleResult(D3D12SerializeRootSignature(
        &root_signature_desc,
        D3D_ROOT_SIGNATURE_VERSION_1,
        signature_blob.GetAddressOf(),
        error_blob.GetAddressOf()
    ));

    HandleResult(d3dmodule->m_d3d12_device->CreateRootSignature(
        0,
        signature_blob->GetBufferPointer(),
        signature_blob->GetBufferSize(),
        IID_PPV_ARGS(m_d3d12_root_signature.GetAddressOf())
    ));

    // Line Root Signature ----------------------------------------------
    memset(root_parameters, 0, sizeof(root_parameters));

    // ViewProj Constant Buffer
    root_parameters[0].InitAsConstantBufferView(0, 0, D3D12_SHADER_VISIBILITY_GEOMETRY);

    // Line Params Constant Buffer
    root_parameters[1].InitAsConstantBufferView(1, 0, D3D12_SHADER_VISIBILITY_GEOMETRY);

    root_signature_desc.Init(
        2,
        root_parameters,
        0,
        nullptr,
        D3D12_ROOT_SIGNATURE_FLAG_ALLOW_INPUT_ASSEMBLER_INPUT_LAYOUT
    );

    signature_blob.Reset();
    error_blob.Reset();

    HandleResult(D3D12SerializeRootSignature(
        &root_signature_desc,
        D3D_ROOT_SIGNATURE_VERSION_1,
        signature_blob.GetAddressOf(),
        error_blob.GetAddressOf()
    ));

    HandleResult(d3dmodule->m_d3d12_device->CreateRootSignature(
        0,
        signature_blob->GetBufferPointer(),
        signature_blob->GetBufferSize(),
        IID_PPV_ARGS(m_d3d12_line_root_signature.GetAddressOf())
    ));

    // Mesh Pipeline State ----------------------------------------------
    ComPtr<ID3DBlob> vs_blob;
    ComPtr<ID3DBlob> ps_blob;

    const auto& chunk = NativePluginFramework::get_module<ChunkModule>()->request_chunk("Default");
    const auto& vs = chunk->get_file("/Resources/PrimitiveRenderingVS.hlsl");
    const auto& ps = chunk->get_file("/Resources/PrimitiveRenderingPS.hlsl");

    const auto load = [&](const Ref<FileSystemFile>& file, const char* target, ComPtr<ID3DBlob>& blob) {
#ifdef _DEBUG
        constexpr UINT compile_flags = D3DCOMPILE_DEBUG;
#else
        constexpr UINT compile_flags = 0;
#endif

        HandleResult(D3DCompile(
            file->Contents.data(),
            file->size(),
            nullptr,
            nullptr,
            nullptr,
            "main",
            target,
            compile_flags,
            0,
            blob.GetAddressOf(),
            nullptr
        ));
    };

    load(vs, "vs_5_0", vs_blob);
    load(ps, "ps_5_0", ps_blob);

    D3D12_INPUT_ELEMENT_DESC input_element_desc[] = {
        // Per Vertex (Buffer 1)
        {"POSITION", 0, DXGI_FORMAT_R32G32B32A32_FLOAT, 0, 0, D3D12_INPUT_CLASSIFICATION_PER_VERTEX_DATA, 0},
        // Per Instance (Buffer 2)
        {"TRANSFORM", 0, DXGI_FORMAT_R32G32B32A32_FLOAT, 1, 0, D3D12_INPUT_CLASSIFICATION_PER_INSTANCE_DATA, 1},
        {"TRANSFORM", 1, DXGI_FORMAT_R32G32B32A32_FLOAT, 1, 16, D3D12_INPUT_CLASSIFICATION_PER_INSTANCE_DATA, 1},
        {"TRANSFORM", 2, DXGI_FORMAT_R32G32B32A32_FLOAT, 1, 32, D3D12_INPUT_CLASSIFICATION_PER_INSTANCE_DATA, 1},
        {"TRANSFORM", 3, DXGI_FORMAT_R32G32B32A32_FLOAT, 1, 48, D3D12_INPUT_CLASSIFICATION_PER_INSTANCE_DATA, 1},
        {"COLOR", 0, DXGI_FORMAT_R32G32B32A32_FLOAT, 1, 64, D3D12_INPUT_CLASSIFICATION_PER_INSTANCE_DATA, 1},
    };

    // Raseterizer State
    D3D12_RASTERIZER_DESC rasterizer_desc{};
    rasterizer_desc.FillMode = D3D12_FILL_MODE_SOLID;
    rasterizer_desc.CullMode = D3D12_CULL_MODE_NONE;
    rasterizer_desc.FrontCounterClockwise = false;
    rasterizer_desc.DepthBias = 0;
    rasterizer_desc.DepthClipEnable = false;
    rasterizer_desc.MultisampleEnable = true;

    // Depth Stencil State
    D3D12_DEPTH_STENCIL_DESC depth_stencil_desc{};
    depth_stencil_desc.DepthEnable = true;
    depth_stencil_desc.DepthWriteMask = D3D12_DEPTH_WRITE_MASK_ZERO;
    depth_stencil_desc.DepthFunc = D3D12_COMPARISON_FUNC_GREATER;
    depth_stencil_desc.StencilEnable = false;

    // Blend State
    D3D12_BLEND_DESC blend_desc{};
    blend_desc.IndependentBlendEnable = false;
    blend_desc.RenderTarget[0].BlendEnable = true;
    blend_desc.RenderTarget[0].SrcBlend = D3D12_BLEND_SRC_ALPHA;
    blend_desc.RenderTarget[0].DestBlend = D3D12_BLEND_INV_SRC_ALPHA;
    blend_desc.RenderTarget[0].BlendOp = D3D12_BLEND_OP_ADD;
    blend_desc.RenderTarget[0].SrcBlendAlpha = D3D12_BLEND_ONE;
    blend_desc.RenderTarget[0].DestBlendAlpha = D3D12_BLEND_ZERO;
    blend_desc.RenderTarget[0].BlendOpAlpha = D3D12_BLEND_OP_ADD;
    blend_desc.RenderTarget[0].RenderTargetWriteMask = D3D12_COLOR_WRITE_ENABLE_ALL;

    // Pipeline State
    const auto sc3 = (IDXGISwapChain3*)swap_chain;
    DXGI_SWAP_CHAIN_DESC swap_chain_desc{};
    HandleResult(sc3->GetDesc(&swap_chain_desc));

    D3D12_GRAPHICS_PIPELINE_STATE_DESC pso_desc{};
    pso_desc.pRootSignature = m_d3d12_root_signature.Get();
    pso_desc.VS = CD3DX12_SHADER_BYTECODE(vs_blob.Get());
    pso_desc.PS = CD3DX12_SHADER_BYTECODE(ps_blob.Get());
    pso_desc.InputLayout = { input_element_desc, _countof(input_element_desc) };
    pso_desc.RasterizerState = rasterizer_desc;
    pso_desc.DepthStencilState = depth_stencil_desc;
    pso_desc.DSVFormat = DXGI_FORMAT_D32_FLOAT;
    pso_desc.BlendState = blend_desc;
    pso_desc.SampleMask = UINT_MAX;
    pso_desc.PrimitiveTopologyType = D3D12_PRIMITIVE_TOPOLOGY_TYPE_TRIANGLE;
    pso_desc.NumRenderTargets = swap_chain_desc.BufferCount;
    for (u32 i = 0; i < swap_chain_desc.BufferCount; ++i) {
        pso_desc.RTVFormats[i] = swap_chain_desc.BufferDesc.Format;
    }
    pso_desc.SampleDesc.Count = 1;

    HandleResult(d3dmodule->m_d3d12_device->CreateGraphicsPipelineState(
        &pso_desc,
        IID_PPV_ARGS(m_d3d12_pipeline_state.GetAddressOf())
    ));

    pso_desc.RasterizerState.FillMode = D3D12_FILL_MODE_WIREFRAME;

    HandleResult(d3dmodule->m_d3d12_device->CreateGraphicsPipelineState(
        &pso_desc,
        IID_PPV_ARGS(m_d3d12_pipeline_state_wireframe.GetAddressOf())
    ));

    // Line Pipeline State ----------------------------------------------
    vs_blob.Reset();
    ps_blob.Reset();
    ComPtr<ID3DBlob> gs_blob;

    const auto& line_vs = chunk->get_file("/Resources/LineRenderingVS.hlsl");
    const auto& line_gs = chunk->get_file("/Resources/LineRenderingGS.hlsl");
    const auto& line_ps = chunk->get_file("/Resources/LineRenderingPS.hlsl");

    load(line_vs, "vs_5_0", vs_blob);
    load(line_gs, "gs_5_0", gs_blob);
    load(line_ps, "ps_5_0", ps_blob);

    D3D12_INPUT_ELEMENT_DESC line_input_element_desc[] = {
        {"POSITION", 0, DXGI_FORMAT_R32G32B32A32_FLOAT, 0, 0, D3D12_INPUT_CLASSIFICATION_PER_VERTEX_DATA, 0},
        {"COLOR", 0, DXGI_FORMAT_R32G32B32A32_FLOAT, 0, 16, D3D12_INPUT_CLASSIFICATION_PER_VERTEX_DATA, 0}
    };

    D3D12_GRAPHICS_PIPELINE_STATE_DESC line_pso_desc{};
    line_pso_desc.pRootSignature = m_d3d12_line_root_signature.Get();
    line_pso_desc.VS = CD3DX12_SHADER_BYTECODE(vs_blob.Get());
    line_pso_desc.GS = CD3DX12_SHADER_BYTECODE(gs_blob.Get());
    line_pso_desc.PS = CD3DX12_SHADER_BYTECODE(ps_blob.Get());
    line_pso_desc.InputLayout = { line_input_element_desc, _countof(line_input_element_desc) };
    line_pso_desc.RasterizerState = rasterizer_desc;
    line_pso_desc.DepthStencilState = depth_stencil_desc;
    line_pso_desc.DSVFormat = DXGI_FORMAT_D32_FLOAT;
    line_pso_desc.BlendState = blend_desc;
    line_pso_desc.SampleMask = UINT_MAX;
    line_pso_desc.PrimitiveTopologyType = D3D12_PRIMITIVE_TOPOLOGY_TYPE_LINE;
    line_pso_desc.NumRenderTargets = swap_chain_desc.BufferCount;
    for (u32 i = 0; i < swap_chain_desc.BufferCount; ++i) {
        line_pso_desc.RTVFormats[i] = swap_chain_desc.BufferDesc.Format;
    }
    line_pso_desc.SampleDesc.Count = 1;

    HandleResult(d3dmodule->m_d3d12_device->CreateGraphicsPipelineState(
        &line_pso_desc,
        IID_PPV_ARGS(m_d3d12_line_pipeline_state.GetAddressOf())
    ));

    line_pso_desc.RasterizerState.FillMode = D3D12_FILL_MODE_WIREFRAME;

    HandleResult(d3dmodule->m_d3d12_device->CreateGraphicsPipelineState(
        &line_pso_desc,
        IID_PPV_ARGS(m_d3d12_line_pipeline_state_wireframe.GetAddressOf())
    ));

    // ViewProj Constant Buffer
    D3D12_HEAP_PROPERTIES heap_properties{};
    heap_properties.Type = D3D12_HEAP_TYPE_UPLOAD;

    D3D12_RESOURCE_DESC resource_desc{};
    resource_desc.Dimension = D3D12_RESOURCE_DIMENSION_BUFFER;
    resource_desc.Width = sizeof(ViewProj12);
    resource_desc.Height = 1;
    resource_desc.DepthOrArraySize = 1;
    resource_desc.MipLevels = 1;
    resource_desc.Format = DXGI_FORMAT_UNKNOWN;
    resource_desc.SampleDesc.Count = 1;
    resource_desc.Layout = D3D12_TEXTURE_LAYOUT_ROW_MAJOR;

    HandleResult(d3dmodule->m_d3d12_device->CreateCommittedResource(
        &heap_properties,
        D3D12_HEAP_FLAG_NONE,
        &resource_desc,
        D3D12_RESOURCE_STATE_GENERIC_READ,
        nullptr,
        IID_PPV_ARGS(m_d3d12_viewproj_buffer.GetAddressOf())
    ));

    // Instance Buffer
    resource_desc.Width = sizeof(Instance) * MAX_INSTANCES;

    HandleResult(d3dmodule->m_d3d12_device->CreateCommittedResource(
        &heap_properties,
        D3D12_HEAP_FLAG_NONE,
        &resource_desc,
        D3D12_RESOURCE_STATE_GENERIC_READ,
        nullptr,
        IID_PPV_ARGS(m_d3d12_transform_buffer.GetAddressOf())
    ));
    HandleResult(d3dmodule->m_d3d12_device->CreateCommittedResource(
        &heap_properties,
        D3D12_HEAP_FLAG_NONE,
        &resource_desc,
        D3D12_RESOURCE_STATE_GENERIC_READ,
        nullptr,
        IID_PPV_ARGS(m_d3d12_htop_transform_buffer.GetAddressOf())
    ));
    HandleResult(d3dmodule->m_d3d12_device->CreateCommittedResource(
        &heap_properties,
        D3D12_HEAP_FLAG_NONE,
        &resource_desc,
        D3D12_RESOURCE_STATE_GENERIC_READ,
        nullptr,
        IID_PPV_ARGS(m_d3d12_hbottom_transform_buffer.GetAddressOf())
    ));

    // Line Params Constant Buffer
    resource_desc.Width = sizeof(LineParams);

    HandleResult(d3dmodule->m_d3d12_device->CreateCommittedResource(
        &heap_properties,
        D3D12_HEAP_FLAG_NONE,
        &resource_desc,
        D3D12_RESOURCE_STATE_GENERIC_READ,
        nullptr,
        IID_PPV_ARGS(m_d3d12_line_params_buffer.GetAddressOf())
    ));

    // Line Vertex Buffer
    resource_desc.Width = sizeof(LineVertex) * MAX_LINES * 2; // 2 vertices per line

    HandleResult(d3dmodule->m_d3d12_device->CreateCommittedResource(
        &heap_properties,
        D3D12_HEAP_FLAG_NONE,
        &resource_desc,
        D3D12_RESOURCE_STATE_GENERIC_READ,
        nullptr,
        IID_PPV_ARGS(m_d3d12_line_vertex_buffer.GetAddressOf())
    ));

    // Create Views
    m_d3d12_transform_buffer_view.BufferLocation = m_d3d12_transform_buffer->GetGPUVirtualAddress();
    m_d3d12_transform_buffer_view.SizeInBytes = sizeof(Instance) * MAX_INSTANCES;
    m_d3d12_transform_buffer_view.StrideInBytes = sizeof(Instance);

    m_d3d12_htop_transform_buffer_view.BufferLocation = m_d3d12_htop_transform_buffer->GetGPUVirtualAddress();
    m_d3d12_htop_transform_buffer_view.SizeInBytes = sizeof(Instance) * MAX_INSTANCES;
    m_d3d12_htop_transform_buffer_view.StrideInBytes = sizeof(Instance);

    m_d3d12_hbottom_transform_buffer_view.BufferLocation = m_d3d12_hbottom_transform_buffer->GetGPUVirtualAddress();
    m_d3d12_hbottom_transform_buffer_view.SizeInBytes = sizeof(Instance) * MAX_INSTANCES;
    m_d3d12_hbottom_transform_buffer_view.StrideInBytes = sizeof(Instance);

    m_d3d12_line_vertex_buffer_view.BufferLocation = m_d3d12_line_vertex_buffer->GetGPUVirtualAddress();
    m_d3d12_line_vertex_buffer_view.SizeInBytes = sizeof(LineVertex) * MAX_LINES * 2;
    m_d3d12_line_vertex_buffer_view.StrideInBytes = sizeof(LineVertex);

    const MtSize viewport_size = {
        swap_chain_desc.BufferDesc.Width,
        swap_chain_desc.BufferDesc.Height
    };
    m_d3d12_viewport = CD3DX12_VIEWPORT(0.0f, 0.0f, (float)viewport_size.x, (float)viewport_size.y);
    m_d3d12_scissor_rect = CD3DX12_RECT(0, 0, viewport_size.x, viewport_size.y);

    m_is_initialized = true;
}

PrimitiveRenderingModule::MeshHandle PrimitiveRenderingModule::generate_mesh_handle() {
    return m_next_mesh_handle++;
}

PrimitiveRenderingModule::CpuMesh PrimitiveRenderingModule::load_mesh(const std::string& path) {
    const auto do_load = [](std::istream& stream) {
        CpuMesh mesh;

        tinyobj::attrib_t attrib;
        std::vector<tinyobj::shape_t> shapes;
        std::string warn, err;

        if (!tinyobj::LoadObj(&attrib, &shapes, nullptr, &warn, &err, &stream)) {
            dlog::error("Failed to load obj file: {}", err);
        }

        for (const auto& shape : shapes) {
            for (const auto& index : shape.mesh.indices) {
                mesh.Vertices.emplace_back(
                    attrib.vertices[3 * index.vertex_index + 0],
                    attrib.vertices[3 * index.vertex_index + 1],
                    attrib.vertices[3 * index.vertex_index + 2],
                    1.0f
                );
                mesh.Indices.push_back((u32)mesh.Indices.size());
            }
        }

        return mesh;
    };

    // Load from chunk
    if (path.starts_with("chunk:")) {
        const auto& chunk_module = NativePluginFramework::get_module<ChunkModule>();
        const auto& chunk = chunk_module->request_chunk("Default");
        const auto& sphere = chunk->get_file(path.substr(6));

        std::istringstream obj_stream{ std::string{(const char*)sphere->Contents.data(), sphere->size()} };
        return do_load(obj_stream);
    }

    // Load from disk
    std::ifstream stream{ path };
    return do_load(stream);
}

void PrimitiveRenderingModule::load_mesh_d3d11(ID3D11Device* device, const std::string& path, Mesh11& out) {
    load_mesh_d3d11(device, load_mesh(path), out);
}

void PrimitiveRenderingModule::load_mesh_d3d12(ID3D12Device* device, const std::string& path, Mesh12& out) {
    load_mesh_d3d12(device, load_mesh(path), out);
}

void PrimitiveRenderingModule::load_mesh_d3d11(ID3D11Device* device, const CpuMesh& mesh, Mesh11& out) {
    out.IndexCount = (u32)mesh.Indices.size();

    D3D11_BUFFER_DESC bd{};
    D3D11_SUBRESOURCE_DATA sd{};

    bd.ByteWidth = sizeof(Vertex) * (u32)mesh.Vertices.size();
    bd.Usage = D3D11_USAGE_DEFAULT;
    bd.BindFlags = D3D11_BIND_VERTEX_BUFFER;
    bd.CPUAccessFlags = 0;
    bd.StructureByteStride = sizeof(Vertex);

    sd.pSysMem = mesh.Vertices.data();

    HandleResult(device->CreateBuffer(&bd, &sd, out.VertexBuffer.GetAddressOf()));

    bd.ByteWidth = sizeof(u32) * (u32)mesh.Indices.size();
    bd.Usage = D3D11_USAGE_DEFAULT;
    bd.BindFlags = D3D11_BIND_INDEX_BUFFER;
    bd.CPUAccessFlags = 0;
    bd.StructureByteStride = sizeof(u32);

    sd.pSysMem = mesh.Indices.data();

    HandleResult(device->CreateBuffer(&bd, &sd, out.IndexBuffer.GetAddressOf()));
}

void PrimitiveRenderingModule::load_mesh_d3d12(ID3D12Device* device, const CpuMesh& mesh, Mesh12& out) {
    out.IndexCount = (u32)mesh.Indices.size();

    D3D12_HEAP_PROPERTIES heap_properties{};
    heap_properties.Type = D3D12_HEAP_TYPE_UPLOAD;

    D3D12_RESOURCE_DESC resource_desc{};
    resource_desc.Dimension = D3D12_RESOURCE_DIMENSION_BUFFER;
    resource_desc.Width = sizeof(Vertex) * mesh.Vertices.size();
    resource_desc.Height = 1;
    resource_desc.DepthOrArraySize = 1;
    resource_desc.MipLevels = 1;
    resource_desc.SampleDesc.Count = 1;
    resource_desc.Layout = D3D12_TEXTURE_LAYOUT_ROW_MAJOR;

    HandleResult(device->CreateCommittedResource(
        &heap_properties,
        D3D12_HEAP_FLAG_NONE,
        &resource_desc,
        D3D12_RESOURCE_STATE_GENERIC_READ,
        nullptr,
        IID_PPV_ARGS(out.VertexBuffer.GetAddressOf())
    ));

    Vertex* vertex_data = nullptr;
    HandleResult(out.VertexBuffer->Map(0, nullptr, (void**)&vertex_data));
    std::memcpy(vertex_data, mesh.Vertices.data(), sizeof(Vertex) * mesh.Vertices.size());
    out.VertexBuffer->Unmap(0, nullptr);

    resource_desc.Width = sizeof(u32) * mesh.Indices.size();

    HandleResult(device->CreateCommittedResource(
        &heap_properties,
        D3D12_HEAP_FLAG_NONE,
        &resource_desc,
        D3D12_RESOURCE_STATE_GENERIC_READ,
        nullptr,
        IID_PPV_ARGS(out.IndexBuffer.GetAddressOf())
    ));

    u32* index_data = nullptr;
    HandleResult(out.IndexBuffer->Map(0, nullptr, (void**)&index_data));
    std::memcpy(index_data, mesh.Indices.data(), sizeof(u32) * mesh.Indices.size());
    out.IndexBuffer->Unmap(0, nullptr);

    out.VertexBufferView.BufferLocation = out.VertexBuffer->GetGPUVirtualAddress();
    out.VertexBufferView.SizeInBytes = sizeof(Vertex) * (u32)mesh.Vertices.size();
    out.VertexBufferView.StrideInBytes = sizeof(Vertex);

    out.IndexBufferView.BufferLocation = out.IndexBuffer->GetGPUVirtualAddress();
    out.IndexBufferView.SizeInBytes = sizeof(u32) * (u32)mesh.Indices.size();
    out.IndexBufferView.Format = DXGI_FORMAT_R32_UINT;
}

PrimitiveRenderingModule::MeshHandle PrimitiveRenderingModule::register_mesh(CpuMesh&& mesh) {
    const auto& self = NativePluginFramework::get_module<PrimitiveRenderingModule>();

    const auto handle = self->generate_mesh_handle();
    self->m_queued_meshes.emplace_back(handle, std::move(mesh));

    return handle;
}

PrimitiveRenderingModule::MeshHandle PrimitiveRenderingModule::supply_mesh(const CustomMesh* mesh) {
    CpuMesh cpu_mesh{
        .Vertices = { mesh->Vertices, mesh->Vertices + mesh->VertexCount },
        .Indices = { mesh->Indices, mesh->Indices + mesh->IndexCount }
    };

    return register_mesh(std::move(cpu_mesh));
}

PrimitiveRenderingModule::MeshHandle PrimitiveRenderingModule::supply_mesh(const char* path) {
    return register_mesh(load_mesh(path));
}
