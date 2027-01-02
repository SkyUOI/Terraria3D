using Godot;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Vanilla Projectile 447 (Saucer Deathray, AI_079): a vertical column attached below the
/// Martian Saucer. Lasts 240 ticks (4 seconds) and damages the player while they overlap it.
/// </summary>
public partial class MartianDeathrayHazard : Node3D
{
    public string SpriteName => "Projectile_447";
    public int Damage { get; set; } = 50;
    public float LifetimeSeconds { get; set; } = 4f;
    public float Age { get; private set; }
    public float BeamHeight { get; private set; } = 9f;
    public Boss? OwnerBoss { get; set; }
    public Player? TargetPlayer { get; set; }

    private MeshInstance3D? _beam;
    private MeshInstance3D? _core;
    private OmniLight3D? _light;

    public void OnTargetPlayerDied(Player deadPlayer)
    {
        if (TargetPlayer == deadPlayer)
            TargetPlayer = null;
    }

    public override void _Ready()
    {
        AddToGroup("martian_projectile");
        AddToGroup("hostile_projectile");
        var beamMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.55f, 0.92f, 1f, 0.78f),
            EmissionEnabled = true,
            Emission = new Color(0.55f, 0.92f, 1f),
            EmissionEnergyMultiplier = 4.0f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        };
        _beam = new MeshInstance3D
        {
            Name = "DeathrayBeam",
            Mesh = new CylinderMesh
            {
                TopRadius = 0.34f,
                BottomRadius = 0.48f,
                Height = BeamHeight,
                RadialSegments = 12,
                Rings = 1,
            },
            MaterialOverride = beamMat,
        };
        AddChild(_beam);
        var coreMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.95f, 1f, 1f, 0.95f),
            EmissionEnabled = true,
            Emission = Colors.White,
            EmissionEnergyMultiplier = 6.0f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        };
        _core = new MeshInstance3D
        {
            Name = "DeathrayCore",
            Mesh = new CylinderMesh
            {
                TopRadius = 0.12f,
                BottomRadius = 0.18f,
                Height = BeamHeight,
                RadialSegments = 8,
                Rings = 1,
            },
            MaterialOverride = coreMat,
        };
        AddChild(_core);
        _light = new OmniLight3D
        {
            LightColor = new Color(0.55f, 0.92f, 1f),
            LightEnergy = 2.4f,
            OmniRange = 7.5f,
            ShadowEnabled = false,
        };
        AddChild(_light);
        if (OwnerBoss != null && GodotObject.IsInstanceValid(OwnerBoss))
            GlobalPosition = OwnerBoss.GlobalPosition + new Vector3(0f, 0.35f, 0f);
        ApplyBeamHeight(BeamHeight);
    }

    private void ApplyBeamHeight(float height)
    {
        BeamHeight = height;
        if (_beam?.Mesh is CylinderMesh beamMesh) beamMesh.Height = height;
        if (_core?.Mesh is CylinderMesh coreMesh) coreMesh.Height = height;
        if (_beam != null) _beam.Position = new Vector3(0f, -height * 0.5f + 0.25f, 0f);
        if (_core != null) _core.Position = new Vector3(0f, -height * 0.5f + 0.25f, 0f);
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        Age += dt;
        if (Age >= LifetimeSeconds)
        {
            QueueFree();
            return;
        }
        if (OwnerBoss != null && (!GodotObject.IsInstanceValid(OwnerBoss) || OwnerBoss.IsDead))
        {
            QueueFree();
            return;
        }
        if (OwnerBoss != null)
            GlobalPosition = OwnerBoss.GlobalPosition + new Vector3(0f, 0.35f, 0f);

        float height = BeamHeight;
        var space = GetWorld3D()?.DirectSpaceState;
        if (space != null)
        {
            var exclude = new Godot.Collections.Array<Rid>();
            if (TargetPlayer != null && GodotObject.IsInstanceValid(TargetPlayer))
                exclude.Add(TargetPlayer.GetRid());
            if (OwnerBoss != null && GodotObject.IsInstanceValid(OwnerBoss))
                exclude.Add(OwnerBoss.GetRid());
            var query = PhysicsRayQueryParameters3D.Create(
                GlobalPosition + Vector3.Up * 0.35f,
                GlobalPosition + Vector3.Down * 18f,
                uint.MaxValue,
                exclude);
            var hit = space.IntersectRay(query);
            if (hit.Count > 0 && hit["collider"].AsGodotObject() is not Entity)
            {
                Vector3 hitPos = hit["position"].AsVector3();
                height = Mathf.Clamp(GlobalPosition.Y + 0.35f - hitPos.Y, 2.5f, 18f);
            }
        }
        else
        {
            height = 9f;
        }
        ApplyBeamHeight(height);

        if (TargetPlayer != null && GodotObject.IsInstanceValid(TargetPlayer) && !TargetPlayer.IsDead)
        {
            Vector3 p = TargetPlayer.GlobalPosition + Vector3.Up * 0.7f;
            Vector3 flat = new(p.X - GlobalPosition.X, 0f, p.Z - GlobalPosition.Z);
            if (flat.Length() <= 1.05f && p.Y <= GlobalPosition.Y + 0.5f &&
                p.Y >= GlobalPosition.Y - height - 0.5f)
            {
                TargetPlayer.TakeDamage(Damage, Vector3.Down, 2.5f, DamageType.Contact,
                    VanillaDeathMessages.ForProjectileKey("SaucerDeathray"));
            }
        }
    }
}
