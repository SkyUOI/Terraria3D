using Godot;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Attaches packed 3D voxel models from <c>res://src/entities/bosses/models/{TypeId}.scn</c>
/// (with optional <c>{TypeId}_P2.scn</c> Phase 2 swap) to programmatic Boss nodes while keeping
/// the legacy <see cref="Hd2dSprite"/> node in the scene tree for presentation hooks with its
/// billboard quad suppressed.
/// </summary>
public partial class BossModel3D : Node3D
{
    private const string ModelDir = "res://src/entities/bosses/models";

    private Boss? _boss;
    private Node3D? _phase1;
    private Node3D? _phase2;
    private Node3D? _bladeLeft;
    private Node3D? _bladeRight;
    private Node3D? _saucerCore;
    private bool _showingPhase2;
    private bool _hasBasis;
    private float _elapsed;

    private static string ResolveModelName(string typeId) => typeId switch
    {
        "DarkMageT3" => "DarkMage",
        "OgreT3" => "Ogre",
        _ => typeId,
    };

    public static BossModel3D? TryAttach(Boss boss, Node3D modelParent, Hd2dSprite? sprite, string typeId)
    {
        string modelName = ResolveModelName(typeId);
        string p1Path = $"{ModelDir}/{modelName}.scn";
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

        string p2Path = $"{ModelDir}/{modelName}_P2.scn";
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

        if (modelName == "Pumpking")
        {
            var bladeL = AttachPartModel(holder, "PumpkingBlade", 0.82f);
            if (bladeL != null)
            {
                bladeL.Name = "PumpkingBladeLeft";
                bladeL.Position = new Vector3(-2.45f, -0.25f, 0.35f);
                bladeL.Scale = new Vector3(-0.82f, 0.82f, 0.82f);
                holder._bladeLeft = bladeL;
            }
            var bladeR = AttachPartModel(holder, "PumpkingBlade", 0.82f);
            if (bladeR != null)
            {
                bladeR.Name = "PumpkingBladeRight";
                bladeR.Position = new Vector3(2.45f, -0.25f, 0.35f);
                holder._bladeRight = bladeR;
            }
        }
        else if (modelName == "MartianSaucer")
        {
            var core = AttachPartModel(holder, "MartianSaucerCore", 0.85f);
            if (core != null)
            {
                core.Name = "MartianSaucerCore";
                core.Position = new Vector3(0f, -0.78f, 0.25f);
                holder._saucerCore = core;
            }
        }

        modelParent.AddChild(holder);
        if (sprite != null)
            sprite.SuppressMesh = true;

        return holder;
    }

    /// <summary>Attach a fixed 3D model (boss parts / worm segments) under an arbitrary node.</summary>
    public static Node3D? AttachPartModel(Node3D parent, string modelName, float scale = 1f)
    {
        string path = $"{ModelDir}/{modelName}.scn";
        if (!ResourceLoader.Exists(path)) return null;
        var scene = GD.Load<PackedScene>(path);
        if (scene == null) return null;
        var node = scene.Instantiate<Node3D>();
        node.Name = "Model3D";
        node.Scale = Vector3.One * scale;
        parent.AddChild(node);
        return node;
    }

    /// <summary>
    /// Orient a sculpted vertical (+Y forward) worm segment along a travel direction while
    /// keeping its relief (+Z) turned as close to the viewer as the travel axis allows.
    /// </summary>
    public static Basis WormBasis(Vector3 forward, Vector3 faceToward, Vector3 fallbackUp)
    {
        if (forward.LengthSquared() < 0.0001f) forward = Vector3.Forward;
        Vector3 y = forward.Normalized();
        Vector3 z = faceToward - y * faceToward.Dot(y);
        if (z.LengthSquared() < 0.0001f)
        {
            z = fallbackUp - y * fallbackUp.Dot(y);
            if (z.LengthSquared() < 0.0001f)
            {
                z = Vector3.Right - y * Vector3.Right.Dot(y);
                if (z.LengthSquared() < 0.0001f) z = Vector3.Back;
            }
        }
        z = z.Normalized();
        Vector3 x = y.Cross(z).Normalized();
        return new Basis(x, y, z);
    }

    private Vector3 FaceDirection(Vector3 worldPos, Vector3 fallback)
    {
        var camera = GetViewport()?.GetCamera3D();
        if (camera != null && GodotObject.IsInstanceValid(camera))
        {
            Vector3 toCamera = camera.GlobalPosition - worldPos;
            if (toCamera.LengthSquared() > 0.0001f) return toCamera;
        }
        return fallback;
    }

    /// <summary>
    /// Vanilla 2D sprite rotation mapped to local-Z roll (positive Terraria rotation is
    /// clockwise on screen; local +Z faces the player/camera, where positive Godot Z roll
    /// is counterclockwise, so the sign is negated).
    /// </summary>
    private static float VisualRollForBoss(Boss boss) => boss.TypeId switch
    {
        "Retinazer" => -boss.RetinazerTransitionSpin,
        "Spazmatism" => -boss.SpazmatismTransitionSpin,
        "SkeletronPrime" when boss.MechdusaFormationActive => -boss.SkeletronPrimeFormationRoll,
        _ => 0f,
    };

    public override void _Process(double delta)
    {
        if (_boss == null || !IsInstanceValid(_boss))
            return;

        float dt = (float)delta;
        _elapsed += dt;
        // Boss presentation code still animates MainSprite.Visible/Scale (Empress shimmer,
        // Queen Slime hop shrink, Deerclops despawn). Mirror it onto the 3D holder while the
        // sprite's own billboard quad stays suppressed.
        var presentation = _boss.MainSprite;
        if (presentation != null)
        {
            Visible = presentation.Visible;
            Scale = presentation.Scale;
        }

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

        if (_bladeLeft != null && IsInstanceValid(_bladeLeft))
        {
            _bladeLeft.Position = new Vector3(-2.45f, -0.25f + Mathf.Sin(_elapsed * 3.1f) * 0.38f, 0.35f);
            _bladeLeft.Rotation = new Vector3(0f, 0f, Mathf.Sin(_elapsed * 2.6f) * 0.28f);
        }
        if (_bladeRight != null && IsInstanceValid(_bladeRight))
        {
            _bladeRight.Position = new Vector3(2.45f, -0.25f + Mathf.Sin(_elapsed * 3.1f + Mathf.Pi) * 0.38f, 0.35f);
            _bladeRight.Rotation = new Vector3(0f, 0f, -Mathf.Sin(_elapsed * 2.6f + Mathf.Pi) * 0.28f);
        }
        if (_saucerCore != null && IsInstanceValid(_saucerCore))
        {
            float coreSpin = _boss.MartianSaucerEnraged ? 4.2f : 1.1f;
            _saucerCore.Rotation = new Vector3(0f, _saucerCore.Rotation.Y + dt * coreSpin, 0f);
            float pulse = 0.85f * (1f + Mathf.Sin(_elapsed * (_boss.MartianSaucerEnraged ? 7f : 3f)) * 0.06f);
            _saucerCore.Scale = Vector3.One * pulse;
        }

        float visualRoll = VisualRollForBoss(_boss);

        // Celestial Pillars slowly rotate and bob inside their shield aura.
        if (BossCatalog.IsCelestialPillar(_boss.TypeId))
        {
            Rotation = new Vector3(0f, Rotation.Y + dt * 0.45f, 0f);
            Position = new Vector3(0f, Mathf.Sin(_elapsed * 1.8f) * 0.16f, 0f);
            return;
        }

        // Orient boss toward player (or spin for Skeletron Prime Phase 2).
        if (_boss.TypeId == "SkeletronPrime" && _showingPhase2)
        {
            Rotation = new Vector3(0f, Rotation.Y + dt * 10.5f, visualRoll);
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

        if (_boss.TypeId == "TheDestroyer")
        {
            // The head is sculpted upright (+Y forward) like its worm segments; lay it along
            // the head velocity and keep its face turned toward the camera as far as possible.
            // In Mechdusa formation vanilla overrides head rotation with
            // num30 * 0.75 + PI (mandibles pointing straight down under the queen); map its
            // screen-up vector into XY and orient immediately like the 2D assignment.
            Vector3 px = _boss.DestroyerHeadVelocityPx;
            bool formation = _boss.MechdusaFormationActive;
            Vector3 forward = formation
                ? _boss.MechdusaDestroyerHeadForward
                : px.LengthSquared() > 0.01f ? px : targetDir;
            Basis desired = WormBasis(forward, FaceDirection(_boss.GlobalPosition, targetDir), Vector3.Up)
                .Orthonormalized();
            if (formation)
            {
                Basis = desired;
                _hasBasis = true;
            }
            else
            {
                // Scale mirrors presentation.Scale, so remove any scale from the current basis
                // before Godot's quaternion Slerp (throws if either basis is not normalized).
                Basis = _hasBasis
                    ? Basis.Orthonormalized().Slerp(desired, Mathf.Min(1f, dt * 8f)).Orthonormalized()
                    : desired;
                _hasBasis = true;
            }
            if (presentation != null) Scale = presentation.Scale;
            Position = new Vector3(0f, Mathf.Sin(_elapsed * 2.4f) * 0.08f, 0f);
            return;
        }

        if (targetDir.LengthSquared() > 0.01f)
        {
            float targetYaw = Mathf.Atan2(targetDir.X, targetDir.Z);
            // QueenBee is modeled lengthwise along +Z facing -Z/+Z; yaw smoothly toward player.
            float currentYaw = Rotation.Y;
            float newYaw = Mathf.LerpAngle(currentYaw, targetYaw, Mathf.Min(1f, dt * 6f));
            Rotation = new Vector3(0f, newYaw, visualRoll);
        }
        else
        {
            Rotation = new Vector3(0f, Rotation.Y, visualRoll);
        }

        Position = new Vector3(0f, Mathf.Sin(_elapsed * 2.4f) * 0.12f, 0f);
    }
}
