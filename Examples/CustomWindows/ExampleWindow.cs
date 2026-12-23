using SharpPluginLoader.Core;
using SharpPluginLoader.Core.UI;
using SharpPluginLoader.Core.UI.Instances;
using SharpPluginLoader.Core.UI.Objects;

namespace CustomWindows;

[CustomWindow(@"ui\custom_windows\example", BlocksGameInput = true)]
public class ExampleWindow : CustomWindow
{
    private GuiMessage? _title;
    private GuiMessage? _text;
    private int _timesOpened;

    protected override void OnLoad(Window window)
    {
        var list = window.FindInstance<GuiButtonList>("btnlist_main");
        Log.Info($"[CustomWindows] Loaded, the list has {list?.ButtonCount} buttons");

        var content = window.FindInstance<GuiAnimation>("a_window");
        _title = content?.FindObject<GuiMessage>("msg_title");
        _text = content?.FindObject<GuiMessage>("msg_text");

        _title?.SetText("Custom Window");

        var index = 1;
        foreach (var button in list?.Buttons ?? [])
            button.FindObject<GuiMessage>("msg_txt")?.SetText($"Button {index++}");
    }

    protected override void OnOpen()
    {
        Log.Info("[CustomWindows] Opening");
        _text?.SetText($"Opened {++_timesOpened} time(s)");
    }

    protected override void OnCancel(GuiInput input)
    {
        Log.Info("[CustomWindows] Cancelled");
        Close();
    }

    protected override void OnDecide(GuiInput input, int index)
    {
        Log.Info($"[CustomWindows] Button {index + 1} was pressed");

        if (index == 2)
            Close();
        else
            _text?.SetText($"You pressed button {index + 1}");
    }
}
