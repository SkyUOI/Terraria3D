using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Projectile 851 Release Doves (aiStyle 166):
/// 4-frame Dove sheet, 300-tick lifetime, windswept upward flight with periodic
/// frame advance, bounces off terrain (walls X*0.8, floors Y*0.5), fades out
/// over the final 90 ticks and never deals damage.
/// 2D wind X maps to the projectile's horizontal velocity across world +X in 3D.
/// </summary>
public partial class ReleaseDovesProjectile : Node3D
{
    public const float PixelWorld = 0.03125f;
    public const float VelocityScale = PixelWorld * 60f;
    public const int TotalFrames = 4;
    public const float LifetimeSeconds = 300f / 60f;
    public const float FadeSeconds = 90f / 60f;

    public Player? OwnerPlayer { get; set; }
    public string SpriteName => "Projectile_851";
    public Vector3 Velocity { get; set; }
    public int Frame { get; private set; }
    public int FramesAdvanced { get; private set; }
    public float Age { get; private set; }
    public int TerrainBounces { get; private set; }
    public bool FadingOut => LifetimeSeconds - Age < FadeSeconds;
    public bool Finished { get; private set; }

    private Hd2dSprite? _sprite;
    private float _frameCounter;

    public override void _Ready()
    {
        AddToGroup("release_doves_projectile");
        Frame = GD.RandRange(0, TotalFrames - 1);
        var frames = Hd2dSprite.GetOrBuildSheet("Projectile_851", 1, TotalFrames);
        if (frames.Length > 0)
        {
            _sprite = new Hd2dSprite
            {
                Name = "ReleaseDovesSprite",
                SpriteName = "Projectile_851",
                TotalFrames = TotalFrames,
                SheetColumns = 1,
                SheetRows = TotalFrames,
                IdleFrame = Frame,
                WalkStartFrame = 0,
                WalkFrameCount = 0,
                AnimationFps = 12f,
                PixelWorldSize = PixelWorld,
                BottomOffsetY = -frames[0].Height * PixelWorld * 0.5f,
                AlwaysAnimate = false,
            };
            AddChild(_sprite);
            _sprite.ShowFrame(Frame);
        }
    }

    public override void _PhysicsProcess(double delta) => Step((float)delta);

    public void AdvanceForTest(int ticks)
    {
        for (int i = 0; i < ticks && !Finished; i++)
            Step(1f / 60f);
    }

    private void Step(float delta)
    {
        if (Finished) return;
        float dt = Mathf.Clamp(delta, 0f, 0.05f);
        if (dt <= 0f) return;
        Age += dt;
        if (Age >= LifetimeSeconds)
        {
            Finish();
            return;
        }

        // AI_166: frameCounter > 4 advances the 4-frame sheet.
        _frameCounter += dt * 60f;
        while (_frameCounter > 4f)
        {
            _frameCounter -= 4f;
            Frame = (Frame + 1) % TotalFrames;
            FramesAdvanced++;
        }
        _sprite?.ShowFrame(Frame);

        // Vanilla up-drift velocity.Y -= 0.025 px/tick (capped -3), wind X drift
        // +0.0525 * wind / tick, horizontal clamp +-5 px/tick.
        float wind = (GetTree()?.CurrentScene as Main)?.WorldEvents?.WindSpeedCurrent ?? 0f;
        float dtTicks = dt * 60f;
        Velocity += Vector3.Up * (0.025f * VelocityScale * dtTicks);
        float maxUp = 3f * VelocityScale;
        if (Velocity.Y > maxUp) Velocity = new Vector3(Velocity.X, maxUp, Velocity.Z);
        Velocity += Vector3.Right * (0.0525f * wind * VelocityScale * dtTicks);
        float horizontalX = Mathf.Clamp(Velocity.X, -5f * VelocityScale, 5f * VelocityScale);
        Velocity = new Vector3(horizontalX, Velocity.Y, Velocity.Z);

        Vector3 motion = Velocity * dt;
        float distance = motion.Length();
        if (distance <= 0.00001f) return;
        Vector3 dir = motion / distance;
        var main = GetTree()?.CurrentScene as Main;
        if (main?.Terrain != null)
        {
            using var tool = main.Terrain.GetVoxelTool();
            if (tool != null)
            {
                var hit = tool.Raycast(GlobalPosition, dir, distance + 0.05f);
                if (hit != null)
                {
                    Vector3 normal = hit.Normal.LengthSquared() > 0.01f ? hit.Normal.Normalized() : -dir;
                    GlobalPosition += dir * Mathf.Max(0f, hit.Distance - 0.03f) + normal * 0.01f;
                    // Type 851 bounce: X * 0.8, Y * 0.5.
                    if (Mathf.Abs(normal.Y) >= Mathf.Abs(normal.X) && Mathf.Abs(normal.Y) >= Mathf.Abs(normal.Z))
                        Velocity = new Vector3(Velocity.X, -Velocity.Y * 0.5f, Velocity.Z);
                    else
                        Velocity = Velocity.Bounce(normal) * 0.8f;
                    TerrainBounces++;
                    return;
                }
            }
        }
        GlobalPosition += motion;
    }

    private void Finish()
    {
        if (Finished) return;
        Finished = true;
        QueueFree();
    }
}
