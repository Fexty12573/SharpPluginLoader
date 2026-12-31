using System.Runtime.InteropServices;
using SharpPluginLoader.Core.Entities;
using SharpPluginLoader.Core.Memory;
using SharpPluginLoader.Core.Resources;

namespace SharpPluginLoader.Core;

/// <summary>
/// Plays the sounds of an <see cref="EpvSoundParam"/> for the effects that are created with
/// <see cref="Entity.CreateEffect(EffectProvider, uint, uint, EffectSoundContainer?)"/>.
/// </summary>
/// <remarks>
/// The game finds the sound of an effect by its group and id, in the sound list of the entity's own EPV.
/// </remarks>
public sealed class EffectSoundContainer : NativeWrapper, IDisposable
{
    // cpMhEffect has the same object for each of its two EPVs: the rEpvSoundParam, a cWwiseContainer and a cWwiseEpvMaterial.
    private const int Size = 0x198;
    private const int ContainerOffset = 0x8;
    private const int MaterialOffset = 0x180;

    private bool _disposed;

    /// <summary>
    /// Creates a container that plays the given sounds.
    /// </summary>
    /// <param name="sounds">The sounds. The container keeps the resource loaded.</param>
    public unsafe EffectSoundContainer(EpvSoundParam sounds)
    {
        Instance = (nint)NativeMemory.AlignedAlloc(Size, 0x10);
        NativeMemory.Clear((void*)Instance, Size);

        MtDti.Find("cWwiseContainer")!.Instantiate(GetInlineObject<MtObject>(ContainerOffset));
        MtDti.Find("cWwiseEpvMaterial")!.Instantiate(GetInlineObject<MtObject>(MaterialOffset));

        SetSoundParamFunc.Invoke(Instance, sounds.Instance);
    }

    /// <summary>
    /// The sounds that this container plays.
    /// </summary>
    public EpvSoundParam Sounds => new MtObject(Handle).GetObject<EpvSoundParam>(0x0)!;

    /// <summary>
    /// The native container, which is gone after <see cref="Dispose"/>.
    /// </summary>
    internal nint Handle
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return Instance;
        }
    }

    /// <summary>
    /// Releases the container and its reference to the sounds.
    /// </summary>
    public unsafe void Dispose()
    {
        if (_disposed)
            return;

        var sounds = Sounds;
        _disposed = true;

        // The container still uses the sounds while it is destroyed.
        GetInlineObject<MtObject>(ContainerOffset).Destroy(false);
        sounds.Release();
        NativeMemory.AlignedFree((void*)Instance);
    }

    private static readonly NativeAction<nint, nint> SetSoundParamFunc
        = new(AddressRepository.Get("EffectSoundContainer:SetSoundParam"));
}
