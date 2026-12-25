using Godot;

namespace IGL.Game.Views;

/// <summary>Common controls so every screen reads the same.</summary>
public static class UiFactory
{
    // Sizes on the 1920x1080 canvas, chosen to read from a booth queue.
    public const int FontSmall = ScreenKit.Small;
    public const int FontBody = ScreenKit.Body;
    public const int FontTitle = ScreenKit.Title;
    public const int FontHero = 96;

    public static Label Label(string text, int size = FontBody, Color? color = null)
    {
        var label = new Label
        {
            Text = text,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        label.AddThemeFontOverride("font", ScreenKit.Bold);
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color ?? Palette.CloudWhite);
        return label;
    }

    /// <summary>A flat rounded panel. Position and Size are the caller's.</summary>
    public static Panel Panel(Color fill, Color? border = null)
    {
        var style = new StyleBoxFlat { BgColor = fill, ShadowSize = 16, ShadowColor = new Color(0, 0, 0, 0.35f) };
        style.SetCornerRadiusAll(16);
        if (border is { } colour)
        {
            style.BorderColor = colour;
            style.BorderWidthTop = 1;
        }

        var panel = new Panel { MouseFilter = Control.MouseFilterEnum.Ignore };
        panel.AddThemeStyleboxOverride("panel", style);
        return panel;
    }

    /// <summary>Stretches a control over its parent.</summary>
    public static T FullRect<T>(T control)
        where T : Control
    {
        control.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        return control;
    }
}
