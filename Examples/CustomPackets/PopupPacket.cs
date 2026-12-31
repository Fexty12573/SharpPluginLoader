using SharpPluginLoader.Core.Networking;

namespace CustomPackets;

[CustomPacket("CustomPackets.Popup")]
public class PopupPacket : CustomPacket
{
    public string Message { get; set; } = "";
}
