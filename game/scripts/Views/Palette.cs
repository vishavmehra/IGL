using Godot;

namespace IGL.Game.Views;

/// <summary>Colours from assets.md 5.3. Pair colour with shape or text; never colour alone.</summary>
public static class Palette
{
    public static readonly Color Navy = Color.Color8(0x0B, 0x15, 0x30);        // background
    public static readonly Color ZoneOutline = Color.Color8(0x2A, 0x3A, 0x66); // zone fills and edges
    public static readonly Color CloudWhite = Color.Color8(0xF2, 0xF6, 0xFF);  // labels, text
    public static readonly Color SkyBlue = Color.Color8(0x3B, 0xA4, 0xFF);     // friendly, PTT active
    public static readonly Color SignalRed = Color.Color8(0xFF, 0x4D, 0x5A);   // enemy, wrong
    public static readonly Color Gold = Color.Color8(0xFF, 0xC8, 0x45);        // score, titles
    public static readonly Color Mint = Color.Color8(0x3D, 0xDC, 0x97);        // correct
}
