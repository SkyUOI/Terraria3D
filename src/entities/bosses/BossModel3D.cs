using Godot;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Attaches packed 3D voxel models from <c>res://src/entities/bosses/models/{TypeId}.scn</c>
/// (with optional <c>{TypeId}_P2.scn</c> Phase 2 swap) to programmatic Boss nodes while keeping
/// the legacy <see cref="Hd2dSprite"/> in the scene tree (hidden) for compatibility.
/// </summary>
public partial class BossModel3D : Node3D
{
    private const string ModelDir = "res://src/entities/bosses/models";

    private Boss? _boss;
    private Node3D? _phase1;
    private Node3D? _phase2;
    private bool _showingPhase2;
    private float _elapsed;

    public static BossModel3D? TryAttach(Boss boss, Node3D modelParent, Hd2dSprite? sprite, string typeId)
    {
        string p1Path = $"{ModelDir}/{typeId}.scn";
        if (!ResourceLoader.Exists(p1Path))
            return null;

        var p1Scene = GD.Load<PackedScene>(p1Path);
        if (p1Scene == null)
            return null;

        var holder = new BossModel3D { Name = "Model3D", _boss = boss };
        var p1Node = p1Scene.Instantiate<Node3D>();
        p1Node.Name = "Phase1";
        holder.AddChild(p1Node);
        holder._phase1 = p1Node;

        string p2Path = $"{ModelDir}/{typeId}_P2.scn";
        if (ResourceLoader.Exists(p2Path))
        {
            var p2Scene = GD.Load<PackedScene>(p2Path);
            if (p2Scene != null)
            {
                var p2Node = p2Scene.Instantiate<Node3D>();
                p2Node.Name = "Phase2";
                p2Node.Visible = false;
                holder.AddChild(p2Node);
                holder._phase2 = p2Node;
            }
        }

        modelParent.AddChild(holder);
        if (sprite != null)
            sprite.Visible = false;

        return holder;
    }

    public override void _Process(double delta)
    {
        if (_boss == null || !IsInstanceValid(_boss))
            return;

        float dt = (float)delta;
        _elapsed += dt;

        // Swap Phase 1 -> Phase 2 mesh when the boss enters Phase 2+.
        if (_phase2 != null)
        {
            bool wantP2 = _boss.CurrentPhaseIndex >= 1;
            if (wantP2 != _showingPhase2)
            {
                _showingPhase2 = wantP2;
                if (_phase1 != null) _phase1.Visible = !wantP2;
                _phase2.Visible = wantP2;
            }
        }

        // Orient boss toward player (or spin for Skeletron Prime Phase 2).
        if (_boss.TypeId == "SkeletronPrime" && _showingPhase2)
        {
            Rotation = new Vector3(0f, Rotation.Y + dt * 10.5f, 0f);
            return;
        }

        Vector3 targetDir = Vector3.Zero;
        if (_boss.Player != null && IsInstanceValid(_boss.Player))
        {
            targetDir = _boss.Player.GlobalPosition - _boss.GlobalPosition;
        }
        else if (_boss.Velocity.LengthSquared() > 0.04f)
        {
            targetDir = _boss.Velocity;
        }

        if (targetDir.LengthSquared() > 0.01f)
        {
            float targetYaw = Mathf.Atan2(targetDir.X, targetDir.Z);
            // QueenBee is modeled lengthwise along +Z facing -Z/+Z; yaw smoothly toward player.
            float currentYaw = Rotation.Y;
            float newYaw = Mathf.LerpAngle(currentYaw, targetYaw, Mathf.Min(1f, dt * 6f));
            Rotation = new Vector3(0f, newYaw, 0f);
        }

        Position = new Vector3(0f, Mathf.Sin(_elapsed * 2.4f) * 0.12f, 0f);
    }
}
