namespace SharpPluginLoader.Core.Resources;

/// <summary>
/// Represents an instance of the rEpvSoundParam class (an .epvsp file).
/// </summary>
public class EpvSoundParam : Resource
{
    public EpvSoundParam(nint instance) : base(instance) { }
    public EpvSoundParam() { }

    /// <summary>
    /// The sound container (.wwct) that the requests refer to.
    /// </summary>
    public Resource? WwiseContainer => GetObject<Resource>(0xB0);

    /// <summary>
    /// The sounds of the effects.
    /// </summary>
    public MtArray<EpvSoundRequest> Requests => GetInlineObject<MtArray<EpvSoundRequest>>(0xB8);
}

/// <summary>
/// Represents an instance of the cEpvSoundParam::RequestData class.
/// </summary>
public class EpvSoundRequest : MtObject
{
    public EpvSoundRequest(nint instance) : base(instance) { }
    public EpvSoundRequest() { }

    /// <summary>
    /// The index of the event list (.wwev) in the sound container.
    /// </summary>
    public ref int EventListIndex => ref GetRef<int>(0x8);

    /// <summary>
    /// The id of the request in the event list that is played when the effect starts, or -1.
    /// </summary>
    /// <remarks>The game ignores <see cref="EndRequestId"/> as well if this is -1.</remarks>
    public ref int RequestId => ref GetRef<int>(0xC);

    /// <summary>
    /// The id of the request in the event list that is played when the effect ends, or -1.
    /// </summary>
    public ref int EndRequestId => ref GetRef<int>(0x10);

    /// <summary>
    /// The group of the effect in the EPV.
    /// </summary>
    public ref uint GroupId => ref GetRef<uint>(0x14);

    /// <summary>
    /// The id of the effect in the EPV.
    /// </summary>
    public ref uint EffectId => ref GetRef<uint>(0x18);
}
