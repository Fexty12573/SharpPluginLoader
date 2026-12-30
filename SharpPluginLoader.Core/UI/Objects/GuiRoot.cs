using SharpPluginLoader.Core.Memory;
using SharpPluginLoader.Core.UI.Instances;

namespace SharpPluginLoader.Core.UI.Objects;

/// <summary>
/// Represents an instance of the cGUIObjRoot class, always used as the root of an animation/object tree.
/// </summary>
public class GuiRoot : GuiObject
{
    public GuiRoot(nint instance) : base(instance) { }
    public GuiRoot() { }

    /// <summary>
    /// Finds an object in this root by its name.
    /// </summary>
    /// <param name="name">The name of the object to find.</param>
    /// <returns>The object, or <see langword="null"/> if it wasn't found.</returns>
    public GuiObject? FindObject(string name) => FindObject<GuiObject>(name);

    /// <inheritdoc cref="FindObject(string)"/>
    /// <typeparam name="T">The type of the object, e.g. <see cref="GuiMessage"/>.</typeparam>
    /// <returns>The object, or <see langword="null"/> if it wasn't found.</returns>
    public unsafe T? FindObject<T>(string name) where T : GuiObject, new()
    {
        var obj = FindObjectFunc.Invoke(Instance, name);
        return obj != 0 ? new T { Instance = obj } : null;
    }

    private static readonly NativeFunction<nint, string, nint> FindObjectFunc
        = new(AddressRepository.Get("GuiAnimation:FindObject"));
}
