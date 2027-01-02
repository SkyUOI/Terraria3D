using Godot;
using Terraria3D.audio;
using Terraria3D.entities;
using Terraria3D.world;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Projectile 761 / 762 Paper Airplane / White Paper Airplane (AI_159):
/// thrown at 5 px/tick with no gravity; bobs vertically +-2 px/tick (0.15/0.05 px
/// step tied to timeLeft % 40), drifts with world wind, kills in liquid, deals
/// 4 ranged damage, and on solid-tile impact plays Item_10 and drops the matching
/// item back at the impact point.
/// 2D screen X/Y map to the camera-forward horizontal axis and world up in 3D.
/// </summary>
public partial class PaperAirplaneProjectile : Node3D
{
    public const float PixelWorld = 0.03125f;
    public const float VelocityScale = PixelWorld * 60f;
    public const int MaxTicks = 3600;

    public Player? OwnerPlayer { get; set; }
    public string SpriteName { get; set; } = "Projectile_761";
    public string SourceItemId { get; set; } = "PaperAirplaneA";
    public int Damage { get; set; } = 4;
    public int CritChance { get; set; }
    public float Knockback { get; set; } = 2f;
    public int ArmorPenetration { get; set; }
    public bool ApplyDamageVariance { get; set; } = true;
    public Vector3 Velocity { get; private set; }
    public int AgeTicks { get; private set; }
    public int TerrainLandings { get; private set; }
    public bool DroppedItemOnLanding { get; private set; }
    public bool WetKilled { get; private set; }
    public int EntityHits { get; private set; }
    public bool Finished { get; private set; }

    private Vector3 _forwardDir = Vector3.Forward;
    private float _forwardPx = 5f;
    private float _verticalPx;
    private float _tickAccumulator;
    private Hd2dSprite? _sprite;

    public void Configure(Vector3 initialVelocity, Vector3 forwardDir)
    {
        if (forwardDir.LengthSquared() < 0.0001f) forwardDir = Vector3.Forward;
        _forwardDir = new Vector3(forwardDir.X, 0f, forwardDir.Z);
        if (_forwardDir.LengthSquared() < 0.0001f) _forwardDir = Vector3.Forward;
        _forwardDir = _forwardDir.Normalized();
        _forwardPx = initialVelocity.Length() / VelocityScale;
        if (_forwardPx <= 0.01f) _forwardPx = 5f;
        _verticalPx = 0f;
        Velocity = _forwardDir * (_forwardPx * VelocityScale);
    }

    public override void _Ready()
    {
        AddToGroup("paper_airplane_projectile");
        var frames = Hd2dSprite.GetOrBuildSheet(SpriteName, 1, 1);
        if (frames.Length > 0)
        {
            _sprite = new Hd2dSprite
            {
                Name = "PaperAirplaneSprite",
                SpriteName = SpriteName,
                TotalFrames = 1,
                SheetColumns = 1,
                SheetRows = 1,
                IdleFrame = 0,
                WalkStartFrame = 0,
                WalkFrameCount = 0,
                AnimationFps = 1f,
                PixelWorldSize = PixelWorld,
                BottomOffsetY = -frames[0].Height * PixelWorld * 0.5f,
                AlwaysAnimate = false,
            };
            AddChild(_sprite);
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
        if (AgeTicks > MaxTicks)
        {
            Finish();
            return;
        }
        var main = GetTree()?.CurrentScene as Main;
        float wind = main?.WorldEvents?.WindSpeedCurrent ?? 0f;
        float stepPx = Mathf.Lerp(0.15f, 0.05f, Mathf.Abs(wind));
        // 2D timeLeft % 40 < 20: velocity.Y -= step (screen up) -> world +Up.
        _verticalPx += (AgeTicks % 40 < 20) ? stepPx : -stepPx;
        _verticalPx = Mathf.Clamp(_verticalPx, -2f, 2f);
        _forwardPx = Mathf.Clamp(_forwardPx + wind * 0.006f, -6f, 6f);
        Velocity = _forwardDir * (_forwardPx * VelocityScale) +
            Vector3.Up * (_verticalPx * VelocityScale);

        FluidType fluid = main?.FluidSystem?.GetFluidAt(GlobalPosition) ?? FluidType.None;
        if (fluid != FluidType.None)
        {
            WetKilled = true;
            Finish();
            return;
        }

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
                    var hit = tool.Raycast(GlobalPosition, dir, distance + 0.05f);
                    if (hit != null)
                    {
                        GlobalPosition += dir * Mathf.Max(0f, hit.Distance - 0.03f);
                        OnTerrainContact(main);
                        return;
                    }
                }
            }
            GlobalPosition += motion;
        }

        TryHitEntity(tickDt);
    }

    private void OnTerrainContact(Main? main)
    {
        TerrainLandings++;
        SoundManager.PlayLegacyNamedCue("Item_10", GlobalPosition);
        if (main?.SpawnManager != null && main.Network?.IsClient != true)
        {
            main.SpawnManager.SpawnDroppedItem(SourceItemId, 1, GlobalPosition);
            DroppedItemOnLanding = true;
        }
        Finish();
    }

    private void TryHitEntity(float tickDt)
    {
        if (OwnerPlayer == null) return;
        Vector3 dir = Velocity.LengthSquared() > 0.001f ? Velocity.Normalized() : Vector3.Forward;
        foreach (var entity in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (entity.GlobalPosition.DistanceTo(GlobalPosition) > 0.85f) continue;
            EntityHits++;
            bool crit = DamageCalculator.RollHitCrit(false, CritChance);
            entity.ReceiveDamage(Damage, dir, Knockback, DamageType.Ranged,
                playerAttack: true, respectInvincibility: true, crit: crit,
                rollDamageVariance: ApplyDamageVariance, armorPenetration: ArmorPenetration);
            Finish();
            return;
        }
    }

    private void Finish()
    {
        if (Finished) return;
        Finished = true;
        QueueFree();
    }
}
