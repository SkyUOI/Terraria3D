using Godot;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 non-tag special effects for unique whips (Projectile.cs
/// 10338-10358 ApplyWhipDebuffs + 12132-12150 whip hit switch):
/// - Cool Whip (4911 / projectile 912): applies buff 324 Frostburn2 (240 ticks;
///   mapped to the project's shared "Frostburn" debuff) to the struck enemy;
///   if player.coolWhipBuff is inactive (!buff 312) spawns Projectile 917 Cool
///   Flake at the target center (damage 15, knockback 0, armorPen 30, local
///   immunity 20 ticks, penetrate -1); always applies player buff 312
///   CoolWhipPlayerBuff ("A Nice Buff") for 180 ticks.
/// - Cobwhip (5473 / projectile 1028): if player.cobWhipBuff is inactive
///   (!buff 365) spawns Projectile 1036 Tiny Spider at the target center (damage
///   2, knockback 0, armorPen 30, local immunity 20 ticks, penetrate -1); always
///   applies player buff 365 CobWhipPlayerBuff ("Whip Spider") for 180 ticks.
/// In vanilla the presence of buff 312 / 365 sets coolWhipBuff / cobWhipBuff in
/// Player.UpdateBuffs, which both suppresses extra spawns and keeps the existing
/// 917 / 1036 alive by resetting its timeLeft to 2 each tick; the projectile dies
/// one or two ticks after the buff expires. This implementation maps that to
/// Player.HasBuff("CoolWhip"/"CobWhip") checks in the projectile classes.
/// </summary>
public partial class Player
{
    public const int WhipCoolSnowflakeDamage = 15;
    public const int WhipCoolSnowflakeArmorPenetration = 30;
    public const int WhipCoolSnowflakeLocalCooldownTicks = 20;
    public const float WhipCoolBuffSeconds = 3f;
    public const int WhipCoolFrostburnTicks = 240;
    public const int WhipCobSpiderDamage = 2;
    public const int WhipCobSpiderArmorPenetration = 30;
    public const int WhipCobSpiderLocalCooldownTicks = 20;
    public const float WhipCobBuffSeconds = 3f;

    public int CoolWhipWhipHits { get; private set; }
    public int CoolWhipSnowflakeSpawns { get; private set; }
    public int CoolWhipFrostburnApplications { get; private set; }
    public int CobWhipWhipHits { get; private set; }
    public int CobWhipSpiderSpawns { get; private set; }

    public void ResetWhipSpecialEffectsForTest()
    {
        CoolWhipWhipHits = 0;
        CoolWhipSnowflakeSpawns = 0;
        CoolWhipFrostburnApplications = 0;
        CobWhipWhipHits = 0;
        CobWhipSpiderSpawns = 0;
    }

    /// <summary>Called from ApplyWhipTagToTarget on every whip hit (including Snake Band extra swings).</summary>
    internal void ApplyWhipSpecialOnHit(Node target, string itemId)
    {
        if (target is not Entity victim || !GodotObject.IsInstanceValid(victim)) return;
        if (itemId == "CoolWhip")
        {
            CoolWhipWhipHits++;
            if (!victim.IsDead && !victim.IsQueuedForDeletion())
            {
                // Projectile.cs 10344-10346: ApplyWhipDebuffs case 912 adds buff 324 (Frostburn2).
                victim.ApplyEntityDebuff("Frostburn", WhipCoolFrostburnTicks / 60f);
                CoolWhipFrostburnApplications++;
            }
            if (!HasBuff("CoolWhip"))
            {
                var main = GetWhipProcMain();
                if (main != null)
                {
                    var snowflake = new WhipSnowflakeProjectile
                    {
                        Name = "CoolWhipSnowflake917",
                        OwnerPlayer = this,
                        Damage = WhipCoolSnowflakeDamage,
                        Knockback = 0f,
                    };
                    main.AddChild(snowflake);
                    snowflake.GlobalPosition = victim.GlobalPosition + Vector3.Up * 0.7f;
                    CoolWhipSnowflakeSpawns++;
                }
            }
            ApplyBuff("CoolWhip", WhipCoolBuffSeconds);
        }
        else if (itemId == "CobWhip")
        {
            CobWhipWhipHits++;
            if (!HasBuff("CobWhip"))
            {
                var main = GetWhipProcMain();
                if (main != null)
                {
                    var spider = new WhipTinySpiderProjectile
                    {
                        Name = "CobWhipTinySpider1036",
                        OwnerPlayer = this,
                        Damage = WhipCobSpiderDamage,
                        Knockback = 0f,
                    };
                    main.AddChild(spider);
                    spider.GlobalPosition = victim.GlobalPosition + Vector3.Up * 0.7f;
                    CobWhipSpiderSpawns++;
                }
            }
            ApplyBuff("CobWhip", WhipCobBuffSeconds);
        }
    }
}
