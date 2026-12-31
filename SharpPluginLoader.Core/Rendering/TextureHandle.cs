namespace SharpPluginLoader.Core.Rendering;

/// <summary>
/// Represents a texture handle that can be passed to ImGui.
/// </summary>
/// <param name="handle">The handle</param>
/// <remarks>
/// You should generally not have to create instances of this struct yourself.
/// Use <see cref="Renderer.LoadTexture"/> to load a texture and get a handle.
/// <para/>
/// Every handle returned by <see cref="Renderer.LoadTexture"/> or <see cref="Resources.Texture.GetTextureHandle"/> must be disposed exactly once.
/// Copies of a handle don't need to be disposed separately.
/// <para/>
/// If for some reason you <i>do</i> need to create a handle manually, the handle should be:
/// <list type="bullet">
/// <item>For D3D11: A <c>ID3D11ShaderResourceView*</c></item>
/// <item>For D3D12: A <c>D3D12_GPU_DESCRIPTOR_HANDLE</c></item>
/// </list>
/// </remarks>
public readonly struct TextureHandle(nint handle) : IEquatable<TextureHandle>, IDisposable
{
    private readonly nint _handle = handle;

    public static implicit operator TextureHandle(nint handle) => new(handle);
    public static implicit operator nint(TextureHandle handle) => handle._handle;

    /// <summary>
    /// An invalid texture handle.
    /// </summary>
    public static TextureHandle Invalid => new(nint.Zero);

    #region Equality Operators

    public override bool Equals(object? obj) => obj is TextureHandle h && Equals(h);
    public bool Equals(TextureHandle other) => _handle == other._handle;

    public static bool operator ==(TextureHandle left, TextureHandle right) => left._handle == right._handle;
    public static bool operator !=(TextureHandle left, TextureHandle right) => left._handle != right._handle;
    public static bool operator ==(TextureHandle left, nint right) => left._handle == right;
    public static bool operator !=(TextureHandle left, nint right) => left._handle != right;
    public static bool operator ==(nint left, TextureHandle right) => left == right._handle;
    public static bool operator !=(nint left, TextureHandle right) => left != right._handle;

    #endregion

    public override int GetHashCode() => _handle.GetHashCode();

    /// <summary>
    /// Releases the handle. The texture is unloaded once all handles to it have been released.
    /// </summary>
    /// <remarks>
    /// Handles in fields of your <see cref="IPlugin"/> class are disposed automatically when the plugin is unloaded.
    /// If you dispose one of them yourself, set the field to <see cref="Invalid"/> afterwards so it isn't disposed twice.
    /// </remarks>
    public void Dispose()
    {
        if (_handle != 0)
            InternalCalls.UnloadTexture(_handle);
    }
}
