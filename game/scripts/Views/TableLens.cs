using Godot;
using IGL.Game.Stage;

namespace IGL.Game.Views;

/// <summary>
/// A soft-edged close look at one place on the real table: a second camera in the same 3D world,
/// so the island, the light and the pieces are exactly the ones played on.
/// </summary>
public sealed partial class TableLens : TextureRect
{
    private const string Feather = """
        shader_type canvas_item;
        void fragment() {
            float r = length((UV - 0.5) * 2.0);
            COLOR.rgb *= mix(1.0, 0.4, smoothstep(0.3, 0.85, r));
            COLOR.a *= 1.0 - smoothstep(0.55, 0.98, r);
        }
        """;

    private readonly SubViewport _view = new() { Msaa3D = Viewport.Msaa.Msaa4X };

    public TableLens(Vector3 target, float distance, Vector2 size)
    {
        Size = size;
        ShowBehindParent = true;
        MouseFilter = MouseFilterEnum.Ignore;
        Material = new ShaderMaterial { Shader = new Shader { Code = Feather } };
        _view.Size = (Vector2I)size;
        var back = new Vector3(0, Mathf.Sin(0.66f), Mathf.Cos(0.66f));
        var camera = new Camera3D { Fov = 26, Current = true };
        camera.Transform = new Transform3D(Basis.Identity, target + (back * distance)).LookingAt(target, Vector3.Up);
        _view.AddChild(camera);
        AddChild(_view);
        Texture = _view.GetTexture();
        Live(false);
    }

    /// <summary>Renders only while its screen is up.</summary>
    public void Live(bool on) =>
        _view.RenderTargetUpdateMode = on ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;
}
