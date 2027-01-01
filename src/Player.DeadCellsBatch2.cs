using System.Collections.Generic;
using Godot;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 Dead Cells / post-1.4.5 batch 2 player-side support:
/// - Ruinous Staff (item ForbiddenMinion 6164, Buff 394 ForbiddenMinion): summon
///   staff useTime/useAnimation 36, shoot 1119, buffType 394; AI_206 minion is
///   tracked separately in SummonMinion.ForbiddenMinion; Buff 394 is kept while an
///   owned Projectile 1119 exists (Player.UpdateBuffs 8390-8401).
/// - Killing Deck (DeadCellsKillingDeck 5461, Projectile 1024): magic mana 8,
///   useTime/useAnimation 20, shootSpeed 12, damage 22, KB 5; Player.ItemCheck_Shoot
///   41008-41070 cycles killingCardFireType 0..3: 0 one forward card, 1 forward +
///   backward, 2 six-card +-22.5 degree fan with alternating curve sign, 3 recall
///   every owned card (velocity zero, ai0=2, reset local NPC immunity, Damage() burst).
/// - Barnacle Staff (DeadCellsBarnacleSummonItem 5463, Projectile 1025): sentry
///   staff, cursor-spawned at the aim point instead of ground-snapped.
/// - Swarm Grenade (DeadCellsSwarmGrenade 5466, Projectile 1027, Buff 356):
///   pet handled by SpecialEquipmentController.DeadCellsSwarmPet.
/// </summary>
public partial class Player
{
    public const string ForbiddenRuinStaffItemId = "ForbiddenMinion";
    public const string DeadCellsKillingDeckItemId = "DeadCellsKillingDeck";
    public const string DeadCellsBarnacleStaffItemId = "DeadCellsBarnacleSummonItem";
    public const string DeadCellsSwarmGrenadeItemId = "DeadCellsSwarmGrenade";

    public const int KillingDeckUseTimeTicks = 20;
    public const int KillingDeckManaCost = 8;
    public const float KillingDeckShootSpeedPxPerUpdate = 12f;
    public const float KillingDeckCurveMagnitude = 0.4f;
    public const int KillingDeckFanCount = 6;
    public const float KillingDeckFanHalfAngleRadians = Mathf.Pi / 4f;
    public const string ForbiddenMinionBuffId = "ForbiddenMinion";
    public const int BarnacleStaffUseTimeTicks = 30;

    public int ForbiddenRuinStaffCastsForTest { get; private set; }
    public int RuinousStaffShotsFiredForTest { get; private set; }
    public int killingDeckCastsForTest { get; private set; }
    public int KillingDeckCastsForTest => killingDeckCastsForTest;
    public int KillingDeckCardsSpawnedForTest { get; private set; }
    public int KillingDeckRecallCastsForTest { get; private set; }
    public int KillingDeckCardsRecalledForTest { get; private set; }
    public int KillingDeckLastFireTypeForTest { get; private set; }
    public int KillingCardFireTypeForTest => _killingCardFireType;
    public int BarnacleStaffCastsForTest { get; private set; }
    public int DeadCellsSwarmGrenadeUseCountForTest { get; private set; }
    private int _killingCardFireType;

    public void ResetDeadCellsBatch2ForTest()
    {
        ForbiddenRuinStaffCastsForTest = 0;
        RuinousStaffShotsFiredForTest = 0;
        killingDeckCastsForTest = 0;
        KillingDeckCardsSpawnedForTest = 0;
        KillingDeckRecallCastsForTest = 0;
        KillingDeckCardsRecalledForTest = 0;
        KillingDeckLastFireTypeForTest = 0;
        BarnacleStaffCastsForTest = 0;
        DeadCellsSwarmGrenadeUseCountForTest = 0;
        _killingCardFireType = 0;
    }

    public System.Collections.Generic.List<KillingDeckCardProjectile> ActiveKillingDeckCardsForTest()
    {
        var result = new System.Collections.Generic.List<KillingDeckCardProjectile>();
        if (!IsInsideTree()) return result;
        foreach (Node node in GetTree().GetNodesInGroup("killing_deck_card"))
        {
            if (node is KillingDeckCardProjectile card && card.OwnerPlayer == this &&
                GodotObject.IsInstanceValid(card) && !card.Finished)
                result.Add(card);
        }
        return result;
    }

    public SummonMinion? FindForbiddenMinionForTest() =>
        FindActiveMinionByKindForTest("ForbiddenMinion");

    public void SyncForbiddenMinionBuff()
    {
        bool has = false;
        foreach (SummonMinion minion in EnumerateActiveMinions())
        {
            if (minion.MinionKind == "ForbiddenMinion")
            {
                has = true;
                break;
            }
        }
        if (has && !IsDead)
        {
            if (!HasBuff(ForbiddenMinionBuffId))
                ApplyBuff(ForbiddenMinionBuffId, 0f);
        }
        else if (HasBuff(ForbiddenMinionBuffId))
        {
            RemoveBuff(ForbiddenMinionBuffId);
        }
    }

    public void SyncForbiddenMinionBuffForTest() => SyncForbiddenMinionBuff();

    internal void NotifyRuinousStaffShotFired()
    {
        RuinousStaffShotsFiredForTest++;
    }

    internal RuinousStaffShot? SpawnRuinousStaffShot(Vector3 origin, Vector3 velocityPxPerUpdate,
        int damage, float knockback, int armorPenetration)
    {
        if (_main == null) return null;
        var shot = new RuinousStaffShot
        {
            Name = "RuinousStaffShot1120",
            OwnerPlayer = this,
            SourceItemId = ForbiddenRuinStaffItemId,
            Damage = Mathf.Max(1, damage),
            Knockback = knockback,
            ArmorPenetration = armorPenetration,
            VelocityPxPerUpdate = velocityPxPerUpdate,
            ApplyDamageVariance = true,
            FastThenSlow = true,
        };
        _main.AddChild(shot);
        shot.GlobalPosition = origin;
        RuinousStaffShotsFiredForTest++;
        return shot;
    }

    /// <summary>
    /// Swarm Grenade (5466 / Buff 356 / Projectile 1027): DefaultToVanitypet sets
    /// useStyle 1, useTime/useAnimation 20, useSound Item2 and buffType 356.
    /// ItemCheck_ApplyPetBuffs adds Buff 356 for 3600 ticks; the follower itself
    /// is maintained by SpecialEquipmentController.DeadCellsSwarmPet while the
    /// item is owned (permanent project pet-buff convention).
    /// </summary>
    internal bool TryUseDeadCellsSwarmGrenade()
    {
        var selected = Inventory.SelectedItem;
        if (selected?.Type == null) return false;
        _useCooldown = Mathf.Max(_useCooldown, 20f / 60f);
        _swingDuration = 20f / 60f;
        _swingTimer = _swingDuration;
        ApplyBuff("DeadCellsSwarmBiter", 0f);
        DeadCellsSwarmGrenadeUseCountForTest++;
        PlayItemUseOrSound(selected.ItemId, "Item_2");
        return true;
    }

    /// <summary>
    /// Vanilla Player.ItemCheck_Shoot 5461 killingCardFireType cycle. Returns false
    /// only when casting fails (no camera/main or insufficient mana); the caller
    /// then plays the item's UseSound Item7.
    /// </summary>
    internal bool TryUseKillingDeck(int baseDamage, int weaponCritBonus)
    {
        if (_main == null || _camera3D == null) return false;
        var selected = Inventory.SelectedItem;
        if (selected?.Type == null) return false;
        int manaCost = ApplySelectedItemManaCost(KillingDeckManaCost);
        if (Mana < manaCost) return false;
        Mana -= manaCost;

        Vector3 forward = AimDirection;
        if (forward.LengthSquared() < 1e-5f) forward = -_camera3D.GlobalBasis.Z;
        if (forward.LengthSquared() < 1e-5f) forward = Vector3.Forward;
        forward = forward.Normalized();
        Vector3 spawnPos = AimOrigin + forward * 0.85f;

        int damage = ComputeMagicDamage(baseDamage);
        int critChance = MagicCritChance + SelectedItemCriticalBonus;
        float knockback = ApplySelectedPrefixKnockback(selected.Type.KnockBack ?? 5f);
        int armorPenetration = SelectedItemPrefixArmorPenetration;
        float shootSpeedPx = KillingDeckShootSpeedPxPerUpdate *
            (ItemPrefix.Get(selected.PrefixId)?.ShootSpeedMult ?? 1f);

        if (_killingCardFireType == 3)
        {
            var active = ActiveKillingDeckCardsForTest();
            bool anyNotReturning = false;
            foreach (var card in active)
            {
                if (card.Ai0 != 2)
                {
                    anyNotReturning = true;
                    break;
                }
            }
            if (!anyNotReturning)
                _killingCardFireType = 0;
        }

        int fireType = _killingCardFireType;
        KillingDeckLastFireTypeForTest = fireType;
        switch (fireType)
        {
            default:
            case 0:
                SpawnKillingDeckCard(spawnPos, forward * shootSpeedPx, damage, critChance,
                    knockback, armorPenetration, RandomCurveSign());
                break;
            case 1:
                SpawnKillingDeckCard(spawnPos, forward * shootSpeedPx, damage, critChance,
                    knockback, armorPenetration, RandomCurveSign());
                SpawnKillingDeckCard(spawnPos, -forward * shootSpeedPx, damage, critChance,
                    knockback, armorPenetration, RandomCurveSign());
                break;
            case 2:
                {
                    Vector3 fanAxis = Vector3.Up;
                    if (Mathf.Abs(forward.Dot(fanAxis)) > 0.95f) fanAxis = Vector3.Right;
                    int sign = -1;
                    for (int i = 0; i < KillingDeckFanCount; i++)
                    {
                        // Vanilla: num217 = PI/4 / (6-1); offsets span
                        // num217 * ((0-5)*0.5 + i) = -PI/8 .. +PI/8 (45 deg total).
                        float vanillaAngle = (KillingDeckFanHalfAngleRadians /
                            Mathf.Max(1f, KillingDeckFanCount - 1f)) *
                            (-(KillingDeckFanCount - 1) * 0.5f + i);
                        Vector3 dir = forward.Rotated(fanAxis, vanillaAngle).Normalized();
                        SpawnKillingDeckCard(spawnPos, dir * shootSpeedPx, damage, critChance,
                            knockback, armorPenetration, sign * KillingDeckCurveMagnitude);
                        if (GD.RandRange(0, 1) == 0)
                            sign *= -1;
                    }
                    break;
                }
            case 3:
                {
                    KillingDeckRecallCastsForTest++;
                    foreach (Node node in GetTree().GetNodesInGroup("killing_deck_card"))
                    {
                        if (node is not KillingDeckCardProjectile card ||
                            card.OwnerPlayer != this ||
                            !GodotObject.IsInstanceValid(card) || card.Finished)
                            continue;
                        card.RecallAndBurst();
                        KillingDeckCardsRecalledForTest++;
                    }
                    break;
                }
        }

        _killingCardFireType = fireType + 1;
        if (_killingCardFireType > 3) _killingCardFireType = 0;
        killingDeckCastsForTest++;
        return true;
    }

    private float RandomCurveSign() =>
        (GD.RandRange(0, 1) * 2 - 1) * KillingDeckCurveMagnitude;

    private void SpawnKillingDeckCard(Vector3 position, Vector3 velocityPx, int damage,
        int critChance, float knockback, int armorPenetration, float curveParam)
    {
        if (_main == null) return;
        var card = new KillingDeckCardProjectile
        {
            Name = "KillingDeckCard1024",
            OwnerPlayer = this,
            SourceItemId = DeadCellsKillingDeckItemId,
            Damage = damage,
            CritChance = critChance,
            Knockback = knockback,
            ArmorPenetration = armorPenetration,
            VelocityPxPerUpdate = velocityPx,
            CurveParam = curveParam,
        };
        _main.AddChild(card);
        card.GlobalPosition = position;
        KillingDeckCardsSpawnedForTest++;
    }

    /// <summary>
    /// Vanilla SpawnMinionOnCursor + LimitPointToPlayerReachableArea (Player.cs
    /// 41371-41400): item 6164 spawns Projectile 1119 at the cursor point inside
    /// the 30 x 16.875 world reachable box and sets ai0 = 45 (first attack cycle
    /// waits 45 ticks before attacking). The 3D cursor point is the terrain ray hit
    /// center, falling back to a forward point.
    /// </summary>
    internal Vector3 ResolveCursorMinionSpawnPosition()
    {
        Vector3 center = GlobalPosition + Vector3.Up * 0.95f;
        Vector3 forward = AimDirection;
        if (forward.LengthSquared() < 1e-5f) forward = Vector3.Forward;
        forward = forward.Normalized();
        using var hit = RaycastTerrain(30f);
        Vector3 target = hit != null && _main?.Terrain != null
            ? _main.Terrain.ToGlobal((Vector3)hit.Position + Vector3.One * 0.5f)
            : center + forward * 8f;
        Vector3 delta = target - center;
        delta.X = Mathf.Clamp(delta.X, -30f, 30f);
        delta.Z = Mathf.Clamp(delta.Z, -30f, 30f);
        delta.Y = Mathf.Clamp(delta.Y, -16.875f, 16.875f);
        return center + delta;
    }

    /// <summary>
    /// Vanilla PickSentryLandingSpot 5463: spawn at the mouse point (no ground snap).
    /// In 3D the cursor point is the terrain ray hit center or a forward aim point
    /// clamped to the reachable 30 x 16.875 world box around the player.
    /// </summary>
    internal Vector3 ResolveBarnacleSpawnPosition()
    {
        Vector3 center = GlobalPosition + Vector3.Up * 0.95f;
        Vector3 forward = AimDirection;
        if (forward.LengthSquared() < 1e-5f) forward = Vector3.Forward;
        forward = forward.Normalized();
        Vector3 target;
        var hit = RaycastTerrain(30f);
        if (hit != null && _main?.Terrain != null)
            target = _main.Terrain.ToGlobal((Vector3)hit.Position + Vector3.One * 0.5f) +
                Vector3.Up * 0.35f;
        else
            target = center + forward * 8f;
        Vector3 delta = target - center;
        delta.X = Mathf.Clamp(delta.X, -30f, 30f);
        delta.Z = Mathf.Clamp(delta.Z, -30f, 30f);
        delta.Y = Mathf.Clamp(delta.Y, -16.875f, 16.875f);
        return center + delta;
    }
}
