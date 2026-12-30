using SharpPluginLoader.Core.Memory;
using SharpPluginLoader.Core.UI.Objects;

namespace SharpPluginLoader.Core.UI.Instances;

/// <summary>
/// Represents an instance of the cGUIInstAnimation class. This is the type of instance that contains
/// the texts, textures, etc. of a window.
/// </summary>
public class GuiAnimation : GuiNull
{
    public GuiAnimation(nint instance) : base(instance) { }
    public GuiAnimation() { }

    /// <summary>
    /// The current frame of the animation.
    /// </summary>
    public float CurrentFrame => Get<float>(0x1A0);

    /// <summary>
    /// The speed of the animation.
    /// </summary>
    public ref float Speed => ref GetRef<float>(0x1AC);

    /// <summary>
    /// The root of this instance's object tree. Actual type is cGUIObjRoot.
    /// </summary>
    public GuiRoot? Root => GetObject<GuiRoot>(0x1C0);

    /// <summary>
    /// Finds an object in this instance by its name.
    /// </summary>
    /// <param name="name">The name of the object to find.</param>
    /// <returns>The object, or <see langword="null"/> if it wasn't found.</returns>
    /// <remarks>
    /// This function is a shortcut for <code>anim.Root.FindObject(...)</code>
    /// </remarks>
    public GuiObject? FindObject(string name) => FindObject<GuiObject>(name);

    /// <inheritdoc cref="FindObject(string)"/>
    /// <typeparam name="T">The type of the object, e.g. <see cref="GuiMessage"/>.</typeparam>
    /// <returns>The object, or <see langword="null"/> if it wasn't found.</returns>
    public unsafe T? FindObject<T>(string name) where T : GuiObject, new()
    {
        var root = Get<nint>(0x1C0);
        if (root == 0)
            return null;

        var obj = FindObjectFunc.Invoke(root, name);
        return obj != 0 ? new T { Instance = obj } : null;
    }


    private static readonly NativeFunction<nint, string, nint> FindObjectFunc
        = new(AddressRepository.Get("GuiAnimation:FindObject"));
}
