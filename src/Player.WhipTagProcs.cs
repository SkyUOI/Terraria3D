using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;
using Terraria3D.entities.bosses;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Internal per-hit plan produced by PrepareWhipTagHit and consumed after the
/// minion/sentry projectile applies its main damage (TagEffectStack.ModifyHit +
/// OnHit emulation).
/// </summary>
internal sealed class WhipTagProcPlan
{
    public bool DarkHarvest;
    public bool Rainbow;
    public bool Firecracker;
    public bool Flower;
    public bool Eel;
    public bool Possession;
    public bool SwordWhip;
    public bool Meteor;
    public bool ConstellationTagged;
    public int MeteorDamage;
    public int FirecrackerExplosionDamage;
    public int FlowerPetalCount;
    public int FlowerPetalDamage;
    public int EelChainCount;
    public int AddedFlatDamage;
    public float Multiplier = 1f;
    public float TagDamageMultiplier = 1f;
    public int TagBonus;
    public bool Crit;
    public int FinalDamage;
    public readonly List<string> ProcsToConsume = new();
}

/// <summary>
/// Vanilla 1.4.6.2 unique WhipTagEffect proc handling (TagEffectStack /
/// TagEffectState / WhipTagEffect_*.cs):
/// - Dark Harvest (ScytheWhip 4680): TagDamage 15, 4s, buff 311; every minion or
///   sentry hit on a tagged NPC procs Projectile 916 EdgyLightning (15 summon
///   tag damage, 3 pierce, 50 armor pen, extraUpdates 2).
/// - Firecracker (FireWhip 4912): tag applied and proc enabled on whip hit; next
///   minion/sentry hit multiplies total damage x2.75 and spawns Projectile 918
///   FireExplosion (2.75x base damage, original target immune to the explosion).
/// - Kaleidoscope (RainbowWhip 4914): TagDamage 20 / 10% crit / 4s; tagged minion
///   hits emit the RainbowRodHit particle burst.
/// - Vulgar Display of Flower (FlowerWhip 5477): TagDamage 9 / 4s; proc enabled on
///   whip hit; next minion/sentry hit spawns 3..6 Projectile 1038 petals with
///   damage ceil((int)(base*2.25)/count), 50 armor pen, and 30-update immunity on
///   the original victim.
/// - Electric Eel (EelWhip 5478): TagDamage 12 / 5% crit / 4s; proc enabled on whip
///   hit; on proc hits up to 5 other NPCs within 450px for 20 damage each, plays
///   Sound NPCHit34, and adds 50 + 50*num flat damage to the triggering hit.
/// - Possession (MoonLordWhip 5480): TagDamage 25 / 10% crit / 4s; proc enabled on
///   whip hit; on proc spawns Projectile 1045 (20 damage, 50 armor pen) which chains
///   twice more (3 total hits).
/// - Durendal (SwordWhip 4678): TagDamage 9 / 4s, buff 308 +25% whip speed; proc
///   enabled on whip hit; next minion/sentry hit adds +30 flat damage and emits the
///   TrueExcalibur sparkle burst, consuming the proc.
/// - Starcrash (MeteorWhip 5476): TagDamage 2 / 4s; proc enabled on whip hit; next
///   minion/sentry hit spawns Projectile 1037 meteor with damage (int)(calcDamage *
///   1.33), which falls from 280px above the target and explodes on impact.
/// - Constellation (ConstellationWhip 5479): TagDamage 15 / 15% crit / 8s; every
///   tagged minion/sentry hit enables proc on the target; the next Constellation
///   whip hit with an active proc spawns 6 Projectile 1039 stars along the whip
///   swing (damage (int)(whipDamage * 2 * 0.22) each) and clears all tag-5479 procs.
/// 3D mapping: all 2D pixel distances convert with 16 px = 0.5 world units;
/// Eel lightning uses WhipLightningArcVisual cylinder beams; Firecracker / Flower
/// / Possession / Starcrash / Constellation projectiles use authentic sprites on
/// fixed-Y HD2D billboards; 2D radial/curl planes map to horizontal XZ planes;
/// entity centers use GlobalPosition + 0.7 Y (project convention). Tag meta keys
/// mirror the existing whip tag stack (expire = now + duration * durationMult)
/// and add per-target proc keys invalidated by expiry/eviction/consumption.
/// </summary>
public partial class Player
{
    public const float WhipDarkHarvestTagDamage = 15f;
    public const float WhipFirecrackerMultiplier = 2.75f;
    public const float WhipFlowerPetalDamageMultiplier = 2.25f;
    public const int WhipEelChainMaxTargets = 5;
    public const int WhipEelChainRangePx = 450;
    public const int WhipEelChainDamage = 20;
    public const int WhipEelFlatDamage = 50;
    public const int WhipEelPerTargetFlatDamage = 50;
    public const int WhipPossessionDamage = 20;
    public const int WhipPossessionMaxChain = 2;
    public const int WhipSwordWhipFlatDamage = 30;
    public const float WhipMeteorDamageMultiplier = 1.33f;
    public const int WhipMeteorSpawnDistancePx = 280;
    public const int WhipConstellationStarCount = 6;
    public const float WhipConstellationStarDamageMultiplier = 0.44f;
    public const float WhipTagPxWorld = 0.5f / 16f;

    private static readonly HashSet<string> WhipProcEnabledItems = new()
    {
        "SwordWhip", "FireWhip", "MeteorWhip", "FlowerWhip", "EelWhip", "MoonLordWhip",
    };

    public int WhipTagProcTotal { get; private set; }
    public int DarkHarvestProcs { get; private set; }
    public int FirecrackerProcs { get; private set; }
    public int FirecrackerExplosionSpawns { get; private set; }
    public int KaleidoscopeProcs { get; private set; }
    public int FlowerProcs { get; private set; }
    public int FlowerPetalsSpawned { get; private set; }
    public int ElectricEelProcs { get; private set; }
    public int ElectricEelChainHits { get; private set; }
    public int WhipPossessionProcs { get; private set; }
    public int MoonLordWhipProcSpawns { get; private set; }
    public int MoonLordWhipProcChainSpawns { get; private set; }
    public int MoonLordWhipProcHits { get; private set; }
    public int SwordWhipProcs { get; private set; }
    public int MeteorWhipProcs { get; private set; }
    public int MeteorSpawns { get; private set; }
    public int ConstellationProcs { get; private set; }
    public int ConstellationTriggerCount { get; private set; }
    public int ConstellationStarSpawns { get; private set; }
    public int ConstellationLastStarCount { get; private set; }
    public int WhipProcSoundCount { get; private set; }
    public int WhipProcLastChainCount { get; private set; }
    public int WhipProcLastAddedFlatDamage { get; private set; }
    public float WhipProcLastDamageMultiplier { get; private set; } = 1f;
    public int WhipProcPetalCountOverrideForTest { get; set; } = -1;
    public float WhipProcAngleOverrideForTest { get; set; } = -1f;
    public float WhipProcPetalSpeedPxOverrideForTest { get; set; } = -1f;
    public int WhipProcLastTagBonusForTest { get; private set; }
    public bool WhipProcLastCritForTest { get; private set; }

    public void ResetWhipTagProcsForTest()
    {
        WhipTagProcTotal = 0;
        DarkHarvestProcs = 0;
        FirecrackerProcs = 0;
        FirecrackerExplosionSpawns = 0;
        KaleidoscopeProcs = 0;
        FlowerProcs = 0;
        FlowerPetalsSpawned = 0;
        ElectricEelProcs = 0;
        ElectricEelChainHits = 0;
        WhipPossessionProcs = 0;
        MoonLordWhipProcSpawns = 0;
        MoonLordWhipProcChainSpawns = 0;
        MoonLordWhipProcHits = 0;
        SwordWhipProcs = 0;
        MeteorWhipProcs = 0;
        MeteorSpawns = 0;
        ConstellationProcs = 0;
        ConstellationTriggerCount = 0;
        ConstellationStarSpawns = 0;
        ConstellationLastStarCount = 0;
        WhipProcSoundCount = 0;
        WhipProcLastChainCount = 0;
        WhipProcLastAddedFlatDamage = 0;
        WhipProcLastDamageMultiplier = 1f;
        WhipProcPetalCountOverrideForTest = -1;
        WhipProcAngleOverrideForTest = -1f;
        WhipProcPetalSpeedPxOverrideForTest = -1f;
        WhipProcLastTagBonusForTest = 0;
        WhipProcLastCritForTest = false;
    }

    /// <summary>
    /// Deterministic GDScript test entrypoint mirroring a summon/sentry hit:
    /// resolves tag bonuses/procs, applies the main Summon damage once, then runs
    /// OnTaggedHit / OnProcHit effects. Returns the pre-variance damage.
    /// </summary>
    public int ApplyWhipTagMinionHitForTest(Node targetNode, int baseDamage,
        bool dealDamage)
    {
        if (targetNode is not Entity target || !GodotObject.IsInstanceValid(target))
            return 0;
        int finalDamage = PrepareWhipTagHit(target, baseDamage, null,
            out int tagBonus, out bool crit, out WhipTagProcPlan plan);
        WhipProcLastTagBonusForTest = tagBonus;
        WhipProcLastCritForTest = crit;
        if (dealDamage && !target.IsDead && !target.IsQueuedForDeletion())
        {
            Vector3 dir = target.GlobalPosition - GlobalPosition;
            dir.Y = 0f;
            if (dir.LengthSquared() < 1e-5f) dir = Vector3.Forward;
            dir = dir.Normalized();
            target.ReceiveDamage(finalDamage, dir, 0f, DamageType.Summon,
                playerAttack: true, respectInvincibility: false, crit: crit,
                rollDamageVariance: true, armorPenetration: 0);
            ApplyWhipTagHitEffects(target, null, baseDamage, plan);
        }
        return finalDamage;
    }

    /// <summary>Called by ApplyWhipTagToTarget after the tag metadata is set.</summary>
    private void EnableWhipTagProcForTarget(Node target, string itemId, float expire,
        int generation, bool fromWhipHit = true)
    {
        if (target == null || !GodotObject.IsInstanceValid(target)) return;
        if (itemId == "ScytheWhip")
        {
            // Vanilla WhipTagEffect_DarkHarvest always runs OnTaggedHit while tagged.
            target.SetMeta("scythe_whip_tagged", true);
            target.SetMeta("scythe_whip_tag_expire", expire);
        }
        if (itemId == "ConstellationWhip")
        {
            // Vanilla WhipTagEffect_Constellation enables its proc from OnTaggedHit
            // (minion/sentry hit), not from the whip projectile itself.
            if (fromWhipHit) return;
        }
        else if (!WhipProcEnabledItems.Contains(itemId))
        {
            return;
        }
        target.SetMeta("whip_tag_proc_" + itemId, true);
        target.SetMeta("whip_tag_proc_expire_" + itemId, expire);
        target.SetMeta("whip_tag_proc_gen_" + itemId, generation);
    }

    private bool IsWhipTagActiveOnTarget(Entity target, string itemId, double now)
    {
        if (!_activeWhipTagItems.Contains(itemId)) return false;
        string expireKey = "whip_tag_expire_" + itemId;
        string genKey = "whip_tag_gen_" + itemId;
        if (!target.HasMeta(expireKey) || !target.HasMeta(genKey)) return false;
        int targetGen = target.GetMeta(genKey).AsInt32();
        int currentGen = _whipTagGenerations.TryGetValue(itemId, out int g) ? g : 0;
        if (targetGen != currentGen) return false;
        return target.GetMeta(expireKey).AsDouble() > now;
    }

    private bool IsWhipProcActiveOnTarget(Entity target, string itemId, double now)
    {
        if (!IsWhipTagActiveOnTarget(target, itemId, now)) return false;
        string enabledKey = "whip_tag_proc_" + itemId;
        if (!target.HasMeta(enabledKey) || !target.GetMeta(enabledKey).AsBool()) return false;
        string expireKey = "whip_tag_proc_expire_" + itemId;
        if (target.HasMeta(expireKey) && target.GetMeta(expireKey).AsDouble() <= now)
            return false;
        string genKey = "whip_tag_proc_gen_" + itemId;
        if (target.HasMeta(genKey))
        {
            int targetGen = target.GetMeta(genKey).AsInt32();
            int currentGen = _whipTagGenerations.TryGetValue(itemId, out int g) ? g : 0;
            if (targetGen != currentGen) return false;
        }
        return true;
    }

    private static bool IsLegacyScytheTagActive(Entity target, double now)
    {
        if (!target.HasMeta("scythe_whip_tagged") ||
            !target.GetMeta("scythe_whip_tagged").AsBool())
            return false;
        if (target.HasMeta("scythe_whip_tag_expire") &&
            target.GetMeta("scythe_whip_tag_expire").AsDouble() <= now)
            return false;
        return true;
    }

    private static void ConsumeWhipProcOnTarget(Entity target, string itemId)
    {
        target.SetMeta("whip_tag_proc_" + itemId, false);
        target.SetMeta("whip_tag_proc_expire_" + itemId, 0.0);
    }

    public bool IsWhipTagProcActiveForTest(Node targetNode, string itemId)
    {
        if (targetNode is not Entity target || !GodotObject.IsInstanceValid(target)) return false;
        double now = Time.GetTicksMsec() * 0.001 + WhipTagTimeOffsetForTest;
        return IsWhipProcActiveOnTarget(target, itemId, now);
    }

    public bool IsWhipTagActiveForTest(Node targetNode, string itemId)
    {
        if (targetNode is not Entity target || !GodotObject.IsInstanceValid(target)) return false;
        double now = Time.GetTicksMsec() * 0.001 + WhipTagTimeOffsetForTest;
        return IsWhipTagActiveOnTarget(target, itemId, now);
    }

    /// <summary>
    /// Run TagEffectStack.ModifyHit + ModifyProcHit for a summon/sentry hit:
    /// computes tag flat bonus, per-tag crit roll, Eel chain lightning + flat
    /// bonus, Firecracker 2.75x multiplier, and returns the pre-variance damage.
    /// Callers must call ApplyWhipTagHitEffects after ReceiveDamage so OnTaggedHit /
    /// OnProcHit projectiles/particles spawn exactly once when damage lands.
    /// </summary>
    internal int PrepareWhipTagHit(Entity target, int baseDamage, Node? source,
        out int tagBonus, out bool crit, out WhipTagProcPlan plan)
    {
        plan = new WhipTagProcPlan();
        tagBonus = 0;
        crit = false;
        if (target == null || !GodotObject.IsInstanceValid(target) || baseDamage <= 0)
        {
            plan.FinalDamage = Math.Max(1, baseDamage);
            return plan.FinalDamage;
        }
        tagBonus = ReadWhipTagBonusForMinion(target, out crit);
        // Vanilla ProjectileID.Sets.SummonTagDamageMultiplier: default 1, projectile 864
        // (Blade Staff / Smolstar) 0.669. WhipTagBonusApplied keeps the raw tag value.
        float tagDamageMultiplier = ResolveSummonTagDamageMultiplier(source);
        double now = Time.GetTicksMsec() * 0.001 + WhipTagTimeOffsetForTest;

        // Snapshot newest-first active tag list: TagEffectStack iterates active
        // effects newest first; all matching effects contribute additively.
        for (int i = 0; i < _activeWhipTagItems.Count; i++)
        {
            string itemId = _activeWhipTagItems[i];
            if (!IsWhipTagActiveOnTarget(target, itemId, now)) continue;
            switch (itemId)
            {
                case "ScytheWhip":
                    plan.DarkHarvest = true;
                    break;
                case "RainbowWhip":
                    plan.Rainbow = true;
                    break;
                case "FireWhip":
                    if (IsWhipProcActiveOnTarget(target, itemId, now))
                    {
                        plan.Firecracker = true;
                        plan.Multiplier *= WhipFirecrackerMultiplier;
                        plan.FirecrackerExplosionDamage = Math.Max(1,
                            (int)((float)baseDamage * WhipFirecrackerMultiplier));
                        plan.ProcsToConsume.Add(itemId);
                    }
                    break;
                case "FlowerWhip":
                    if (IsWhipProcActiveOnTarget(target, itemId, now))
                    {
                        plan.Flower = true;
                        plan.FlowerPetalCount = RollFlowerPetalCount();
                        int scaled = (int)((float)baseDamage * WhipFlowerPetalDamageMultiplier);
                        plan.FlowerPetalDamage = Math.Max(1,
                            (int)Math.Ceiling((float)scaled / plan.FlowerPetalCount));
                        plan.ProcsToConsume.Add(itemId);
                    }
                    break;
                case "EelWhip":
                    if (IsWhipProcActiveOnTarget(target, itemId, now))
                    {
                        plan.Eel = true;
                        int num = TriggerEelChainLightning(target);
                        plan.EelChainCount = num;
                        plan.AddedFlatDamage += WhipEelFlatDamage +
                            num * WhipEelPerTargetFlatDamage;
                        plan.ProcsToConsume.Add(itemId);
                    }
                    break;
                case "SwordWhip":
                    if (IsWhipProcActiveOnTarget(target, itemId, now))
                    {
                        plan.SwordWhip = true;
                        plan.AddedFlatDamage += WhipSwordWhipFlatDamage;
                        plan.ProcsToConsume.Add(itemId);
                    }
                    break;
                case "MeteorWhip":
                    if (IsWhipProcActiveOnTarget(target, itemId, now))
                    {
                        plan.Meteor = true;
                        plan.MeteorDamage = Math.Max(1,
                            (int)((float)baseDamage * WhipMeteorDamageMultiplier));
                        plan.ProcsToConsume.Add(itemId);
                    }
                    break;
                case "ConstellationWhip":
                    plan.ConstellationTagged = true;
                    break;
                case "MoonLordWhip":
                    if (IsWhipProcActiveOnTarget(target, itemId, now))
                    {
                        plan.Possession = true;
                        plan.ProcsToConsume.Add(itemId);
                    }
                    break;
            }
        }
        if (!plan.DarkHarvest && IsLegacyScytheTagActive(target, now))
            plan.DarkHarvest = true;

        int appliedTagDamage = (int)((float)tagBonus * tagDamageMultiplier);
        int total = baseDamage + appliedTagDamage + plan.AddedFlatDamage;
        if (plan.Multiplier != 1f)
            total = (int)MathF.Floor((float)total * plan.Multiplier);
        plan.FinalDamage = Math.Max(1, total);
        plan.TagBonus = tagBonus;
        plan.TagDamageMultiplier = tagDamageMultiplier;
        plan.Crit = crit;
        WhipProcLastAddedFlatDamage = plan.AddedFlatDamage;
        WhipProcLastDamageMultiplier = plan.Multiplier;
        WhipProcLastChainCount = plan.EelChainCount;
        return plan.FinalDamage;
    }

    private static float ResolveSummonTagDamageMultiplier(Node? source)
    {
        // ProjectileID.Sets.SummonTagDamageMultiplier = 1f except type 864 (0.669f).
        if (source is MagicProjectile magic && magic.SpriteName == "Projectile_864")
            return 0.669f;
        if (source is SummonMinion minion && minion.MinionKind == "EnchantedDagger")
            return 0.669f;
        return 1f;
    }

    private int RollFlowerPetalCount()
    {
        if (WhipProcPetalCountOverrideForTest >= 0)
            return Math.Clamp(WhipProcPetalCountOverrideForTest, 3, 6);
        return 3 + GD.RandRange(0, 3);
    }

    /// <summary>
    /// TagEffectStack.OnHit / TagEffectState.OnHit: called after the triggering
    /// hit's damage is applied; spawns Dark Harvest lightning, Kaleidoscope
    /// particles, Firecracker explosion, Flower petals, Possession eyes and
    /// consumes proc-enabled tags on the victim.
    /// </summary>
    internal void ApplyWhipTagHitEffects(Entity target, Node? source, int baseDamage,
        WhipTagProcPlan? plan)
    {
        if (plan == null || target == null || !GodotObject.IsInstanceValid(target)) return;
        if (plan.DarkHarvest) SpawnDarkHarvestLightning(target, plan.TagDamageMultiplier);
        if (plan.Rainbow) SpawnKaleidoscopeProc(source, target);
        if (plan.Firecracker) SpawnFirecrackerExplosion(target, plan);
        if (plan.Flower) SpawnFlowerPetals(target, plan);
        if (plan.SwordWhip) SpawnSwordWhipProc(target);
        if (plan.Meteor) SpawnMeteorWhipProc(target, plan);
        if (plan.ConstellationTagged) EnableConstellationProcOnTarget(target);
        if (plan.Possession) SpawnPossessionProc(target);
        for (int i = 0; i < plan.ProcsToConsume.Count; i++)
            ConsumeWhipProcOnTarget(target, plan.ProcsToConsume[i]);
    }

    private Main? GetWhipProcMain() =>
        _main ?? (IsInsideTree() ? GetTree()?.CurrentScene as Main : null);

    private void SpawnSwordWhipProc(Entity target)
    {
        var main = GetWhipProcMain();
        if (main != null)
        {
            Vector3 pos = target.GlobalPosition + Vector3.Up * 0.7f;
            // Vanilla WhipTagEffect_SwordWhip.MegaSlash requests TrueExcalibur at
            // a random point in the target hitbox (red/pink PrettySparkle pair).
            entities.bosses.DeerclopsDustBurst.Spawn(main, pos, 4,
                new Color(1.0f, 0.1f, 0.34f), 2.2f, 0.4f, 0.28f, 0.055f,
                "whip_tag_true_excalibur_proc");
            entities.bosses.DeerclopsDustBurst.Spawn(main, pos, 3,
                new Color(1.0f, 0.55f, 0.82f), 1.6f, 0.35f, 0.26f, 0.045f,
                "whip_tag_true_excalibur_proc");
        }
        SwordWhipProcs++;
        WhipTagProcTotal++;
    }

    private void SpawnMeteorWhipProc(Entity target, WhipTagProcPlan plan)
    {
        var main = GetWhipProcMain();
        if (main == null) return;
        Vector3 center = target.GlobalPosition + Vector3.Up * 0.7f;
        // Vanilla WhipTagEffect_Starcrash.SpawnMeteorWhipMeteorOn:
        // spawn 8*35=280px above target, rotated +-45deg, velocity toward target
        // at 8px/update. 3D chooses a random azimuth around Up.
        float distance = WhipMeteorSpawnDistancePx * WhipTagPxWorld;
        float lateral = distance * MathF.Sin(MathF.PI / 4f);
        float vertical = distance * MathF.Cos(MathF.PI / 4f);
        float azimuth = GD.Randf() * Mathf.Tau;
        Vector3 spawn = center + new Vector3(Mathf.Cos(azimuth) * lateral,
            vertical, Mathf.Sin(azimuth) * lateral);
        Vector3 dir = center - spawn;
        if (dir.LengthSquared() < 1e-5f) dir = Vector3.Down;
        dir = dir.Normalized();
        var meteor = new WhipMeteorProjectile
        {
            Name = "WhipMeteor1037",
            OwnerPlayer = this,
            Damage = Math.Max(1, plan.MeteorDamage),
            Knockback = 0f,
            TargetEntity = target,
            VelocityPxPerUpdate = dir * WhipMeteorProjectile.SpeedPxPerUpdate,
        };
        main.AddChild(meteor);
        meteor.GlobalPosition = spawn;
        MeteorWhipProcs++;
        MeteorSpawns++;
        WhipTagProcTotal++;
    }

    private void EnableConstellationProcOnTarget(Entity target)
    {
        // Vanilla WhipTagEffect_Constellation.OnTaggedHit:
        // owner.TagEffectStack.TryEnableProcOnNPC(5479, npcHit).
        var info = GetWhipTagInfo("ConstellationWhip");
        double now = Time.GetTicksMsec() * 0.001 + WhipTagTimeOffsetForTest;
        float expire = (float)(now + info.DurationSeconds *
            Equipment.TagEffectDurationMultiplier);
        int generation = _whipTagGenerations.TryGetValue("ConstellationWhip", out int g)
            ? g : 0;
        EnableWhipTagProcForTarget(target, "ConstellationWhip", expire, generation,
            fromWhipHit: false);
        ConstellationProcs++;
    }

    /// <summary>
    /// Vanilla Projectile.cs 12152-12157: a Constellation whip hit (projectile
    /// 1034) on a target with an active 5479 proc spawns the whip-path stars and
    /// calls TagEffectStack.RemoveAllProcs(5479). Called from AttackDispatch once
    /// per whip hit target.
    /// </summary>
    public bool TryTriggerConstellationWhipProc(Node targetNode, int whipDamage,
        float knockback)
    {
        if (targetNode is not Entity target || !GodotObject.IsInstanceValid(target))
            return false;
        double now = Time.GetTicksMsec() * 0.001 + WhipTagTimeOffsetForTest;
        if (!IsWhipProcActiveOnTarget(target, "ConstellationWhip", now)) return false;
        // ConstellationWhip_SpawnConstellationStarsTowards(targetNPC, damage * 2):
        // starDamage = (int)((damage * 2) * 0.22f).
        int starDamage = Math.Max(1,
            (int)((float)whipDamage * 2f * 0.22f));
        int spawned = SpawnConstellationStars(target, starDamage, knockback);
        ClearAllWhipTagProcs("ConstellationWhip");
        ConstellationTriggerCount++;
        WhipTagProcTotal++;
        return spawned > 0;
    }

    private int SpawnConstellationStars(Entity target, int starDamage, float knockback)
    {
        var main = GetWhipProcMain();
        if (main == null) return 0;
        Vector3 start = GlobalPosition + Vector3.Up * 1.0f;
        Vector3 end = target.GlobalPosition + Vector3.Up * 0.7f;
        Vector3 delta = end - start;
        if (delta.LengthSquared() < 1e-4f) delta = Vector3.Forward;
        Vector3 dir = delta.Normalized();
        Vector3 side = Vector3.Up.Cross(dir);
        if (side.LengthSquared() < 0.01f) side = Vector3.Right;
        side = side.Normalized();
        int spawned = 0;
        // Vanilla FillWhipControlPoints uses 20 segments for projectile 1034;
        // ConstellationWhip_SpawnConstellationStarsTowards loops i=2,5,8,11,14,17.
        for (int i = 2; i < 20 - 1; i += 3)
        {
            float t = i / 20f;
            Vector3 point = start + delta * t +
                Vector3.Up * (MathF.Sin(t * MathF.PI) * 0.22f) +
                side * (MathF.Sin(t * MathF.PI * 2f) * 0.10f);
            float speedPx = 1f + (GD.Randf() * 2f - 1f) * 3f;
            var star = new WhipConstellationStarProjectile
            {
                Name = $"WhipConstellationStar1039_{spawned}",
                OwnerPlayer = this,
                Damage = starDamage,
                Knockback = knockback,
                InitialTarget = target,
                Ai1 = 0.02f + 0.09f * GD.Randf(),
                VelocityPxPerUpdate = side * speedPx,
            };
            main.AddChild(star);
            star.GlobalPosition = point;
            spawned++;
        }
        ConstellationStarSpawns += spawned;
        ConstellationLastStarCount = spawned;
        return spawned;
    }

    private void ClearAllWhipTagProcs(string itemId)
    {
        // Vanilla TagEffectStack.RemoveAllProcs(tagType).
        if (!IsInsideTree()) return;
        var tree = GetTree();
        if (tree == null) return;
        string enabledKey = "whip_tag_proc_" + itemId;
        string expireKey = "whip_tag_proc_expire_" + itemId;
        foreach (string groupName in new[]
        {
            "enemy", "boss", "boss_part", "boss_minion", "lunar_enemy",
            "moon_event_enemy", "npc",
        })
        {
            foreach (Node node in tree.GetNodesInGroup(groupName))
            {
                if (node == null || !GodotObject.IsInstanceValid(node)) continue;
                if (node.HasMeta(enabledKey)) node.SetMeta(enabledKey, false);
                if (node.HasMeta(expireKey)) node.SetMeta(expireKey, 0.0);
            }
        }
    }

    private void SpawnDarkHarvestLightning(Entity target, float tagDamageMultiplier)
    {
        var main = GetWhipProcMain();
        if (main == null) return;
        // Vanilla WhipTagEffect_DarkHarvest.SpawnBlackLightning:
        // damage = (int)(TagDamage * SummonTagDamageMultiplier[projectile.type]).
        int lashDamage = Math.Max(1, (int)(WhipDarkHarvestTagDamage * tagDamageMultiplier));
        Vector3 lashPos = target.GlobalPosition + Vector3.Up * 1.1f;
        var lash = new MagicProjectile
        {
            Name = "DarkHarvestLightning",
            OwnerPlayer = this,
            Velocity = Vector3.Up * 1.5f,
            Damage = lashDamage,
            PierceRemaining = 3,
            Kind = DamageType.Summon,
            BoltColor = new Color(0.62f, 0.25f, 0.5f),
            SpriteName = "Projectile_916",
            SpriteFrames = 6,
            SpritePixelWorldSize = 0.032f,
            SpriteFps = 12f,
            HomingRange = 12.5f,
            HomingSpeed = 56.25f,
            HomingTurn = 0.25f,
            ArmorPenetration = 50,
            LifeSeconds = 1.0f,
            CollisionRadius = 0.5f,
            // Vanilla 916: penetrate 3, usesLocalNPCImmunity with localNPCHitCooldown -1
            // (one hit per victim per projectile), and localNPCImmunity[original] = -1.
            UsesStaticNPCImmunity = false,
            SourceItemId = "WhipTag_DarkHarvest",
            AppliesWhipTagOnHit = false,
            ExcludedTargetId = target.GetInstanceId(),
            SpawnsBlackLightningHitParticles = true,
            SkipLegacySpecDefaults = true,
        };
        main.AddChild(lash);
        lash.GlobalPosition = lashPos;
        // Vanilla WhipTagEffect_DarkHarvest.EmitBlackLightningParticles(npcHit):
        // BlackLightningHit particle burst at the tagged target center.
        entities.bosses.DeerclopsDustBurst.Spawn(main,
            target.GlobalPosition + Vector3.Up * 0.7f, 7,
            new Color(0.42f, 0.34f, 0.9f), 1.8f, 0.45f, 0.35f, 0.055f,
            "whip_tag_dark_harvest_proc");
        DarkHarvestProcs++;
        WhipTagProcTotal++;
    }

    private void SpawnKaleidoscopeProc(Node? source, Entity target)
    {
        var main = GetWhipProcMain();
        Vector3 pos = source is Node3D sourceNode && GodotObject.IsInstanceValid(sourceNode)
            ? sourceNode.GlobalPosition
            : target.GlobalPosition + Vector3.Up * 0.7f;
        if (main != null)
        {
            VanillaDustBurst.Spawn(main, pos, 66, 12, 2.4f, 0.7f, 0.45f, 1.1f,
                "whip_tag_rainbow_proc", noGravity: true);
            VanillaDustBurst.Spawn(main, pos, 15, 6, 1.6f, 0.6f, 0.4f, 1.0f,
                "whip_tag_rainbow_proc", noGravity: true);
        }
        KaleidoscopeProcs++;
        WhipTagProcTotal++;
    }

    private void SpawnFirecrackerExplosion(Entity target, WhipTagProcPlan plan)
    {
        var main = GetWhipProcMain();
        if (main == null) return;
        var explosion = new WhipFireExplosionProjectile
        {
            Name = "WhipFireExplosion918",
            OwnerPlayer = this,
            Damage = Math.Max(1, plan.FirecrackerExplosionDamage),
            ExcludedTarget = target,
        };
        main.AddChild(explosion);
        explosion.GlobalPosition = target.GlobalPosition + Vector3.Up * 0.7f;
        FirecrackerProcs++;
        FirecrackerExplosionSpawns++;
        WhipTagProcTotal++;
    }

    private void SpawnFlowerPetals(Entity target, WhipTagProcPlan plan)
    {
        var main = GetWhipProcMain();
        if (main == null) return;
        int count = Math.Max(1, plan.FlowerPetalCount);
        float baseAngle = WhipProcAngleOverrideForTest >= 0f
            ? WhipProcAngleOverrideForTest
            : GD.Randf() * Mathf.Tau;
        float speedPx = WhipProcPetalSpeedPxOverrideForTest >= 0f
            ? WhipProcPetalSpeedPxOverrideForTest
            : 6.5f; // approx max(target width, height)/8 for typical 40-60 px enemies
        Vector3 center = target.GlobalPosition + Vector3.Up * 0.7f;
        for (int i = 0; i < count; i++)
        {
            float angle = baseAngle + (float)i / count * Mathf.Tau +
                (GD.Randf() * 2f - 1f) * (Mathf.Pi / 8f);
            Vector3 dir = new(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            var petal = new WhipPetalProjectile
            {
                Name = $"WhipPetal1038_{i}",
                OwnerPlayer = this,
                Damage = Math.Max(1, plan.FlowerPetalDamage),
                OriginalTarget = target,
                VelocityPxPerUpdate = dir * speedPx,
            };
            main.AddChild(petal);
            petal.GlobalPosition = center;
            FlowerPetalsSpawned++;
        }
        FlowerProcs++;
        WhipTagProcTotal++;
    }

    private void SpawnPossessionProc(Entity target)
    {
        SpawnMoonLordWhipProc(target, WhipPossessionDamage, 0);
        WhipPossessionProcs++;
        WhipTagProcTotal++;
    }

    /// <summary>
    /// Projectile.SpawnMoonLordWhipProc (12951-12984): spawns Projectile 1045
    /// around the target with speed 7..15 px/update and a curl angle
    /// +-((PI/5 + 4PI/5*rand)*0.5); child chain counter ai1 = aiCounter + 1.
    /// 3D maps the curl plane onto world horizontal rotation around Up and picks
    /// a spawn offset around the target center; extraUpdates 1 = 2 updates/tick.
    /// </summary>
    public WhipMoonLordProcProjectile? SpawnMoonLordWhipProc(Entity target, int procDamage,
        int aiCounter)
    {
        var main = GetWhipProcMain();
        if (main == null || target == null || !GodotObject.IsInstanceValid(target) ||
            target.IsDead || target.IsQueuedForDeletion())
            return null;
        Vector3 center = target.GlobalPosition + Vector3.Up * 0.7f;
        float angle = GD.Randf() * Mathf.Tau;
        float radiusWorld = Mathf.Lerp(0.55f, 0.95f, GD.Randf());
        float vertical = Mathf.Lerp(-0.25f, 0.65f, GD.Randf());
        Vector3 spawnPos = center + new Vector3(Mathf.Cos(angle) * radiusWorld,
            vertical, Mathf.Sin(angle) * radiusWorld);
        Vector3 deltaPx = (center - spawnPos) / WhipTagPxWorld;
        if (deltaPx.LengthSquared() < 1e-5f) deltaPx = Vector3.Forward;
        // Vanilla SpawnMoonLordWhipProc: speed 7 + rand*8 px/update;
        // curl = (rand(2)*2-1) * (PI/5 + 4PI/5*rand) * 0.5.
        float speed = Mathf.Lerp(7f, 15f, GD.Randf());
        float curl = (GD.Randf() < 0.5f ? -1f : 1f) *
            (Mathf.Pi / 5f + Mathf.Pi * 4f / 5f * GD.Randf()) * 0.5f;
        var proc = new WhipMoonLordProcProjectile
        {
            Name = "MoonLordWhipProc1045",
            OwnerPlayer = this,
            Damage = Math.Max(1, procDamage),
            Ai1 = aiCounter,
            SpinAngle = curl,
            VelocityPxPerUpdate = deltaPx.Normalized() * speed,
        };
        main.AddChild(proc);
        proc.GlobalPosition = spawnPos;
        MoonLordWhipProcSpawns++;
        if (aiCounter > 0) MoonLordWhipProcChainSpawns++;
        return proc;
    }

    internal void NotifyMoonLordWhipProcHit()
    {
        MoonLordWhipProcHits++;
    }

    private int TriggerEelChainLightning(Entity target)
    {
        if (target == null || !GodotObject.IsInstanceValid(target)) return 0;
        var main = GetWhipProcMain();
        Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.7f;
        float maxRange = WhipEelChainRangePx * WhipTagPxWorld;
        int num = 0;
        ulong targetId = target.GetInstanceId();
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, this))
        {
            if (num >= WhipEelChainMaxTargets) break;
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion() ||
                hostile.DamageImmune)
                continue;
            if (hostile.GetInstanceId() == targetId) continue;
            if (SharesWhipChainRealLife(target, hostile)) continue;
            Vector3 hostileCenter = hostile.GlobalPosition + Vector3.Up * 0.7f;
            if (targetCenter.DistanceTo(hostileCenter) > maxRange) continue;
            Vector3 dir = hostile.GlobalPosition - target.GlobalPosition;
            dir.Y = 0f;
            if (dir.LengthSquared() < 1e-5f) dir = Vector3.Forward;
            dir = dir.Normalized();
            num++;
            // Vanilla Player.TryHittingNPC: requires npc.immune[player] == 0, deals
            // fixed 20 damage (no variance/crit), then sets 10 ticks of immunity.
            hostile.ReceiveDamage(WhipEelChainDamage, dir, 0f, DamageType.Summon,
                playerAttack: true, respectInvincibility: true, crit: false,
                rollDamageVariance: false, armorPenetration: 0,
                invincibilitySeconds: 10f / 60f);
            if (main != null)
            {
                var arc = new WhipLightningArcVisual
                {
                    Name = "WhipEelLightningArc",
                    StartWorld = targetCenter,
                    EndWorld = hostileCenter,
                    LifeSeconds = 0.22f,
                };
                main.AddChild(arc);
            }
            ElectricEelChainHits++;
        }
        if (SoundManager.PlaySoundIdStyle("NPCHit34", targetCenter))
            WhipProcSoundCount++;
        else
        {
            SoundManager.PlayLegacyNamedCue("NPC_Hit_34", targetCenter);
            WhipProcSoundCount++;
        }
        ElectricEelProcs++;
        WhipTagProcTotal++;
        return num;
    }

    /// <summary>
    /// Vanilla WhipTagEffect_ElectricEel checks (npcHit.realLife == -1 ||
    /// npcHit.realLife != nPC.realLife); in 3D boss parts sharing an OwnerBoss
    /// approximate the same realLife family and are skipped.
    /// </summary>
    private static bool SharesWhipChainRealLife(Entity a, Entity b)
    {
        if (a is BossPart partA)
        {
            if (b is BossPart partB && ReferenceEquals(partA.OwnerBoss, partB.OwnerBoss))
                return true;
            if (b is Boss bossB && ReferenceEquals(partA.OwnerBoss, bossB)) return true;
        }
        if (b is BossPart partB2 && a is Boss bossA &&
            ReferenceEquals(partB2.OwnerBoss, bossA))
            return true;
        return false;
    }
}
