using Godot;
using Terraria3D.audio;
using Terraria3D.entities.components;
using Terraria3D.items;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Base class for independent boss body parts / minions added for vanilla multi-part
/// boss fights (Destroyer Probes, Skeletron Prime arms, Plantera hooks/tentacles,
/// Golem head/fists, Lunatic Cultist clones and Phantasm Dragon).
/// Parts are owned by a <see cref="Boss"/> and cleaned up when it dies.
/// </summary>
public abstract partial class BossPart : Entity
{
    public Boss? OwnerBoss { get; set; }
    public string PartKind { get; set; } = string.Empty;
    public bool DisableContactDamage { get; set; }
    public int HurtSoundCount { get; private set; }
    public int DeathSoundCount { get; private set; }
    public int DustBurstsSpawned { get; private set; }
    public bool HasPartAudio => HurtSoundCount > 0 || DeathSoundCount > 0;

    protected float _partClock;
    private enemies.EnemyModel3D? _model3d;
    private Node3D? _partModel3d;
    private bool _partModel3dLookedUp;
    protected Main? MainScene => GetTree()?.CurrentScene as Main;
    protected Hd2dSprite? PartSprite => GetNodeOrNull<Hd2dSprite>("Hd2dSprite");

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("boss_minion");
        AddToGroup("boss_part");
        BossDamageTracker.RegisterMember(this);
        CollisionLayer = 1;
        CollisionMask = 0;
        if (DisableContactDamage)
            GetNodeOrNull<Area3D>("ContactArea")?.QueueFree();
        _model3d = enemies.EnemyModel3D.TryAttach(this);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (OwnerBoss == null)
        {
            if (this is not DestroyerProbe { DetachedFromOwner: true })
            {
                QueueFree();
                return;
            }
        }
        else if (!GodotObject.IsInstanceValid(OwnerBoss) || OwnerBoss.IsDead ||
                 OwnerBoss.IsQueuedForDeletion())
        {
            if (this is not DestroyerProbe probe || !probe.DetachFromOwner())
            {
                QueueFree();
                return;
            }
        }
        float dt = (float)delta;
        _partClock += dt;
        TickPart(dt);
        // Parts fly freely in 3D (vanilla boss parts ignore tiles/noGravity), so move all
        // three axes directly while keeping Entity's hit-flash timer updated.
        Vector3 step = Velocity;
        GlobalPosition += step * dt;
        _model3d?.Update(dt);
        if (_model3d == null &&
            PartKind is "SkeletronHand" or "WallOfFleshEye" or "MoonLordHead"
                or "MoonLordHandLeft" or "MoonLordHandRight" or "CultistClone")
        {
            if (!_partModel3dLookedUp)
            {
                _partModel3dLookedUp = true;
                _partModel3d = GetNodeOrNull<Node3D>("Model3D");
            }
            if (_partModel3d is { } part3d && GodotObject.IsInstanceValid(part3d))
            {
                Vector3 toPlayer = PlayerCenter - GlobalPosition;
                toPlayer.Y = 0f;
                if (toPlayer.LengthSquared() > 0.01f)
                {
                    float targetYaw = Mathf.Atan2(toPlayer.X, toPlayer.Z) - Rotation.Y;
                    part3d.Rotation = new Vector3(
                        part3d.Rotation.X,
                        Mathf.LerpAngle(part3d.Rotation.Y, targetYaw, Mathf.Min(1f, dt * 8f)),
                        part3d.Rotation.Z);
                }
            }
        }
        Velocity = Vector3.Zero;
        base._PhysicsProcess(delta);
    }

    protected abstract void TickPart(float dt);

    private bool UsesInvasionPartSfx => OwnerBoss?.TypeId is "MartianSaucer" or "PirateShip";

    private void SpawnInvasionPartDust(int dustId, int count, float scale, float speed = 1.5f,
        bool noGravity = false)
    {
        if (!UsesInvasionPartSfx || count <= 0) return;
        var main = MainScene;
        if (main == null || main.Network?.IsClient == true) return;
        bool martian = OwnerBoss?.TypeId == "MartianSaucer";
        if (VanillaDustBurst.Spawn(main, GlobalPosition + Vector3.Up * 0.25f, dustId, count, speed,
                0.72f, 0.6f, scale, martian ? "martian_boss_dust" : "pirate_boss_dust", noGravity) != null)
            DustBurstsSpawned++;
    }

    // Invasion parts play their own NPC_Hit_4 cue; other parts keep the generic hit cue.
    protected override bool ShouldPlayDefaultNpcHitSound => !UsesInvasionPartSfx;

    public override void OnDamage(int amount, Vector3 knockbackDir, float knockbackForce)
    {
        base.OnDamage(amount, knockbackDir, knockbackForce);
        if (IsDead || !UsesInvasionPartSfx) return;
        SoundManager.PlayNpcHit(4, GlobalPosition);
        HurtSoundCount++;
        // Vanilla HitEffect: 392/393/394/395 dust 228 scale 0.5, count = dmg/lifeMax*20;
        // NPC 492 only emits dust on death, not while alive.
        if (OwnerBoss?.TypeId == "MartianSaucer")
        {
            int hp = System.Math.Max(1, Health?.MaxHealth ?? 1);
            int count = System.Math.Max(1, (int)System.Math.Ceiling(amount / (double)hp * 20.0));
            SpawnInvasionPartDust(228, count, 0.5f, 1.5f);
        }
    }

    protected Vector3 PlayerCenter =>
        Player != null && GodotObject.IsInstanceValid(Player)
            ? Player.GlobalPosition + Vector3.Up * 0.7f
            : GlobalPosition + Vector3.Forward;

    protected BossHazardProjectile? SpawnPartHazard(Vector3 origin, Vector3 velocity, Color color,
        int damage, float radius = 0.3f, float life = 4f, string spriteName = "",
        int spriteFrames = 1, float spritePixel = 0.03f, float spriteFps = 8f,
        bool disableTerrainCollision = false)
    {
        var main = MainScene;
        if (main?.SpawnManager == null || main.Network?.IsClient == true) return null;
        int scaled = ScaleDifficultyDamage(damage);
        return main.SpawnManager.SpawnHostileProjectile(origin, velocity, color, scaled, radius, life,
            OwnerBoss?.Player ?? Player, spriteName, spriteFrames, spritePixel, spriteFps,
            disableTerrainCollision);
    }

    protected int ScaleDifficultyDamage(int baseDamage) => ScaleDamage(baseDamage, 1f);

    protected int ScaleDamage(int baseDamage, float expertDamageTweak)
    {
        string difficulty = MainScene?.WorldDifficulty ?? "Classic";
        float multiplier = difficulty switch
        {
            "Expert" => 2f * expertDamageTweak,
            "Master" or "Legendary" => 3f * expertDamageTweak,
            "Journey" => 0.5f,
            _ => 1f,
        };
        return System.Math.Max(1, (int)System.Math.Round(baseDamage * multiplier));
    }

    public static int ScaleMaxHealth(int baseHealth, string difficulty,
        float expertLifeTweak = 1f, float masterLifeTweak = 0.85f)
    {
        float lifeMult = 1f, tweakLife = 1f;
        if (difficulty == "Master" || difficulty == "Legendary")
        {
            lifeMult = difficulty == "Master" ? 3f : 4f;
            tweakLife = expertLifeTweak * masterLifeTweak;
        }
        else if (difficulty == "Expert")
        {
            lifeMult = 2f;
            tweakLife = expertLifeTweak;
        }
        else if (difficulty == "Journey")
        {
            lifeMult = 0.5f;
        }
        return System.Math.Max(1, (int)System.Math.Round(baseHealth * lifeMult * tweakLife));
    }

    public override void OnDeath()
    {
        if (UsesInvasionPartSfx)
        {
            SoundManager.PlayNpcKill(14, GlobalPosition);
            DeathSoundCount++;
            // Vanilla HitEffect: Saucer parts 30x dust 228 scale 0.5; NPC 492 7x dust 31 scale 1.5.
            if (OwnerBoss?.TypeId == "MartianSaucer")
                SpawnInvasionPartDust(228, 30, 0.5f, 2.0f);
            else
                SpawnInvasionPartDust(31, 7, 1.5f, 2.1f);
        }
        OnPartDied();
        MainScene?.Network?.NotifyEntityDied(this);
        QueueFree();
    }

    protected virtual void OnPartDied()
    {
        OwnerBoss?.NotifyBossPartDied(this);
    }
}
