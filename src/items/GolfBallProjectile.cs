using System;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Terraria 1.4.6.2 Projectile 721 / 739..752 (Golf Ball, aiStyle 149):
/// <c>GolfHelper.StepGolfBall</c> ball physics (gravity 0.3 px/tick^2, drag 0.99/tick,
/// 4 px radius) and <c>GolfHelper.ContactListener.PutBallInCup</c>. Drawn with the
/// authentic projectile sprite (dyed balls reuse the white sprite; their localized
/// projectile name still matches the vanilla <c>ProjectileName.*</c> key).
/// </summary>
public partial class GolfBallProjectile : Node3D
{
    public const float PixelsPerTile = 16f;
    public const float TicksPerSecond = 60f;
    public const float VelocityScale = Constants.BlockSize / PixelsPerTile * TicksPerSecond;
    public const float Gravity = 0.3f * VelocityScale * TicksPerSecond;
    public const float DragPerTick = 0.99f;
    public const float Radius = 4f * Constants.BlockSize / PixelsPerTile;
    public const float MaxSpeed = 1000f * VelocityScale;
    /// <summary>Vanilla ContactListener tile 476 speed gate: velocity.Length()/TimeScale &gt; 100 px/tick.</summary>
    public const float CupMaxSpeed = 100f * VelocityScale;
    private const float RestSpeed = 0.05f;

    public Player? OwnerPlayer { get; set; }
    public string OwnerNameSnapshot { get; set; } = string.Empty;
    public string ProjectileNameKey { get; set; } = "Projectiles.ProjectileName.DirtGolfBall";
    public string ItemId { get; set; } = "GolfBall";
    public Vector3 Velocity { get; set; }
    /// <summary>Vanilla projectile.ai[1]: club stroke count (-1 while sitting on a tee).</summary>
    public int StrokeCount { get; private set; }
    public bool OnTee { get; private set; }
    public bool Resting { get; private set; }
    public bool Sunk { get; private set; }
    public int SunkCupBroadcastsForTest { get; private set; }

    private float _age;
    private bool _finished;

    public override void _Ready()
    {
        AddToGroup("golf_ball_projectile");
        var frames = Hd2dSprite.GetOrBuildSheet("Projectile_721", 1);
        if (frames.Length > 0)
        {
            const float pixelWorld = Constants.BlockSize / PixelsPerTile;
            AddChild(new Hd2dSprite
            {
                Name = "GolfBallSprite",
                SpriteName = "Projectile_721",
                TotalFrames = 1,
                SheetColumns = 1,
                SheetRows = 1,
                IdleFrame = 0,
                WalkStartFrame = 0,
                WalkFrameCount = 0,
                AnimationFps = 1f,
                PixelWorldSize = pixelWorld,
                BottomOffsetY = -frames[0].Height * pixelWorld * 0.5f,
                AlwaysAnimate = false,
            });
        }
        else
        {
            AddChild(new MeshInstance3D
            {
                Name = "GolfBallFallback",
                Mesh = new SphereMesh { Radius = Radius, Height = Radius * 2f },
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = new Color(0.95f, 0.95f, 0.92f),
                    Roughness = 0.5f,
                },
            });
        }
    }

    /// <summary>Vanilla <c>TryPlacingAGolfBallNearANearbyTee</c>: stationary ball on the tee, ai[1] = -1.</summary>
    public void PlaceOnTee()
    {
        StrokeCount = -1;
        OnTee = true;
        Resting = true;
        Velocity = Vector3.Zero;
    }

    /// <summary>Vanilla <c>GolfHelper.HitGolfBall</c>: set velocity, ai[1]++ (starting from 0), leave tee.</summary>
    public void ApplyClubHit(Vector3 velocity)
    {
        if (StrokeCount < 0) StrokeCount = 0;
        StrokeCount++;
        OnTee = false;
        Resting = false;
        Velocity = velocity;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_finished || Sunk) return;
        var main = GetTree()?.CurrentScene as Main;
        _age += (float)delta;
        // Vanilla projectile.timeLeft = 18000 ticks (5 minutes) after a club hit.
        if (_age > 300f)
        {
            Finish();
            return;
        }
        if (main == null)
        {
            GlobalPosition += Velocity * (float)delta;
            return;
        }

        if (TryCaptureNearbyCup(main)) return;
        if (OnTee || Resting) return;

        float dt = Mathf.Clamp((float)delta, 0f, 0.1f);
        if (dt <= 0f) return;
        float speed = Velocity.Length();
        if (speed < RestSpeed)
        {
            Velocity = Vector3.Zero;
            Resting = true;
            return;
        }
        int steps = Math.Min(12, Math.Max(1, Mathf.CeilToInt(speed * dt / 0.2f)));
        float h = dt / steps;
        for (int i = 0; i < steps; i++)
        {
            StepSub(h, main);
            if (Sunk || _finished) return;
            if (TryCaptureNearbyCup(main)) return;
        }
        if (Velocity.Length() < RestSpeed)
        {
            Velocity = Vector3.Zero;
            Resting = true;
        }
    }

    private void StepSub(float h, Main main)
    {
        // BallCollision.Step: drag per tick, gravity, speed clamp, terrain contact.
        Velocity *= Mathf.Pow(DragPerTick, h * TicksPerSecond);
        Velocity += Vector3.Down * Gravity * h;
        Velocity = Velocity.LimitLength(MaxSpeed);

        Vector3 prev = GlobalPosition;
        Vector3 motion = Velocity * h;
        float distance = motion.Length();
        if (distance <= 0.00001f) return;
        Vector3 dir = motion / distance;
        using var tool = main.Terrain?.GetVoxelTool();
        if (tool != null)
        {
            var hit = tool.Raycast(prev, dir, distance + Radius);
            if (hit != null)
            {
                Vector3 normal = hit.Normal.LengthSquared() > 0.01f ? hit.Normal.Normalized() : -dir;
                float advance = Mathf.Max(0f, hit.Distance - Radius);
                GlobalPosition = prev + dir * Mathf.Min(advance, distance) + normal * 0.002f;
                OnTerrainContact(normal);
                return;
            }
        }
        GlobalPosition += motion;
    }

    private void OnTerrainContact(Vector3 normal)
    {
        Vector3 incoming = Velocity;
        float normalComponent = incoming.Dot(normal);
        Vector3 tangential = incoming - normal * normalComponent;
        // Default TileMaterial: dampen direct impact (0.5) and side friction (0.9).
        if (normalComponent < 0f) normalComponent *= -0.5f;
        else normalComponent *= 0.5f;
        Vector3 reflected = normal * normalComponent + tangential * 0.9f;
        if (Mathf.Abs(reflected.Y) < 0.35f * VelocityScale)
        {
            // Rolling contact: settle onto the surface instead of micro-bouncing.
            Vector3 horizontal = new Vector3(reflected.X, 0f, reflected.Z) * 0.985f;
            reflected = new Vector3(horizontal.X, 0f, horizontal.Z);
        }
        Velocity = reflected;
    }

    /// <summary>Check every placed GolfCup for vanilla tile 476 capture.</summary>
    public bool TryCaptureNearbyCup(Main main)
    {
        if (Sunk || _finished) return false;
        foreach (Node node in GetTree().GetNodesInGroup("placed_furniture"))
        {
            if (node is not PlacedHouseItem cup || !GodotObject.IsInstanceValid(cup) ||
                cup.IsQueuedForDeletion() || cup.FurnitureId != "GolfCup")
                continue;
            Vector3 hole = CupHoleWorldPosition(cup);
            if (GlobalPosition.DistanceTo(hole) > 0.42f) continue;
            if (Velocity.Length() > CupMaxSpeed) continue;
            PutBallInCup(main);
            return true;
        }
        return false;
    }

    public static Vector3 CupHoleWorldPosition(PlacedHouseItem cup) =>
        cup.GlobalPosition + Vector3.Up * 0.16f;

    /// <summary>Vanilla GolfHelper.PutBallInCup_TextAndEffects + proj.Kill.</summary>
    private void PutBallInCup(Main main)
    {
        if (Sunk) return;
        Sunk = true;
        Velocity = Vector3.Zero;
        if (StrokeCount != 0)
        {
            string ownerName = OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer) &&
                !string.IsNullOrWhiteSpace(OwnerPlayer.PlayerName)
                ? OwnerPlayer.PlayerName
                : OwnerNameSnapshot;
            if (string.IsNullOrWhiteSpace(ownerName))
                ownerName = VanillaChat.Text("Main.Terraria3D.MP.DefaultPlayer");
            string ballName = VanillaChat.Text(ProjectileNameKey);
            if (StrokeCount == 1)
            {
                VanillaChat.SayServerMessageLocal(main, "Main.Game.BallBounceResultGolf_Single",
                    ownerName, ballName);
            }
            else
            {
                VanillaChat.SayServerMessageLocal(main, "Main.Game.BallBounceResultGolf_Plural",
                    ownerName, ballName, StrokeCount);
            }
            SunkCupBroadcastsForTest++;
            SoundManager.PlayLegacyNamedCue("Item_129");
        }
        Finish();
    }

    private void Finish()
    {
        if (_finished) return;
        _finished = true;
        QueueFree();
    }

    /// <summary>Test hook: apply a club hit without needing a live club projectile.</summary>
    public void ApplyClubHitForTest(Vector3 velocity) => ApplyClubHit(velocity);

    /// <summary>Test hook: move the ball into the nearest placed GolfCup and run vanilla capture logic.</summary>
    public bool SinkIntoNearestCupForTest(Main main)
    {
        foreach (Node node in GetTree().GetNodesInGroup("placed_furniture"))
        {
            if (node is not PlacedHouseItem cup || !GodotObject.IsInstanceValid(cup) ||
                cup.FurnitureId != "GolfCup")
                continue;
            GlobalPosition = CupHoleWorldPosition(cup);
            return TryCaptureNearbyCup(main);
        }
        return false;
    }
}
