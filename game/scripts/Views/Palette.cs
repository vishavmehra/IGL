using Godot;

namespace IGL.Game.Views;

/// <summary>Colours of the sky table (ART direction v1). Pair colour with shape or text; never colour alone.</summary>
public static class Palette
{
    public static readonly Color Navy = Color.Color8(0x0A, 0x10, 0x22);        // ink: surfaces and shadow
    public static readonly Color ZoneOutline = Color.Color8(0x1C, 0x2A, 0x4F); // dusk blue
    public static readonly Color CloudWhite = Color.Color8(0xE9, 0xE4, 0xDA);  // warm cloud, never pure white
    public static readonly Color SkyBlue = Color.Color8(0x3B, 0xA4, 0xFF);     // friendly
    public static readonly Color SignalRed = Color.Color8(0xFF, 0x4D, 0x5A);   // enemy, wrong
    public static readonly Color Gold = Color.Color8(0xFF, 0xC8, 0x45);        // score, titles, your voice
    public static readonly Color Mint = Color.Color8(0x3D, 0xDC, 0x97);        // correct
    public static readonly Color Stone = Color.Color8(0xA7, 0x9F, 0x94);       // lit stone
    public static readonly Color Dim = Color.Color8(0xB4, 0xB6, 0xC4);         // quiet text, still 7:1 on ink
    public static readonly Color Warm = Color.Color8(0xFF, 0xD9, 0xA8);        // the 1 px sun edge
}
