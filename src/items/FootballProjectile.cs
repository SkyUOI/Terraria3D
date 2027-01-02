using Godot;
using Terraria3D.entities;
using Terraria3D.world;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Projectile 861 Football (aiStyle 2 plus the type-861 custom block):
/// 4-frame roll/bounce sheet, gravity +0.1 px/tick^2, ground friction 0.95 / air
/// 0.995 per tick, first terrain bounce reflects with coefficient 1 (later 0.6),
/// vertical bounce only when falling faster than 0.7 px/tick (otherwise rests),
/// stops when horizontal speed &lt; 0.5 px/tick and drops Item 4743 Football.
/// Touching a player after 30 ticks also kills the projectile and drops the ball.
/// </summary>
public partial class FootballProjectile : Node3D
{
    public const float PixelWorld = 0.03125f;
    public const float VelocityScale = PixelWorld * 60f;
    public const string ItemId = "Football";
    public const int TotalFrames = 4;

    public Player? OwnerPlayer { get; set; }
    public string SpriteName => "Projectile_861";
    public Vector3 Velocity { get; private set; }
    public int AgeTicks { get; private set; }
    public int TerrainContacts { get; private set; }
    public int Bounces { get; private set; }
    public int Frame { get; private set; }
    public bool DroppedItemOnFinish { get; private set; }
    public bool Finished { get; private set; }
    public Vector3 VelocityPxPerTick => _velocityPx;

    private Vector3 _velocityPx;
    private Hd2dSprite? _sprite;
    private float _tickAccumulator;

    public void Configure(Vector3 initialVelocityWorldPerSec)
    {
        _velocityPx = initialVelocityWorldPerSec / VelocityScale;
        Velocity = _velocityPx * VelocityScale;
    }

    public override void _Ready()
    {
        AddToGroup("football_projectile");
        var frames = Hd2dSprite.GetOrBuildSheet("Projectile_861", 1, TotalFrames);
        if (frames.Length > 0)
        {
            _sprite = new Hd2dSprite
            {
                Name = "FootballSprite",
                SpriteName = "Projectile_861",
                TotalFrames = TotalFrames,
                SheetColumns = 1,
                SheetRows = TotalFrames,
                IdleFrame = 0,
                WalkStartFrame = 0,
                WalkFrameCount = 0,
                AnimationFps = 12f,
                PixelWorldSize = PixelWorld,
                BottomOffsetY = -frames[0].Height * PixelWorld * 0.5f,
                AlwaysAnimate = false,
            };
            AddChild(_sprite);
            _sprite.ShowFrame(1);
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
        _tickAccumulator += dt * 60f;
        while (_tickAccumulator >= 1f && !Finished)
        {
            _tickAccumulator -= 1f;
            StepTick(1f / 60f);
        }
    }

    private void StepTick(float tickDt)
    {
        AgeTicks++;
        var main = GetTree()?.CurrentScene as Main;

        float dx = _velocityPx.X;
        float dz = _velocityPx.Z;
        float horizLen = new Vector2(dx, dz).Length();
        if (horizLen < 0.5f && Mathf.Abs(_velocityPx.Y) < 0.001f)
        {
            _velocityPx = Vector3.Zero;
            Velocity = Vector3.Zero;
            Finish();
            return;
        }

        // Type 861 friction: ground 0.95 / air 0.995 per tick.
        float friction = Mathf.Abs(_velocityPx.Y) < 0.001f ? 0.95f : 0.995f;
        dx *= friction;
        dz *= friction;
        if (new Vector2(dx, dz).Length() < 0.5f)
        {
            dx = 0f;
            dz = 0f;
        }
        _velocityPx = new Vector3(dx, _velocityPx.Y, dz);
        // Gravity +0.1 px/tick^2 downward (2D +Y -> world -Up).
        _velocityPx.Y -= 0.1f;
        if (_velocityPx.Y < -16f) _velocityPx.Y = -16f;
        Velocity = _velocityPx * VelocityScale;

        Vector3 motion = Velocity * tickDt;
        float distance = motion.Length();
        if (distance > 0.00001f)
        {
            Vector3 dir = motion / distance;
            if (main?.Terrain != null)
            {
                using var tool = main.Terrain.GetVoxelTool();
                if (tool != null)
                {
                    var hit = tool.Raycast(GlobalPosition, dir, distance + 0.16f);
                    if (hit != null)
                    {
                        Vector3 normal = hit.Normal.LengthSquared() > 0.01f ? hit.Normal.Normalized() : Vector3.Up;
                        GlobalPosition += dir * Mathf.Min(hit.Distance, distance) + normal * 0.02f;
                        OnTerrainContact(normal);
                        UpdateAnimation();
                        return;
                    }
                }
            }
            GlobalPosition += motion;
        }

        if (AgeTicks >= 30 && OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer))
        {
            Vector3 playerCenter = OwnerPlayer.GlobalPosition + Vector3.Up * 0.75f;
            if (GlobalPosition.DistanceTo(playerCenter) <= 0.85f)
            {
                Finish();
                return;
            }
        }
        UpdateAnimation();
    }

    private void OnTerrainContact(Vector3 normal)
    {
        TerrainContacts++;
        float coefficient = Bounces == 0 ? 1f : 0.6f;
        float preY = _velocityPx.Y;
        if (Mathf.Abs(normal.Y) >= Mathf.Abs(normal.X) && Mathf.Abs(normal.Y) >= Mathf.Abs(normal.Z))
        {
            // Type 861 custom vertical collision: only reflect when lastVelocity.Y > 0.7.
            if (preY < -0.7f)
                _velocityPx.Y = -preY * coefficient;
            else
                _velocityPx.Y = 0f;
            if (Mathf.Abs(_velocityPx.Y) < 0.5f)
                _velocityPx.Y = 0f;
        }
        else
        {
            Vector3 h = new(_velocityPx.X, 0f, _velocityPx.Z);
            Vector3 n = new(normal.X, 0f, normal.Z);
            if (n.LengthSquared() > 0.001f)
            {
                n = n.Normalized();
                h = h - 2f * h.Dot(n) * n;
                h *= coefficient;
            }
            _velocityPx.X = h.X;
            _velocityPx.Z = h.Z;
        }
        Bounces++;
        Velocity = _velocityPx * VelocityScale;
    }

    private void UpdateAnimation()
    {
        if (_sprite == null) return;
        if (Bounces > 0)
        {
            Frame = 0;
        }
        else
        {
            int phase = (AgeTicks / 5) % 3;
            Frame = 1 + phase;
        }
        _sprite.ShowFrame(Frame);
    }

    private void Finish()
    {
        if (Finished) return;
        Finished = true;
        if (GetTree()?.CurrentScene is Main main && main.Network?.IsClient != true)
        {
            main.SpawnManager?.SpawnDroppedItem(ItemId, 1, GlobalPosition + Vector3.Up * 0.1f);
            DroppedItemOnFinish = true;
        }
        QueueFree();
    }
}
