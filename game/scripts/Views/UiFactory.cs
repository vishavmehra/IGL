using Godot;

namespace IGL.Game.Views;

/// <summary>Common controls so every screen reads the same. Uses Godot's default font.</summary>
public static class UiFactory
{
    // Sizes on the 1920x1080 canvas, chosen to read from a booth queue.
    public const int FontSmall = 24;
    public const int FontBody = 32;
    public const int FontTitle = 56;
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
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color ?? Palette.CloudWhite);
        return label;
    }

    /// <summary>A flat rounded panel. Position and Size are the caller's.</summary>
    public static Panel Panel(Color fill, Color? border = null)
    {
        var style = new StyleBoxFlat { BgColor = fill };
        style.SetCornerRadiusAll(8);
        if (border is { } colour)
        {
            style.BorderColor = colour;
            style.SetBorderWidthAll(3);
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
