namespace SharpPluginLoader.Core.Rendering;

/// <summary>
/// Represents a texture handle that can be passed to ImGui.
/// </summary>
/// <param name="handle">The handle</param>
/// <remarks>
/// You should generally not have to create instances of this struct yourself.
/// Use <see cref="Renderer.LoadTexture"/> to load a texture and get a handle.
/// <para/>
/// If for some reason you <i>do</i> need to create a handle manually, the handle should be:
/// <list type="bullet">
/// <item>For D3D11: A <c>ID3D11ShaderResourceView*</c></item>
/// <item>For D3D12: A <c>D3D12_GPU_DESCRIPTOR_HANDLE</c></item>
/// </list>
/// </remarks>
public class TextureHandle(nint handle) : IEquatable<TextureHandle>, IDisposable
{
    private readonly nint _handle = handle;

    public static implicit operator nint(TextureHandle handle) => handle._handle;

    #region Equality Operators

    public bool Equals(TextureHandle? other) => other is not null && _handle == other._handle;
    public override bool Equals(object? obj) => Equals(obj as TextureHandle);

    public static bool operator ==(TextureHandle? left, TextureHandle? right)
    {
        if (left is null)
            return right is null;

        return left.Equals(right);
    }
    public static bool operator !=(TextureHandle? left, TextureHandle? right) => !(left == right);

    #endregion

    public override int GetHashCode() => _handle.GetHashCode();

    private void ReleaseUnmanagedResources()
    {
        InternalCalls.UnloadTexture(_handle);
    }

    public void Dispose()
    {
        ReleaseUnmanagedResources();
        GC.SuppressFinalize(this);
    }

    ~TextureHandle()
    {
        ReleaseUnmanagedResources();
    }
}
