using System;
using Godot;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 summon/sentry staff helpers:
/// - Spider Staff (2551) cycles Projectiles 390/391/392 via nextCycledSpiderMinionType.
/// - Queen Spider Staff (2366) Projectile 377 fires Projectile 378 eggs (60-tick life)
///   which on death spawn 2-4 Projectile 379 spiderlings (life 300 ticks, Venom 2-4s).
/// </summary>
public partial class Player
{
    private int _nextSpiderMinionVariant;
    public int QueenSpiderlingsSpawnedForTest { get; private set; }

    public void ResetSummonStavesForTest()
    {
        _nextSpiderMinionVariant = 0;
        QueenSpiderlingsSpawnedForTest = 0;
    }

    internal int NextSpiderMinionVariant()
    {
        int variant = _nextSpiderMinionVariant;
        _nextSpiderMinionVariant = (variant + 1) % 3;
        return variant;
    }

    internal void SpawnQueenSpiderlings(Vector3 position, Vector3 velocity, int damage,
        float knockback, int armorPenetration)
    {
        if (_main == null || _main.Network?.IsClient == true) return;
        int count = GD.RandRange(2, 3);
        if (GD.RandRange(0, 4) == 0) count++;
        const float pxWorld = 0.5f / 16f;
        const float pxPerTickToWorld = pxWorld * 60f;
        Vector3 oldPx = velocity / pxPerTickToWorld;
        for (int i = 0; i < count; i++)
        {
            float fx = 1f + (float)GD.RandRange(-20, 20) * 0.01f;
            float fy = 1f + (float)GD.RandRange(-20, 20) * 0.01f;
            float fz = 1f + (float)GD.RandRange(-20, 20) * 0.01f;
            Vector3 velPx = new(oldPx.X * fx, oldPx.Y * fy, oldPx.Z * fz);
            float speedPx = velPx.Length();
            if (speedPx < 0.5f) speedPx = 3f;
            Vector3 dir = velPx.LengthSquared() > 0.0001f ? velPx / speedPx : Vector3.Forward;
            var spiderling = new MagicProjectile
            {
                Name = "QueenSpiderling",
                OwnerPlayer = this,
                Velocity = dir * (speedPx * pxPerTickToWorld),
                Damage = damage,
                CritChance = 0,
                ApplyDamageVariance = true,
                PierceRemaining = 1,
                Knockback = knockback,
                ArmorPenetration = armorPenetration,
                Kind = DamageType.Summon,
                SpriteName = "Projectile_379",
                SpriteFrames = 4,
                SpriteColumns = 1,
                SpriteRows = 4,
                SpritePixelWorldSize = pxWorld,
                SpriteFps = 12f,
                LifeSeconds = 300f / 60f,
                CollisionRadius = 0.35f,
                GravityScale = 0.2f * pxWorld * 3600f / 9.8f,
                GravityDelaySeconds = 0f,
                MaxFallSpeed = 30f,
                HomingRange = 2000f * pxWorld,
                HomingSpeed = 5f * pxPerTickToWorld,
                HomingTurn = 0.12f,
                BounceOnTerrain = true,
                MaxTerrainBounces = -1,
                TerrainBounceDamping = 0.6f,
                TerrainBounceMinSpeedPx = 2f,
                DieOnTerrain = true,
                HitBuffId = "Venom",
                HitBuffSeconds = (float)GD.RandRange(2, 4),
                SourceItemId = "QueenSpiderling",
                SkipLegacySpecDefaults = true,
            };
            _main.AddChild(spiderling);
            spiderling.GlobalPosition = position;
            QueenSpiderlingsSpawnedForTest++;
        }
    }
}
