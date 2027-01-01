using System;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities.components;
using Terraria3D.items;

namespace Terraria3D.entities;

/// <summary>
/// Vanilla Martian Officer (NPC 383) Force Bubble (NPC 384, "Bubble Shield", AI_072):
/// 1000 HP / 20 defense / 1-frame NPC_384 sheet. It follows the owning officer exactly,
/// prevents damage to the officer while alive, and is unavailable for 180 ticks (3 s)
/// after being destroyed (the officer is briefly vulnerable before the bubble reforms).
/// Hit/death uses authentic NPC_Hit_43 / NPC_Killed_45 audio and cyan bubble dust.
/// </summary>
public partial class MartianForceBubble : Entity
{
    public MartianEnemy? OwnerOfficer { get; set; }
    public int NpcId => 384;
    public int HurtSoundCount { get; private set; }
    public int DeathSoundCount { get; private set; }
    public int DustBurstsSpawned { get; private set; }
    public bool HasBubbleAudio => HurtSoundCount > 0 || DeathSoundCount > 0;

    private float _pulseClock;
    private float _flashRestoreTimer;
    private OmniLight3D? _light;
    private enemies.EnemyModel3D? _model3d;
    private Ai072State _ai072State = new() { Active = true, Mode = Ai072Mode.Following };
    private readonly Ai072Events _ai072Events = new();
    private bool _vanishStarted;

    public static MartianForceBubble? Spawn(Main? main, MartianEnemy? owner, Vector3 worldPos)
    {
        if (main == null || owner == null || main.Network?.IsClient == true)
            return null;
        string difficulty = main.WorldDifficulty ?? "Classic";
        float lifeMult = difficulty switch
        {
            "Journey" => 0.5f,
            "Expert" => 2f,
            "Master" or "Legendary" => 3f,
            _ => 1f,
        };
        int maxLife = Math.Max(1, (int)Math.Round(1000f * lifeMult));
        var bubble = new MartianForceBubble
        {
            Name = "MartianForceBubble",
            TypeId = "MartianEnemy_384",
            OwnerOfficer = owner,
            Player = main.Player,
            ContactDamage = 0,
            MoveSpeed = 0f,
            AggroRange = 0f,
            IsFlying = true,
        };
        var health = new HealthComponent
        {
            Name = "Health",
            MaxHealth = maxLife,
            CurrentHealth = maxLife,
            Defense = 20,
            KnockbackResistance = 1f,
        };
        bubble.AddChild(health);
        bubble.Health = health;
        bubble.AddChild(new CollisionShape3D
        {
            Name = "HitCollider",
            // Vanilla NPC 384 width 18 / height 40 (same hitbox size as the officer),
            // mapped with the same pixel scale used by PirateEnemy/MartianEnemy.
            Shape = new CapsuleShape3D
            {
                Radius = Mathf.Max(0.32f, 18f * 0.03125f * 0.42f),
                Height = Mathf.Max(1.0f, 40f * 0.03125f),
            },
        });
        var raw = LocalAssets.RawImage("NPC_384");
        float frameH = raw == null ? 52f : raw.GetHeight();
        var sprite = new Hd2dSprite
        {
            Name = "Hd2dSprite",
            SpriteName = "NPC_384",
            TotalFrames = 1,
            SheetColumns = 1,
            SheetRows = 1,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = 0,
            AnimationFps = 1f,
            PixelWorldSize = 0.03125f,
            BottomOffsetY = -frameH * 0.03125f * 0.5f,
            AlwaysAnimate = false,
        };
        bubble.AddChild(sprite);
        bubble.BodyMesh = sprite.GetNodeOrNull<MeshInstance3D>("Hd2dQuad");
        var parent = main.SpawnManager?.EntitiesContainer ?? (Node)main;
        parent.AddChild(bubble);
        bubble.GlobalPosition = worldPos;
        bubble.CollisionMask = 0;
        main.Network?.TrackHostEntity(bubble);
        return bubble;
    }

    private void SetupBubbleVisual()
    {
        // Must run in _Ready: Hd2dSprite.Rebuild creates Hd2dQuad and its lit
        // AlphaScissor material on entering the tree. The vanilla NPC_384 pixels are
        // teal glass with alpha ~0.61; switch to an unshaded alpha-blended bubble
        // so the protected Martian Officer remains visible inside the shield.
        var sprite = GetNodeOrNull<Hd2dSprite>("Hd2dSprite");
        BodyMesh ??= sprite?.GetNodeOrNull<MeshInstance3D>("Hd2dQuad");
        var mesh = BodyMesh;
        if (mesh?.MaterialOverride is StandardMaterial3D mat)
        {
            RestoreBubbleMaterial(mat);
            mat.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
            mat.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
            mat.NormalEnabled = false;
            mat.RenderPriority = 2;
        }
        _light = new OmniLight3D
        {
            Name = "ForceBubbleLight",
            LightColor = new Color(0.1f, 0.5f, 0.7f),
            LightEnergy = 1.5f,
            OmniRange = 5.0f,
            ShadowEnabled = false,
        };
        AddChild(_light);
    }

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("martian_force_bubble");
        AddToGroup("enemy");
        SetupBubbleVisual();
        _model3d = enemies.EnemyModel3D.TryAttach(this, "ForceBubble");
    }

    private void SpawnDust(int count, float speed = 1.2f)
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main == null || main.Network?.IsClient == true || count <= 0) return;
        if (VanillaDustBurst.Spawn(main, GlobalPosition + Vector3.Up * 0.2f, 226, count, speed,
                0.55f, 0.6f, 0.5f, "martian_enemy_dust") != null)
            DustBurstsSpawned++;
    }

    private static void RestoreBubbleMaterial(StandardMaterial3D mat)
    {
        mat.AlbedoColor = new Color(0.78f, 0.98f, 1f, 0.92f);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (IsDead) return;
        base._PhysicsProcess(delta);
        float dt = (float)delta;
        _pulseClock += dt;
        if (_flashRestoreTimer > 0f)
        {
            // Entity.TakeDamage sets the shared hit-flash red then resets to white
            // after 0.14 s; restore the translucent cyan glass tint right after.
            _flashRestoreTimer -= dt;
            if (_flashRestoreTimer <= 0f && BodyMesh?.MaterialOverride is StandardMaterial3D mat)
                RestoreBubbleMaterial(mat);
        }
        var owner = OwnerOfficer;
        bool ownerActive = owner != null && GodotObject.IsInstanceValid(owner) &&
            !owner.IsDead && !owner.IsQueuedForDeletion();
        var aiCtx = new Ai072Context
        {
            OwnerActive = ownerActive,
            OwnerTypeIsOfficer383 = owner != null && owner.NpcId == Ai072OwnerNpcId,
        };
        _ai072State = StepAi072(_ai072State, aiCtx, _ai072Events);
        if (_ai072Events.Deactivate)
        {
            VanishWithOwner();
            return;
        }
        if (_ai072Events.ZeroVelocity)
            Velocity = Vector3.Zero;
        // 2D->3D mapping: vanilla draws the bubble centered on its officer (NPC.aiStyle 72
        // copies position = officer.Center). Because both Hd2dSprite billboards occupy the
        // same plane in 3D, bias the bubble ~0.12 units toward the active camera so the
        // alpha-blended glass reliably renders over the opaque officer without depth-fighting.
        Vector3 center = owner!.GlobalPosition;
        var camera = GetViewport()?.GetCamera3D();
        if (camera != null)
        {
            Vector3 toCamera = camera.GlobalPosition - center;
            Vector3 flat = new(toCamera.X, 0f, toCamera.Z);
            if (flat.LengthSquared() > 0.0001f)
                center += flat.Normalized() * 0.12f;
        }
        GlobalPosition = center;
        Velocity = Vector3.Zero;
        if (_light != null)
            _light.LightEnergy = 1.35f + Mathf.Sin(_pulseClock * 4.2f) * 0.25f;
    }

    protected override bool ShouldPlayDefaultNpcHitSound => false;

    /// <summary>
    /// Vanilla AI_072 owner-gone branch: life = 0, HitEffect() (70 dust 226), active = false.
    /// No NPC death sound is played by the active=false path.
    /// </summary>
    public void VanishWithOwner()
    {
        if (_vanishStarted || IsDead) return;
        _vanishStarted = true;
        SpawnDust(Ai072DeathDustCount, 1.8f);
        var main = GetTree()?.CurrentScene as Main;
        main?.Network?.NotifyEntityDied(this);
        QueueFree();
    }

    public override void OnDamage(int amount, Vector3 knockbackDir, float knockbackForce)
    {
        base.OnDamage(amount, knockbackDir, knockbackForce);
        if (IsDead) return;
        _flashRestoreTimer = 0.16f;
        SoundManager.PlayNpcHit(43, GlobalPosition);
        HurtSoundCount++;
        // Vanilla NPC 384 HitEffect: dust 226 count = dmg / lifeMax * 50, scale 0.5.
        int count = Ai072HitDustCount(amount, Health.MaxHealth);
        SpawnDust(count, 1.2f);
    }

    public override void OnDeath()
    {
        SoundManager.PlayNpcKill(45, GlobalPosition);
        DeathSoundCount++;
        // Vanilla NPC 384 death HitEffect: 70 dust 226, scale 0.5.
        SpawnDust(Ai072DeathDustCount, 1.8f);
        if (OwnerOfficer != null && GodotObject.IsInstanceValid(OwnerOfficer))
            OwnerOfficer.NotifyForceBubbleDestroyed(this);
        var main = GetTree()?.CurrentScene as Main;
        main?.Network?.NotifyEntityDied(this);
        QueueFree();
    }
}
