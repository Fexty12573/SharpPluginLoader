# Installation
## Windows
The mod is based on .NET 11. You will need to install the [.NET 11.0 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/11.0/runtime) to use it.
Grab the x64 Desktop Runtime and install it.

Once you have the .NET runtime installed you can grab the latest release from the [Releases Page](https://github.com/Fexty12573/SharpPluginLoader/releases).
Extract the contents of the archive into the game's root directory (where `MonsterHunterWorld.exe` is located).

If you installed everything correctly you should now find `winmm.dll` in the same directory as `MonsterHunterWorld.exe`, and a `CSharp` directory in `nativePC\plugins`.

If you're running the game _without_ Steam and it's immediately closing on startup, you should try adding `MonsterHunterWorld.exe` as a Non-Steam Game and launching it through Steam. Steam affects the order in which `winmm.dll` gets loaded by injecting `GameOverlayRenderer64.dll` into the process. This happens whether you have the Steam Overlay enabled or not.

## Linux (Proton/Wine)
As of version 0.0.7.2, SPL officially supports Linux through Proton/Wine. Below are the steps to install and run SPL on Linux.

1. Download the x64 installer for [.NET Desktop Runtime 11](https://dotnet.microsoft.com/en-us/download/dotnet/11.0#:~:text=The-,.NET%20Desktop%20Runtime)
2. Run the installer via [protontricks](https://github.com/Matoking/protontricks):
```bash
protontricks-launch --appid 582010 path/to/windowsdesktop-runtime-11.x.x-win-x64.exe
```
3. Install  Direct 3D Shader Compiler using protontricks:
```bash
protontricks 582010 d3dcompiler_47
```
4. Download the latest linux release of SPL (`SharpPluginLoader-<version>-linux.zip`) from the [Releases Page](https://github.com/Fexty12573/SharpPluginLoader/releases) and extract it into the game's root directory. After doing so you should have a `ucrtbase.dll` file in the same directory as `MonsterHunterWorld.exe`.
5. Set the Steam launch options for MHW as follows:
```bash
# Use this for SPL only
WINEDLLOVERRIDES="ucrtbase=n,b" %command%

# Or this for SPL together with Stracker's Loader
WINEDLLOVERRIDES="ucrtbase,dinput8=n,b" %command%
```

If the game fails to start, even with the dependencies above correctly installed, check your environment for `DOTNET_ROOT`. It may be set by your package manager. For example, on Gentoo with `eselect dotnet`. You can unset it in your Steam launch options like so:
```bash
# Unset DOTNET_ROOT to avoid conflict with native dotnet and dotnet installed in the Wine prefix.
DOTNET_ROOT= WINEDLLOVERRIDES="ucrtbase,dinput8=n,b" %command%
```

## Usage
### Config
SPL configuration is stored in `loader-config.json` in the same directory as `MonsterHunterWorld.exe`. It will be automatically generated when using SPL.

The `SPL` section contains the loader's UI settings. Set `Viewports` to `true` to allow ImGui windows to be dragged out of the game window.

### Menu
Press `F9` to access the SPL menu in-game. Plugins may add various UI in this menu.

### Plugins
Any C# plugins will be placed directly into the `CSharp` directory. The plugin loader will automatically load all DLLs in this directory.
Subdirectories are also supported, so you can organize your plugins however you want.

> [!NOTE]
> Putting plugins inside the `nativePC\plugins\CSharp\Loader` directory will **not** work. The plugin loader will not load them.
> See [below](#directory-structure-examples) for an example of a valid directory structure.

Once you have all your plugins installed you can simply start the game. The plugin loader will automatically load all plugins.
Depending on the plugins you have installed you might also see an overlay/UI appear on the screen.

### Directory Structure Examples
```
<Root game directory>
└── winmm.dll/ucrtbase.dll
└── nativePC
    └── plugins
        └── CSharp
            ├── Plugin1
            │   └── Plugin1.dll
            ├── Plugin2
            │   └── Plugin2.dll
            └── Plugin3.dll
```
Conversely, the following is **not** valid, as `Plugin1.dll` is inside the `Loader` directory. The plugin loader will not load it.
```
<Root game directory>
└── winmm.dll/ucrtbase.dll
└── nativePC
    └── plugins
        └── CSharp
            └── Loader
                └── Plugin1.dll
```
