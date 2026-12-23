using SharpPluginLoader.Core;
using SharpPluginLoader.Core.IO;

namespace CustomWindows;

public class Plugin : IPlugin
{
    public string Name => "Custom Windows";
    public string Author => "Fexty";

    private ExampleWindow _window = null!;

    public void OnLoad()
    {
        _window = new ExampleWindow();
    }

    public void OnUpdate(float deltaTime)
    {
        if (!Input.IsPressed(Key.F6))
            return;

        if (_window.IsOpen)
            _window.Close();
        else
            _window.Open();
    }
}
