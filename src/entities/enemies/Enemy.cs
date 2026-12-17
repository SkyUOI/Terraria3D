using Godot;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Concrete enemy class. Individual enemy types (Slime, Zombie, etc.) are
/// defined in <see cref="EntityRegistry"/> and share this single class.
/// The <c>TypeId</c> export determines which registry entry to use.
/// Different visuals come from different .tscn files, not different C# classes.
/// </summary>
public partial class Enemy : Entity
{
    public override void _Ready()
    {
        base._Ready();

        // Add to "enemy" group for easy scene-wide queries
        AddToGroup("enemy");
        ApplySlimeTint();
        ApplyEnemySprite();
    }

    private void ApplyEnemySprite()
    {
        var hd = GetNodeOrNull<Hd2dSprite>("Hd2dSprite");
        if (hd == null) return;
        bool goblin = TypeId.StartsWith("Goblin", System.StringComparison.Ordinal);
        (string sprite, int frames, float pixelSize)? visual = TypeId switch
        {
            "GoblinThief" => ("NPC_27", 16, 0.041f),
            "GoblinWarrior" => ("NPC_28", 16, 0.041f),
            "GoblinArcher" => ("NPC_111", 21, 0.041f),
            "GoblinSorcerer" => ("NPC_29", 3, 0.041f),
            "GoblinSummoner" => ("NPC_471", 20, 0.041f),
            "GoblinScout" => ("NPC_73", 16, 0.041f),
            "GoblinPeon" => ("NPC_26", 16, 0.041f),
            "Vampire" => ("NPC_159", 15, 0.041f),
            "Frankenstein" => ("NPC_162", 15, 0.041f),
            "SwampThing" => ("NPC_166", 13, 0.041f),
            "Eyezor" => ("NPC_251", 3, 0.044f),
            "Reaper" => ("NPC_253", 3, 0.044f),
            "Butcher" => ("NPC_460", 16, 0.036f),
            "CreatureFromTheDeep" => ("NPC_461", 21, 0.037f),
            "Fritz" => ("NPC_462", 9, 0.041f),
            "Nailhead" => ("NPC_463", 16, 0.041f),
            "Psycho" => ("NPC_466", 18, 0.033f),
            "DeadlySphere" => ("NPC_467", 13, 0.037f),
            "DrManFly" => ("NPC_468", 20, 0.041f),
            "ThePossessed" => ("NPC_469", 12, 0.035f),
            "Mothron" => ("NPC_477", 6, 0.016f),
            "TheGroom" => ("NPC_53", 3, 0.041f),
            "TheBride" => ("NPC_536", 3, 0.041f),
            "Clown" => ("NPC_109", 12, 0.030f),
            _ => goblin ? ("NPC_26", 16, 0.041f) : null,
        };
        if (visual is not { } v) return;
        hd.SpriteName = v.sprite;
        hd.TotalFrames = v.frames;
        hd.IdleFrame = 0;
        hd.WalkStartFrame = 1;
        hd.WalkFrameCount = v.frames - 1;
        hd.AnimationFps = 12f;
        hd.PixelWorldSize = v.pixelSize;
        hd.BottomOffsetY = -0.95f;
        hd.Rebuild();
    }

    private float _hopTimer;

    public override void _PhysicsProcess(double delta)
    {
        if (!IsDead && TypeId.Contains("Slime", System.StringComparison.OrdinalIgnoreCase) && IsOnFloor())
        {
            _hopTimer += (float)delta;
            if (_hopTimer >= 1.6f)
            {
                _hopTimer = (float)GD.RandRange(0.0, 0.5);
                Vector3 hopDir = Vector3.Zero;
                if (Player != null && GodotObject.IsInstanceValid(Player) && GlobalPosition.DistanceTo(Player.GlobalPosition) <= AggroRange)
                {
                    hopDir = Player.GlobalPosition - GlobalPosition;
                    hopDir.Y = 0;
                    if (hopDir.LengthSquared() > 0.01f) hopDir = hopDir.Normalized();
                }
                else
                {
                    float a = (float)GD.RandRange(0, Mathf.Tau);
                    hopDir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                }
                Velocity = hopDir * (MoveSpeed * 1.45f) + Vector3.Up * 5.8f;
            }
        }
        base._PhysicsProcess(delta);
    }

    private void ApplySlimeTint()
    {
        Color? tint = TypeId switch
        {
            "GreenSlime" => new Color(0.18f, 0.84f, 0.25f, 0.82f),
            "BlueSlime" => new Color(0.16f, 0.56f, 0.96f, 0.82f),
            "PurpleSlime" => new Color(0.68f, 0.24f, 0.90f, 0.82f),
            "RedSlime" => new Color(0.92f, 0.20f, 0.20f, 0.82f),
            "YellowSlime" => new Color(0.95f, 0.85f, 0.20f, 0.82f),
            "BlackSlime" => new Color(0.16f, 0.16f, 0.20f, 0.88f),
            _ => null
        };
        if (tint == null) return;

        var model = GetNodeOrNull<Node3D>("SlimeModel");
        if (model == null) return;
        foreach (var child in model.FindChildren("*", "MeshInstance3D", true, false))
        {
            if (child is not MeshInstance3D meshInstance) continue;
            var mat = new StandardMaterial3D
            {
                AlbedoColor = tint.Value,
                Roughness = 0.18f,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            };
            meshInstance.MaterialOverride = mat;
            BodyMesh ??= meshInstance;
        }
    }
}
