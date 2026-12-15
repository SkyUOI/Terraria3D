using Godot;

namespace Terraria3D.entities;

/// <summary>
/// Classic Terraria floating 3D combat damage number that pops upward and fades out.
/// </summary>
public partial class FloatingDamageText : Label3D
{
    private float _age;
    private const float Lifetime = 0.78f;
    private Vector3 _velocity;

    public static void Spawn(Node? parent, Vector3 worldPos, int damage, bool isPlayerHit = false)
    {
        if (!GameSettings.ShowDamage || parent == null || damage <= 0) return;
        var lbl = new FloatingDamageText
        {
            Position = worldPos + new Vector3((float)GD.RandRange(-0.25, 0.25), 0.75f, (float)GD.RandRange(-0.25, 0.25)),
            Text = damage.ToString(),
            Font = ui.TerrariaUiKit.CombatFont,
            FontSize = isPlayerHit ? 46 : 42,
            OutlineSize = 10,
            Modulate = isPlayerHit ? new Color(1f, 0.24f, 0.24f, 1f) : new Color(1f, 0.54f, 0.16f, 1f),
            OutlineModulate = Colors.Black,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
            PixelSize = 0.011f,
            _velocity = new Vector3((float)GD.RandRange(-0.45, 0.45), 2.15f, (float)GD.RandRange(-0.45, 0.45)),
        };
        parent.AddChild(lbl);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _age += dt;
        if (_age >= Lifetime)
        {
            QueueFree();
            return;
        }
        Position += _velocity * dt;
        _velocity.Y -= 3.2f * dt;
        float alpha = 1f - Mathf.SmoothStep(0.45f, 1f, _age / Lifetime);
        var c = Modulate;
        Modulate = new Color(c.R, c.G, c.B, alpha);
    }
}
