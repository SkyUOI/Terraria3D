using Godot;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Pirate invasion drop item mechanics (vanilla 1.4.6.2):
/// - Coin Gun (item 905): uses AmmoID.Coin from the coin slots/main inventory; each coin type
///   fires its own Projectile 158/159/160/161 with 25/50/100/200 damage and 11..14 px/tick.
/// - Dead Cells Barrel Launcher (item 5460): fires Projectile 1023 (100 damage, 8 knockback,
///   11 px/tick, bouncing barrel with 1.33x damage after bounce and 192px explosion).
/// - Lucky Coin (item 855): 1/5 chance on enemy death to drop 1-10 extra coins, with vanilla
///   1/10 Silver and 1/100 Gold upgrade rolls.
/// </summary>
public partial class Player
{
    private sealed record CoinAmmoSpec(string CoinId, string SpriteName, int Damage, float SpeedPx, Color Color);

    private static readonly CoinAmmoSpec[] CoinAmmoTable =
    [
        new("CopperCoin", "Projectile_158", 25, 1f, new Color(0.889f, 0.463f, 0.298f)),
        new("SilverCoin", "Projectile_159", 50, 2f, new Color(0.631f, 0.675f, 0.678f)),
        new("GoldCoin", "Projectile_160", 100, 3f, new Color(0.8f, 0.71f, 0.282f)),
        new("PlatinumCoin", "Projectile_161", 200, 4f, new Color(0.682f, 0.761f, 0.769f)),
    ];

    private const float CoinGunShootSpeedPx = 10f;

    public bool HasLuckyCoinEquipped => Equipment.HasAccessory("LuckyCoin");
    public bool HasDiscountCardEquipped => Equipment.HasAccessory("DiscountCard");
    public bool HasGoldRingEquipped => Equipment.HasAccessory("GoldRing");

    private bool TryConsumeCoinAmmo(out CoinAmmoSpec ammo)
    {
        ammo = CoinAmmoTable[0];
        for (int i = 0; i < CoinAmmoTable.Length; i++)
        {
            var stack = Inventory.Coins[i];
            if (stack.IsEmpty || stack.ItemId != CoinAmmoTable[i].CoinId || stack.Amount <= 0) continue;
            ammo = CoinAmmoTable[i];
            float coinSave = Equipment.GetAmmoSaveChanceForAmmo("coin");
            bool saved = coinSave > 0f && GD.Randf() < coinSave;
            if (!saved)
            {
                stack.Amount--;
                if (stack.Amount <= 0) Inventory.Coins[i] = ItemStack.Empty;
            }
            return true;
        }
        // Defensive fallback if a caller placed coin items directly into the main inventory.
        foreach (var stack in Inventory.Main)
        {
            if (stack.IsEmpty || string.IsNullOrEmpty(stack.ItemId)) continue;
            for (int i = 0; i < CoinAmmoTable.Length; i++)
            {
                if (stack.ItemId != CoinAmmoTable[i].CoinId) continue;
                ammo = CoinAmmoTable[i];
                stack.Amount--;
                if (stack.Amount <= 0) stack.Clear();
                return true;
            }
        }
        return false;
    }

    /// <summary>Coin Gun (905): consumes one coin and fires 158/159/160/161.</summary>
    public bool TryFireCoinGun(int baseDamage)
    {
        if (_camera3D == null || _main == null) return false;
        if (!TryConsumeCoinAmmo(out var ammo)) return false;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        Vector3 spawnPos = _camera3D.GlobalPosition + forward * 0.9f;
        float speed = (CoinGunShootSpeedPx + ammo.SpeedPx) / BarrelProjectile.PixelsPerTile *
            Constants.BlockSize * 60f;
        int critChance = RangedCritChance + SelectedItemCriticalBonus;
        var projectile = new GunProjectile
        {
            Name = "CoinGunShot",
            Velocity = forward * speed,
            Damage = ComputeRangedDamage(ammo.Damage),
            CritChance = critChance,
            ApplyDamageVariance = true,
            OwnerPlayer = this,
            Kind = DamageType.Ranged,
            Knockback = ApplySelectedPrefixKnockback(2f),
            BoltColor = ammo.Color,
            LifeSeconds = 10f,
            PierceRemaining = 1,
            SpriteName = ammo.SpriteName,
            SpriteFrames = 1,
            SpritePixelWorldSize = 0.03125f,
            SpriteFps = 10f,
        };
        _main.AddChild(projectile);
        projectile.GlobalPosition = spawnPos;
        return true;
    }

    /// <summary>Dead Cells Barrel Launcher (5460): fires Projectile 1023.</summary>
    public bool TryFireBarrelLauncher(int baseDamage)
    {
        if (_camera3D == null || _main == null) return false;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        Vector3 spawnPos = _camera3D.GlobalPosition + forward * 0.95f;
        int critChance = RangedCritChance + SelectedItemCriticalBonus;
        var projectile = new BarrelProjectile
        {
            Name = "BarrelLauncherShot",
            Velocity = forward * BarrelProjectile.SpeedUnitsPerSecond,
            Damage = ComputeRangedDamage(baseDamage),
            CritChance = critChance,
            ApplyDamageVariance = true,
            Knockback = ApplySelectedPrefixKnockback(8f),
            OwnerPlayer = this,
        };
        _main.AddChild(projectile);
        projectile.GlobalPosition = spawnPos;
        return true;
    }

    /// <summary>Vanilla Lucky Coin on-hit drop: 1/5 chance, 1-10 coins, 1/10 Silver, 1/100 Gold.</summary>
    public bool TryDropLuckyCoin(Vector3 position)
    {
        if (!HasLuckyCoinEquipped) return false;
        if (GD.RandRange(1, 5) != 1) return false;
        bool silver = GD.RandRange(1, 10) == 1;
        bool gold = GD.RandRange(1, 100) == 1;
        int amount = GD.RandRange(1, 10);
        return SpawnLuckyCoinDrop(position, silver, gold, amount);
    }

    /// <summary>Deterministic test entry for the Lucky Coin drop table.</summary>
    public bool DropLuckyCoinForTest(Vector3 position, bool silver, bool gold, int amount) =>
        SpawnLuckyCoinDrop(position, silver, gold, amount);

    private bool SpawnLuckyCoinDrop(Vector3 position, bool silver, bool gold, int amount)
    {
        if (!HasLuckyCoinEquipped) return false;
        var main = _main ?? GetTree()?.CurrentScene as Main;
        if (main?.SpawnManager == null || main.Network?.IsClient == true) return false;
        string coin = gold ? "GoldCoin" : silver ? "SilverCoin" : "CopperCoin";
        return main.SpawnManager.SpawnDroppedItem(coin, Mathf.Clamp(amount, 1, 10), position) != null;
    }
}
