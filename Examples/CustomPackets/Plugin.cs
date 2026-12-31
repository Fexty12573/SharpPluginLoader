using SharpPluginLoader.Core;
using SharpPluginLoader.Core.IO;
using SharpPluginLoader.Core.Networking;

namespace CustomPackets;

public class Plugin : IPlugin
{
    public string Name => "CustomPackets";
    public string Author => "Fexty";

    public void OnLoad()
    {
        Network.RegisterHandler<PopupPacket>((packet, sender) =>
        {
            Log.Info($"[CustomPackets] Got a popup from player {sender.MemberIndex}");
            Gui.DisplayPopup(packet.Message, TimeSpan.FromMilliseconds(100));
        });
    }

    public void OnUpdate(float deltaTime)
    {
        if (Input.IsDown(Key.LeftControl) && Input.IsPressed(Key.P))
            new PopupPacket { Message = "Shidded farded and camed" }.Send();
    }
}
