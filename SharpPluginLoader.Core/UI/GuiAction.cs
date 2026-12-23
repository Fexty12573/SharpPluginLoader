namespace SharpPluginLoader.Core.UI;

/// <summary>
/// The buttons that windows react to. On the keyboard each of them has a key of
/// its own, e.g. R for <see cref="Triangle"/>.
/// </summary>
public enum GuiAction
{
    Confirm = 0x00,
    Cancel = 0x01,
    L1 = 0x02,
    R1 = 0x03,
    L2 = 0x04,
    R2 = 0x05,
    Left = 0x07,
    Right = 0x08,
    Up = 0x09,
    Down = 0x0A,
    LsLeft = 0x0C,
    LsRight = 0x0D,
    LsUp = 0x0E,
    LsDown = 0x0F,
    RsLeft = 0x11,
    RsRight = 0x12,
    RsUp = 0x13,
    RsDown = 0x14,
    Options = 0x15,
    Share = 0x16,
    L3 = 0x17,
    R3 = 0x18,
    Circle = 0x19,
    Cross = 0x1A,
    Triangle = 0x1B,
    Square = 0x1C,
    None = 0x3D,
}
