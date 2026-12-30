using SharpPluginLoader.Core.Memory;
using SharpPluginLoader.Core.UI.Instances;

namespace SharpPluginLoader.Core.UI.Objects;

/// <summary>
/// Represents and instance of the cGUIObjChildAnimationRoot class. Used to import an animation from another GUI file.
/// </summary>
public class GuiChildAnimationRoot : GuiObject
{
    public GuiChildAnimationRoot(nint instance) : base(instance) { }
    public GuiChildAnimationRoot() { }

    /// <summary>
    /// The root object of the animation.
    /// </summary>
    public GuiRoot? Root => GetObject<GuiRoot>(0xF0);

    /// <summary>
    /// The current frame of the animation.
    /// </summary>
    public float Frame => Get<float>(0xF8);
}
