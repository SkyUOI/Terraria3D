using System.Collections.Generic;
using Godot;
using Terraria3D.achievements;
using Terraria3D.entities.components;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D.entities;

/// <summary>
/// Abstract base class for all living game entities (enemies, NPCs, bosses).
/// Provides shared physics (CharacterBody3D), health, AI, and loot plumbing.
/// Child node references are exported and set in the editor.
/// </summary>
public abstract partial class Entity : CharacterBody3D, IDamageable
{
    /// <summary>Internal type ID used to look up EntityRegistry data.</summary>
    [Export]
    public string TypeId { get; set; } = string.Empty;

    // --- Child node references (set in editor) ---

    [Export]
    public CollisionShape3D HitCollider { get; set; }

    [Export]
    public MeshInstance3D BodyMesh { get; set; }

    [Export]
    public HealthComponent Health { get; set; }

    [Export]
    public AiController Ai { get; set; }

    [Export]
    public LootComponent Loot { get; set; }

    /// <summary>Scene template for dropped items (set by SpawnManager).</summary>
    [Export]
    public PackedScene DroppedItemScene { get; set; }

    /// <summary>Parent node under which dropped items are spawned.</summary>
    [Export]
    public Node3D DropParent { get; set; }

    /// <summary>Reference to the player (set by SpawnManager) for item pickup.</summary>
    [Export]
    public Player Player { get; set; }

    // --- Exported stats (overridden by EntityRegistry on spawn) ---
    [Export]
    public float MoveSpeed { get; set; } = 2.0f;

    [Export]
    public int ContactDamage { get; set; } = 5;

    [Export]
    public float AggroRange { get; set; } = 12.0f;

    [Export]
    public bool IsFlying { get; set; }

    public bool SpawnedFromStatue { get; set; }

    /// <summary>
    /// When true, <see cref="_Ready"/> skips applying EntityRegistry base stats. Code-built
    /// event enemies set this after pre-computing difficulty-scaled stats and sprite data.
    /// </summary>
    public bool SkipRegistryDefaults { get; set; }

    /// <summary>Is this entity dead (health ≤ 0)?</summary>
    public bool IsDead => Health != null && Health.IsDead;

    /// <summary>
    /// Vanilla NPC.takenDamageMultiplier: post-defense multiplier applied to
    /// incoming damage. Defaults to 1; Solar Selenian 419 sets 3 while dashing.
    /// </summary>
    public virtual float DamageTakenMultiplier => 1f;

    /// <summary>Regression/showcase hook for the global 1/100 PirateMap death roll (-1 = random).</summary>
    public int PirateMapRollOverride { get; set; } = -1;

    /// <summary>Regression/showcase hooks for global Halloween 1/2000 death rolls (-1 = random).</summary>
    public int HalloweenMacheteRollOverride { get; set; } = -1;
    public int HalloweenGloveRollOverride { get; set; } = -1;

    /// <summary>Regression/showcase hook for the global yoyo rule rolls (0 succeeds, -1 = random).</summary>
    public int YoyoDropRollOverride { get; set; } = -1;

    /// <summary>Regression/showcase hook for the global Living Fire Block 1/50 roll (0 succeeds, -1 = random).</summary>
    public int LivingFireRollOverride { get; set; } = -1;

    /// <summary>While true, damage is ignored (e.g. Brain of Cthulhu protected by living Creepers).</summary>
    public bool DamageImmune { get; set; }

    /// <summary>Vanilla NPC.immortal (Training Dummy): hits show damage/DPS/recoil but never reduce life.</summary>
    public bool Immortal { get; set; }

    public override void _Ready()
    {
        base._Ready();

        // Apply data from EntityRegistry if TypeId is set
        if (!SkipRegistryDefaults && !SpawnedFromStatue && !string.IsNullOrEmpty(TypeId) && EntityRegistry.Exists(TypeId))
        {
            var data = EntityRegistry.Get(TypeId);
            var scaled = enemies.NpcDifficultyScaling.ApplyForEntity(this, TypeId, data);
            if (Health != null)
            {
                Health.MaxHealth = scaled.LifeMax;
                Health.Defense = scaled.Defense;
                Health.KnockbackResistance = scaled.KnockbackResistance;
                Health.CurrentHealth = scaled.LifeMax;
            }
            MoveSpeed = data.MoveSpeed;
            ContactDamage = scaled.Damage;
            AggroRange = data.AggroRange;
            IsFlying = data.IsFlying;
        }

        // Propagate config to AI controller
        if (Ai != null)
        {
            Ai.AggroRange = AggroRange;
            Ai.Entity = this;
        }

        // Connect health signals
        if (Health != null)
        {
            Health.Died += OnDied;
        }

        // Setup contact damage Area3D only for entities capable of dealing contact damage
        if (ContactDamage > 0 && this is not npcs.Npc && this is not AmbientCritter)
            SetupContactDamage();
    }

    private float _hitFlashTimer;

    private readonly Dictionary<string, float> _entityDebuffs = new();
    private readonly List<string> _debuffKeysScratch = new(4);
    private float _debuffDotAccumulator;
    private float _statusVfxTimer;
    public int StatusVfxPulses { get; private set; }

    public bool HasDebuff(string debuffId) =>
        _entityDebuffs.TryGetValue(debuffId, out float remaining) && remaining > 0f;

    public float GetDebuffRemaining(string debuffId) =>
        _entityDebuffs.TryGetValue(debuffId, out float remaining) ? remaining : 0f;

    public void ApplyEntityDebuff(string debuffId, float seconds)
    {
        if (string.IsNullOrEmpty(debuffId) || seconds <= 0f) return;
        float existing = _entityDebuffs.TryGetValue(debuffId, out float value) ? value : 0f;
        _entityDebuffs[debuffId] = Mathf.Max(existing, seconds);
        if (Health != null) Health.DefensePenalty = ComputeArmorPenetrationDebuffs();
    }

    private int ComputeArmorPenetrationDebuffs()
    {
        int armorPenetration = 0;
        if (HasDebuff("Ichor")) armorPenetration += 15;
        if (HasDebuff("BrokenArmor")) armorPenetration += 20;
        if (HasDebuff("BetsysCurse")) armorPenetration += 40;
        return armorPenetration;
    }

    public void ClearEntityDebuffsForTest()
    {
        _entityDebuffs.Clear();
        _debuffDotAccumulator = 0f;
        _statusVfxTimer = 0f;
        if (Health != null) Health.DefensePenalty = 0;
    }

    public void AdvanceDebuffsForTest(float delta) => UpdateDebuffs(delta);

    private float EntityDebuffDps(string debuffId)
    {
        if (debuffId == "DryadsBane")
        {
            var main = GetTree()?.CurrentScene as Main;
            var ctx = Ai007Town.BuildWorldProgressionContext(main, 0, 0, 0,
                dryadWard: false, tipsy: false);
            return Ai007Town.ComputeDryadsBaneDamagePerSecond(in ctx);
        }
        return EntityStaticDebuffDps(debuffId);
    }

    private static float EntityStaticDebuffDps(string debuffId) => debuffId switch
    {
        "Poisoned" => 6f,        // vanilla DOTTally AddPoison(12): 1 damage / 10 ticks
        "OnFire" => 4f,          // AddFlamable(8): 1 damage / 15 ticks
        "OnFire3" => 4f,         // Hellfire uses the same -8 lifeRegen rate as OnFire in Player.UpdateLifeRegen
        "Frostburn" => 8f,       // Buffs.json Frostburn damagePerSec
        "ShadowFlame" => 8f,     // Shadowflame DoT approximation (buff 153)
        "CursedInferno" => 24f,  // AddFlamable(48, 10): 10 damage / 25 ticks
        "Venom" => 30f,          // AddPoison(60, 15): 15 damage / 30 ticks
        "PotentAcid" => 90f,     // AddPoison(180, 60): 60 damage / 40 ticks
        "StardustCellBleed" => 20f, // Buff 183 celled: AddStackedProjectile(614, 20, 1)
        _ => 0f,
    };

    /// <summary>Afflictions that use DOTTally.AddPoison/AddFlamable/AddBloodLoss (SupportAcceleration).</summary>
    private static bool IsAcceleratePoisonsBoostable(string debuffId) =>
        debuffId is "Poisoned" or "OnFire" or "OnFire3" or "Frostburn" or "CursedInferno" or
            "ShadowFlame" or "Venom" or "PotentAcid" or "ChlorophyteSpore";

    private void UpdateDebuffs(float delta)
    {
        if (delta <= 0f) return;
        if (_entityDebuffs.Count == 0)
        {
            if (Health != null) Health.DefensePenalty = 0;
            _debuffDotAccumulator = 0f;
            _statusVfxTimer = 0f;
            return;
        }
        // Debuffs are removed below after their remaining time elapses; refresh the
        // vanilla checkArmorPenetration contributions afterwards (see below).
        float totalDps = 0f;
        float boostableDps = 0f;
        _debuffKeysScratch.Clear();
        foreach (string key in _entityDebuffs.Keys)
            _debuffKeysScratch.Add(key);
        for (int i = 0; i < _debuffKeysScratch.Count; i++)
        {
            string id = _debuffKeysScratch[i];
            float remaining = _entityDebuffs[id] - delta;
            if (remaining <= 0f)
                _entityDebuffs.Remove(id);
            else
            {
                _entityDebuffs[id] = remaining;
                float dps = EntityDebuffDps(id);
                totalDps += dps;
                if (IsAcceleratePoisonsBoostable(id))
                    boostableDps += dps;
            }
        }
        // Vanilla NPC.UpdateNPC_BuffApplyDOTs with acceleratePoisons:
        // num2 = (total - boostable) + int(boostable * 2f).
        if (HasDebuff("AcceleratePoisons") && boostableDps > 0f)
            totalDps += boostableDps;
        if (Health != null) Health.DefensePenalty = ComputeArmorPenetrationDebuffs();
        if (totalDps > 0f && Health != null && !IsDead)
        {
            _debuffDotAccumulator += totalDps * delta;
            int damage = (int)_debuffDotAccumulator;
            if (damage > 0)
            {
                _debuffDotAccumulator -= damage;
                int hpBefore = Health.CurrentHealth;
                Health.ApplyTrueDamage(damage);
                int dealt = System.Math.Max(0, hpBefore - Health.CurrentHealth);
                if (dealt > 0)
                    entities.bosses.BossDamageTracker.RecordDamage(this, dealt, null, playerAttack: false);
            }
        }
        bool lovestruck = HasDebuff("Lovestruck");
        bool stinky = HasDebuff("Stinky");
        bool slimed = HasDebuff("Slimed");
        if (lovestruck || stinky || slimed)
        {
            _statusVfxTimer -= delta;
            if (_statusVfxTimer <= 0f)
            {
                _statusVfxTimer = 0.3f;
                StatusVfxPulses++;
                if (GetTree()?.CurrentScene is Main statusMain)
                {
                    if (lovestruck)
                        entities.bosses.DeerclopsDustBurst.Spawn(statusMain, GlobalPosition + Vector3.Up * 0.85f, 3,
                            new Color(1f, 0.35f, 0.55f), 1.1f, 0.4f, 0.6f, 0.06f, "flask_lovestruck_vfx");
                    if (stinky)
                        entities.bosses.DeerclopsDustBurst.Spawn(statusMain, GlobalPosition + Vector3.Up * 0.65f, 4,
                            new Color(0.45f, 0.78f, 0.25f), 0.9f, 0.45f, 0.65f, 0.065f, "flask_stinky_vfx");
                    if (slimed)
                        entities.bosses.DeerclopsDustBurst.Spawn(statusMain, GlobalPosition + Vector3.Up * 0.85f, 3,
                            new Color(0.05f, 0.35f, 1.0f), 0.75f, 0.3f, 0.55f, 0.055f, "slimegun_slimed_vfx");
                }
            }
        }
        else
        {
            _statusVfxTimer = 0f;
        }
    }

    protected bool TickEntityBaseStatus(float delta)
    {
        if (IsDead) return false;
        UpdateDebuffs(delta);
        if (IsDead) return false;

        // Statue spawns consume zero natural spawn slots but share the normal despawn range.
        if (SpawnedFromStatue && Player?.MainScene is { } world &&
            GlobalPosition.DistanceTo(Player.GlobalPosition) > world.SpawnManager.DespawnRange)
        {
            world.Network?.NotifyEntityDied(this);
            QueueFree();
            return false;
        }

        if (_hitFlashTimer > 0f)
        {
            _hitFlashTimer -= delta;
            if (_hitFlashTimer <= 0f)
                RestoreHitTint();
        }

        return true;
    }

    public override void _PhysicsProcess(double delta)
    {
        base._PhysicsProcess(delta);
        entities.bosses.BossDamageTracker.Tick();
        if (!TickEntityBaseStatus((float)delta)) return;
        TickContactDamage();

        // Apply gravity unless flying
        if (!IsFlying && !IsOnFloor())
        {
            Velocity += GetGravity() * (float)delta;
        }
        else if (IsFlying)
        {
            Velocity = new Vector3(Velocity.X, 0, Velocity.Z);
        }

        MoveAndSlide();
    }

    private bool _bannerInteraction;

    // --- IDamageable implementation ---

    /// <summary>
    /// Entity type used for player info-creature hit tracking and banner damage/credit.
    /// Worm body segments credit their head so a single banner applies to the whole worm.
    /// </summary>
    protected virtual string DamageCreditTypeId => TypeId;

    /// <summary>Propagate player interaction (banner credit) when a worm segment dies and kills its head.</summary>
    internal void InheritBannerCreditFrom(Entity other)
    {
        if (other._bannerInteraction)
            _bannerInteraction = true;
    }

    public void TakeDamage(int amount, Vector3 knockbackDirection, float knockbackForce, DamageType type) =>
        ReceiveDamage(amount, knockbackDirection, knockbackForce, type, playerAttack: true);

    public void TakeDamage(int amount, Vector3 knockbackDirection, float knockbackForce, DamageType type,
        bool crit, bool rollDamageVariance = false, int armorPenetration = 0,
        float invincibilitySeconds = -1f) =>
        ReceiveDamage(amount, knockbackDirection, knockbackForce, type, playerAttack: true,
            crit: crit, rollDamageVariance: rollDamageVariance, armorPenetration: armorPenetration,
            invincibilitySeconds: invincibilitySeconds);

    internal void ReceiveDamage(int amount, Vector3 knockbackDirection, float knockbackForce, DamageType type,
        bool playerAttack, bool respectInvincibility = true, bool crit = false,
        bool rollDamageVariance = false, int armorPenetration = 0, string? attackerName = null,
        float invincibilitySeconds = -1f, bool triggerOnHit = true)
    {
        if (Health == null || IsDead || DamageImmune) return;

        int lifeBeforeHit = Health.CurrentHealth;
        Vector3 hitCenter = GlobalPosition + Vector3.Up * 0.7f;
        bool titaniumStormBlockedTarget = TypeId == "TargetDummy" || SpawnedFromStatue;
        string? remoteAttacker = playerAttack
            ? (GetTree()?.CurrentScene as Main)?.Network?.BannerAttacker
            : null;
        if (!string.IsNullOrWhiteSpace(remoteAttacker) && string.IsNullOrWhiteSpace(attackerName))
            attackerName = remoteAttacker;
        float attackerLuck = playerAttack && string.IsNullOrWhiteSpace(remoteAttacker) &&
            Player != null && GodotObject.IsInstanceValid(Player) ? Player.Luck : 0f;

        // Health emits Died synchronously, so mark participation before the lethal hit.
        if (playerAttack && (respectInvincibility ? !Health.IsInvincible : true) && amount > 0 &&
            Player != null && GodotObject.IsInstanceValid(Player) &&
            type is DamageType.Melee or DamageType.Ranged or DamageType.Magic or DamageType.Summon)
        {
            _bannerInteraction = true;
            string creditTypeId = DamageCreditTypeId;
            Player.NoteInfoCreatureHit(creditTypeId);
            amount = Player.BannerDamage(creditTypeId, amount, incoming: false);
        }
        if (playerAttack && Player != null && GodotObject.IsInstanceValid(Player) && Player.HasBuff("Titan") &&
            type is DamageType.Melee or DamageType.Ranged or DamageType.Magic or DamageType.Summon)
            knockbackForce *= Player.KnockbackMultiplier;
        bool applied;
        int actualDmg;
        if (Immortal)
        {
            applied = Health.TakeImmortalHit(amount, type, knockbackDirection, knockbackForce,
                respectInvincibility, out actualDmg, out _, crit, rollDamageVariance, attackerLuck, armorPenetration);
        }
        else
        {
            int hpBefore = Health.CurrentHealth;
            applied = Health.TakeDamage(amount, type, knockbackDirection, knockbackForce, respectInvincibility,
                crit, rollDamageVariance, attackerLuck, armorPenetration, invincibilitySeconds,
                damageTakenMultiplier: DamageTakenMultiplier);
            // Cap at remaining life like vanilla NPCDamageTracker.AddDamage(Math.Min(damage, npc.life)),
            // but use the computed hit damage because death-sequence handlers (Moon Lord core) may
            // restore CurrentHealth inside the Damaged callback.
            int dealt = Health.LastDamageTaken;
            actualDmg = applied ? System.Math.Max(1, System.Math.Min(hpBefore, dealt)) : 0;
        }
        if (applied)
        {
            if (playerAttack && Player != null && GodotObject.IsInstanceValid(Player) &&
                type is DamageType.Melee or DamageType.Ranged or DamageType.Magic or DamageType.Summon)
                Player.RecordInfoDamage(actualDmg);
            if (actualDmg > 0 && !IsDead && triggerOnHit && playerAttack && Player != null &&
                GodotObject.IsInstanceValid(Player) &&
                type is DamageType.Melee or DamageType.Ranged or DamageType.Magic or DamageType.Summon)
                Player.NotifyStardustCellOnPlayerHit(this, actualDmg);
            if (actualDmg > 0)
            {
                entities.bosses.BossDamageTracker.RecordDamage(
                    this, actualDmg, attackerName, playerAttack &&
                    type is DamageType.Melee or DamageType.Ranged or DamageType.Magic or DamageType.Summon);
            }
            FloatingDamageText.Spawn(GetTree()?.CurrentScene, GlobalPosition, actualDmg, isPlayerHit: false);
            if (!IsDead && ShouldPlayDefaultNpcHitSound)
                audio.SoundManager.PlayNpcHit(GlobalPosition);
            _hitFlashTimer = 0.14f;
            SetHitTint(new Color(1f, 0.38f, 0.38f));

            if (!Immortal)
            {
                float kbScale = 1f - Mathf.Clamp(Health.KnockbackResistance, 0f, 1f);
                Velocity += knockbackDirection * knockbackForce * kbScale;
            }
            OnDamage(actualDmg, knockbackDirection, knockbackForce);
            // Vanilla Player.StatusToNPC / Projectile.StatusNPC catalystBand:
            // apply buff 398 AcceleratePoisons for 300 ticks on player hits.
            if (playerAttack && !IsDead && Player != null && GodotObject.IsInstanceValid(Player) &&
                Player.HasCatalystBandEffect)
                ApplyEntityDebuff("AcceleratePoisons", 300f / 60f);
            // Vanilla Player.OnHit (called by TryDoingOnHitEffects / melee hit) runs for
            // player-owned damage when the victim had more than 5 life before the hit.
            if (triggerOnHit && lifeBeforeHit > 5 && playerAttack && Player != null &&
                GodotObject.IsInstanceValid(Player) &&
                type is DamageType.Melee or DamageType.Ranged or DamageType.Magic or DamageType.Summon)
                Player.NotifyHardmodeArmorSetOnHit(titaniumStormBlockedTarget, hitCenter);
        }
    }

    private const string HitFlashBaseAlbedoMeta = "hit_flash_base_albedo";

    /// <summary>
    /// Update a body material's resting albedo color while keeping an active hit-flash overlay
    /// intact (the flash is restored to the latest base color instead of hard-coded white).
    /// </summary>
    public static void SetMaterialBaseAlbedo(StandardMaterial3D mat, Color color)
    {
        if (mat == null) return;
        if (mat.HasMeta(HitFlashBaseAlbedoMeta))
        {
            mat.SetMeta(HitFlashBaseAlbedoMeta, color);
            Color flash = mat.AlbedoColor;
            mat.AlbedoColor = new Color(flash.R, flash.G, flash.B, color.A);
            return;
        }
        mat.AlbedoColor = color;
    }

    private void SetHitTint(Color tint)
    {
        foreach (var mat in EnumerateHitTintMaterials())
        {
            // Remember the material's real resting color (slime gel tints, etc.) so the
            // hit flash restores it instead of flattening it to white.
            Color baseColor = mat.HasMeta(HitFlashBaseAlbedoMeta)
                ? mat.GetMeta(HitFlashBaseAlbedoMeta).AsColor()
                : mat.AlbedoColor;
            mat.SetMeta(HitFlashBaseAlbedoMeta, baseColor);
            mat.AlbedoColor = new Color(tint.R, tint.G, tint.B, baseColor.A);
        }
    }

    private void RestoreHitTint()
    {
        foreach (var mat in EnumerateHitTintMaterials())
        {
            if (!mat.HasMeta(HitFlashBaseAlbedoMeta)) continue;
            mat.AlbedoColor = mat.GetMeta(HitFlashBaseAlbedoMeta).AsColor();
            mat.RemoveMeta(HitFlashBaseAlbedoMeta);
        }
    }

    private IEnumerable<StandardMaterial3D> EnumerateHitTintMaterials()
    {
        if (BodyMesh?.MaterialOverride is StandardMaterial3D mat)
            yield return mat;
        foreach (var child in GetChildren())
        {
            if (child is MeshInstance3D mi && mi.MaterialOverride is StandardMaterial3D sm)
                yield return sm;
        }
    }

    // --- Movement helpers called by AiController ---

    /// <summary>Move in a normalised direction at MoveSpeed.</summary>
    public void MoveInDirection(Vector3 direction, float delta)
    {
        if (HasDebuff("Confused"))
            direction = new Vector3(-direction.X, 0f, -direction.Z);
        var vel = Velocity;
        vel.X = direction.X * MoveSpeed;
        vel.Z = direction.Z * MoveSpeed;
        Velocity = vel;
    }

    /// <summary>Steer toward a world-space point.</summary>
    public void MoveToward(Vector3 target, float delta)
    {
        Vector3 toTarget = target - GlobalPosition;
        toTarget.Y = 0;
        if (toTarget.Length() < 0.5f)
        {
            Velocity = new Vector3(0, Velocity.Y, 0);
            return;
        }
        MoveInDirection(toTarget.Normalized(), delta);
    }

    /// <summary>Stop horizontal movement.</summary>
    public void StopMoving()
    {
        Velocity = new Vector3(0, Velocity.Y, 0);
    }

    // --- Virtual callbacks for subclasses ---

    public virtual void PerformAttack(IDamageable target, double delta)
    {
        if (target == null || IsDead) return;
        Vector3 knockbackDir = (target.GlobalPosition - GlobalPosition).Normalized();
        DealContactDamage(target, knockbackDir, 4f);
    }

    private void DealContactDamage(IDamageable target, Vector3 direction, float force)
    {
        if (target is Player player)
        {
            if (player.IsDead || player.HasNoAggroForNpc(TypeId)) return;
            int damage = player.BannerDamage(TypeId, ContactDamage, incoming: true);
            int serialBefore = player.DamageTakenSerial;
            player.TakeDamage(damage, direction, force, DamageType.Contact,
                VanillaDeathMessages.ForEntity(this));
            float thornsScale = player.HasBuff("Thorns") ? 1f :
                player.HasBuff("DryadsWard") ? 0.5f : 0f;
            if (thornsScale > 0f && player.DamageTakenSerial != serialBefore && !IsDead)
            {
                int reflected = System.Math.Min(1000,
                    System.Math.Max(1, (int)(damage * thornsScale)));
                ReceiveDamage(reflected, -direction, 10f, DamageType.Contact, playerAttack: true);
            }
            return;
        }
        target.TakeDamage(ContactDamage, direction, force, DamageType.Contact);
    }

    /// <summary>Test/showcase hook: deliver one melee contact hit from this entity to the player.</summary>
    public void DealContactDamageToPlayerForTest(Player player, float force = 4f) =>
        DealContactDamage(player, (player.GlobalPosition - GlobalPosition).Normalized(), force);

    /// <summary>Called when the local player dies.</summary>
    public virtual void OnTargetPlayerDied(Player deadPlayer, bool anyOtherPlayerAlive)
    {
        Ai?.OnTargetPlayerDied(deadPlayer);
    }

    /// <summary>Called when a remote multiplayer player dies.</summary>
    public virtual void OnRemotePlayerDied(long peerId, bool anyOtherPlayerAlive)
    {
    }

    /// <summary>Resolve the best aggro target using vanilla weighted distance across local and remote players.</summary>
    protected AggroTarget ResolveAggroTarget(
        float maxRangeMeters = float.MaxValue,
        bool isBoss = false,
        bool hasOldTarget = false,
        bool hasDirection = true) =>
        AggroSystem.SearchForTarget(this, maxRangeMeters, isBoss, hasOldTarget, hasDirection);

    public virtual void OnDamage(int amount, Vector3 knockbackDir, float knockbackForce)
    {
        GD.Print($"[Entity] {TypeId} took {amount} damage, HP: {Health?.CurrentHealth}");
    }

    /// <summary>
    /// True when the subclass relies on the generic NPC_Hit_1 base cue. Subclasses
    /// that play their own vanilla HitSound override this to avoid a duplicate cue.
    /// </summary>
    protected virtual bool ShouldPlayDefaultNpcHitSound => true;

    /// <summary>
    /// True when the subclass relies on the generic NPC_Killed_1 base cue. Subclasses
    /// that play their own vanilla DeathSound override this to avoid a duplicate cue.
    /// </summary>
    protected virtual bool ShouldPlayDefaultNpcKillSound => true;

    public virtual void OnDeath()
    {
        GD.Print($"[Entity] {TypeId} died");
        if (ShouldPlayDefaultNpcKillSound)
            audio.SoundManager.PlayNpcKill(GlobalPosition);

        // Hook: notify mods before loot drops
        modding.hooks.HookManager.Fire("OnPreKill", this);

        // Trigger first-kill achievement
        AchievementManager.Unlock("FIRST_KILL");

        Main? mainScene = GetTree()?.CurrentScene as Main;
        mainScene?.Network?.NotifyEntityDied(this);
        if (TypeId == "Clown" && !SpawnedFromStatue)
            mainScene?.MarkBossDefeated("Clown");

        if (Loot != null && DroppedItemScene != null && Player != null)
        {
            // Hook: allow mods to modify loot table
            var lootList = new System.Collections.Generic.List<components.LootEntry>(Loot.LootTable);
            modding.hooks.HookManager.Fire("ModifyLoot", this, lootList);

            var drops = Loot.Roll(lootList);
            foreach (var (itemId, amount) in drops)
            {
                if (!ItemRegistry.Exists(itemId)) continue;

                var item = DroppedItemScene.Instantiate<DroppedItem>();
                item.ItemId = itemId;
                item.Amount = amount;
                item.Target = Player;
                var parentNode = DropParent ?? GetParent();
                item.Position = parentNode is Node3D p3d ? p3d.ToLocal(GlobalPosition) : GlobalPosition;
                parentNode.AddChild(item);
                mainScene?.Network?.TrackHostDrop(item);
                GD.Print($"[Entity] {TypeId} dropped {amount}x {itemId}");
            }
        }

        // Lucky Coin accessory: 1/5 chance on enemy death for 1-10 extra coins.
        if (!SpawnedFromStatue && Player != null && GodotObject.IsInstanceValid(Player))
            Player.TryDropLuckyCoin(GlobalPosition + Vector3.Up * 0.35f);

        // Vanilla global drop: Hardmode ocean-surface enemy deaths roll PirateMap at 1/100.
        if (!SpawnedFromStatue && mainScene?.Network?.IsClient != true)
            PirateMapDropRules.TryDropPirateMap(this, PirateMapRollOverride);

        // Vanilla global Halloween drops: BloodyMachete 1/2000, then BladedGlove 1/2000 on failure.
        if (!SpawnedFromStatue && mainScene?.Network?.IsClient != true)
            HalloweenDropRules.TryDropHalloweenWeapons(this, HalloweenMacheteRollOverride, HalloweenGloveRollOverride);

        // Vanilla global yoyo drops: Cascade / Amarok / Yelets / HelFire.
        if (!SpawnedFromStatue && mainScene?.Network?.IsClient != true)
            YoyoDropRules.TryDropYoyos(this, YoyoDropRollOverride);

        // Vanilla global Living Fire Block drop: Hardmode Underworld enemies 1/50 for 20-50 blocks.
        if (!SpawnedFromStatue && mainScene?.Network?.IsClient != true)
            LivingFireDropRules.TryDropLivingFire(this, LivingFireRollOverride);

        if (_bannerInteraction && !IsInGroup("boss") && GodotObject.IsInstanceValid(Player))
        {
            _bannerInteraction = false;
            Player.CreditBannerKill(TypeId);
        }

        // World events (Slime Rain / Goblin Invasion) listen to real enemy deaths.
        if (!SpawnedFromStatue && !IsInGroup("boss") && mainScene != null)
            mainScene.WorldEvents?.RecordEnemyKill(TypeId);

        // Blood and Gore (vanilla ChildSafety.Disabled / GoreVisualsAllowed) 3D mapping:
        // emit a short-lived vanilla blood dust burst from defeated enemies.
        if (GameSettings.GoreVisualsAllowed && mainScene != null &&
            (IsInGroup("enemy") || IsInGroup("boss")) && !IsInGroup("boss_minion"))
        {
            VanillaDustBurst.Spawn(mainScene, GlobalPosition + Vector3.Up * 0.4f, 5,
                IsInGroup("boss") ? 16 : 8, 2.0f, 0.8f, 0.6f, 1f, "gore_blood");
        }

        // Hook: notify mods after death processing
        modding.hooks.HookManager.Fire("OnKill", this);

        QueueFree();
    }

    private void OnDied()
    {
        OnDeath();
    }

    /// <summary>Create Area3D child for contact damage detection.</summary>
    private void SetupContactDamage()
    {
        var contactArea = new Area3D { Name = "ContactArea" };
        var contactShape = new CollisionShape3D();
        contactShape.Shape = new SphereShape3D { Radius = 1.2f };
        contactArea.AddChild(contactShape);
        AddChild(contactArea);
        contactArea.BodyEntered += OnContactBodyEntered;
        _contactArea = contactArea;
        _contactShape = contactShape;
    }

    private Area3D? _contactArea;
    private CollisionShape3D? _contactShape;

    /// <summary>
    /// Resize the contact area after entity-specific collider setup (bosses use their
    /// scaled 3D HitCollider so touching the body actually reaches the damage area).
    /// </summary>
    protected void ConfigureContactDamageShape(Shape3D shape)
    {
        if (_contactShape != null && shape != null)
            _contactShape.Shape = shape;
    }

    /// <summary>
    /// Vanilla NPCs check player contact every tick, not only on the frame the bodies first
    /// overlap. Re-check current overlaps so staying inside a boss keeps dealing contact
    /// damage as soon as the player's invincibility frames expire.
    /// </summary>
    private void TickContactDamage()
    {
        if (_contactArea == null || IsDead || ContactDamage <= 0)
            return;
        foreach (Node3D body in _contactArea.GetOverlappingBodies())
            TryContactDamage(body);
    }

    /// <summary>Deal contact damage when a body enters the contact area.</summary>
    private void OnContactBodyEntered(Node3D body) => TryContactDamage(body);

    private void TryContactDamage(Node3D body)
    {
        if (IsDead || ContactDamage <= 0 || body is not IDamageable target) return;
        if (body is Player p && (p.IsDead || p.HasNoAggroForNpc(TypeId))) return;
        if (target.IsDead) return;
        // Don't damage our own hitbox children (e.g. Destroyer body/tail segments), other entities,
        // or client-side network mirrors.
        if (body == this || IsAncestorOf(body)) return;
        if (body is Entity || body.IsInGroup("network_proxy")) return;
        // Independent boss hitboxes/parts must not damage each other.
        if (body is bosses.DestroyerSegmentHitbox || body is bosses.BossPart || body is bosses.PlanteraBulb) return;
        Vector3 knockbackDir = (body.GlobalPosition - GlobalPosition).Normalized();
        DealContactDamage(target, knockbackDir, 3f);
    }
}
