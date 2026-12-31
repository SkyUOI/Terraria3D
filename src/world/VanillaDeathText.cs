using System;
using System.Globalization;
using Godot;
using Terraria3D.entities;
using Terraria3D.entities.bosses;
using Terraria3D.items;

namespace Terraria3D;

public enum PlayerDeathSourceKind
{
    Other,
    Npc,
    Projectile,
    Player,
    Custom,
}

/// <summary>
/// Project representation of vanilla 1.4.6.2 <c>PlayerDeathReason</c>
/// (Terraria/DataStructures/PlayerDeathReason.cs). Unlike the legacy project path that only
/// carried <see cref="DamageType"/>, this records whether the fatal hit came from an NPC,
/// a projectile, another player, a custom reason, or one of vanilla's <c>ByOther</c> ids.
/// </summary>
public readonly record struct PlayerDeathSource
{
    public PlayerDeathSourceKind Kind { get; init; }
    public int Other { get; init; }
    public string NpcName { get; init; }
    public string PlayerName { get; init; }
    public string ProjectileName { get; init; }
    public string ItemName { get; init; }
    public string CustomReason { get; init; }

    public static PlayerDeathSource ByOther(int other) => new()
    {
        Kind = PlayerDeathSourceKind.Other,
        Other = other,
    };

    public static PlayerDeathSource ByNpc(string npcName) => new()
    {
        Kind = PlayerDeathSourceKind.Npc,
        NpcName = npcName ?? string.Empty,
    };

    public static PlayerDeathSource ByProjectile(string projectileName) => new()
    {
        Kind = PlayerDeathSourceKind.Projectile,
        ProjectileName = projectileName ?? string.Empty,
    };

    public static PlayerDeathSource ByPlayer(string playerName, string itemOrProjectileName) => new()
    {
        Kind = PlayerDeathSourceKind.Player,
        PlayerName = playerName ?? string.Empty,
        ItemName = itemOrProjectileName ?? string.Empty,
    };

    public static PlayerDeathSource ByCustom(string reason) => new()
    {
        Kind = PlayerDeathSourceKind.Custom,
        CustomReason = reason ?? string.Empty,
    };
}

public readonly record struct PlayerDeathResolution(
    string Key,
    string Text,
    string GenericKey,
    int OtherCause);

/// <summary>
/// Faithful port of vanilla <c>Lang.CreateDeathMessage</c> (Terraria/Lang.cs) plus the
/// source-name helpers needed by <see cref="PlayerDeathReason"/> call sites in the 3D project.
/// </summary>
public static class VanillaDeathMessages
{
    // Game.EmojiName / Irony: 77 DeathTextGeneric lines in en-US Main.json order.
    private static readonly string[] GenericSuffixes =
    [
        "Slain", "Eviscerated", "Murdered", "FaceTornOff",
        "EntrailsRippedOut", "Destroyed", "SkullCrushed", "Massacred",
        "Impaled", "TornInHalf", "Decapitated", "ArmTornOff",
        "InnardsBecameOutards", "Dissected", "ExtremitiesDetached", "Mangled",
        "Ruptured", "PileOfFlesh", "Removed", "Snapped",
        "Cut", "Chopped", "Plead", "Ripped",
        "Flailing", "HeadRemoved", "Unplugged", "JourneysEnd",
        "Trashed", "Macerated", "Exsanguinated", "BoneZone",
        "Lobotomy", "Pulp", "SadMeat", "Shattered",
        "MonsterFood", "Remodeled", "LostBlood", "PeeledCap",
        "TopKnot", "Parts", "Sauce", "SpineRip",
        "Streak", "Amputated", "NeckSnap", "Shredded",
        "FatalInjury", "ExpirationDate", "Incompetence", "Extractinated",
        "Euthanized", "BottomUp", "Deboned", "Stolen",
        "Depravity", "Disc", "Science", "Brain",
        "LongPig", "TheFarm", "PoppedClogs", "Ticker",
        "Whacked", "RubbedOut", "Degloved", "Flayed",
        "Ganked", "Spanked", "GotGot", "Murked",
        "GlassCoffin", "WrongGrass", "Forgotten", "Smote",
        "DirtJail",
    ];

    public static int GenericLineCount => GenericSuffixes.Length;
    public static string GenericSuffix(int index) =>
        index >= 0 && index < GenericSuffixes.Length ? GenericSuffixes[index] : GenericSuffixes[0];

    public static PlayerDeathSource ForNpcType(string typeId, string? givenName = null)
    {
        string typeName = VanillaChat.NpcTypeName(typeId);
        if (string.IsNullOrWhiteSpace(givenName))
            return PlayerDeathSource.ByNpc(typeName);
        return PlayerDeathSource.ByNpc(VanillaChat.Format("Main.Game.NPCTitle", givenName, typeName));
    }

    public static PlayerDeathSource ForNpcNetId(int netId) =>
        PlayerDeathSource.ByNpc(VanillaChat.NpcName(netId));

    public static PlayerDeathSource ForEntity(Entity entity)
    {
        if (entity is entities.npcs.Npc npc)
            return ForNpcType(npc.TypeId, npc.GivenName);
        return ForNpcType(entity.TypeId);
    }

    public static PlayerDeathSource ForProjectileId(int projectileId)
    {
        string name = VanillaChat.ProjectileNameFromId(projectileId);
        return string.IsNullOrWhiteSpace(name)
            ? PlayerDeathSource.ByOther(Player.VanillaDeathOtherSlain)
            : PlayerDeathSource.ByProjectile(name);
    }

    public static PlayerDeathSource ForProjectileSprite(string spriteName) =>
        ForProjectileName(VanillaChat.ProjectileNameFromSprite(spriteName));

    public static PlayerDeathSource ForProjectileName(string projectileName) =>
        string.IsNullOrWhiteSpace(projectileName)
            ? PlayerDeathSource.ByOther(Player.VanillaDeathOtherSlain)
            : PlayerDeathSource.ByProjectile(projectileName);

    public static PlayerDeathSource ForProjectileKey(string keyOrSuffix) =>
        ForProjectileName(VanillaChat.ProjectileNameFromKeyOrSuffix(keyOrSuffix));

    /// <summary>
    /// Resolve a <see cref="BossHazardProjectile"/> source from its vanilla sprite/NPC id or
    /// explicit vanilla projectile name. Detonating Bubble ("NPC_371") is a vanilla NPC and
    /// therefore prints <c>DeathSource.NPC</c>, while projectile sprites print
    /// <c>DeathSource.Projectile</c>.
    /// </summary>
    public static PlayerDeathSource ForHazardProjectile(BossHazardProjectile projectile)
    {
        if (!string.IsNullOrWhiteSpace(projectile.VanillaNpcName))
            return ForNpcType(projectile.VanillaNpcName);
        if (!string.IsNullOrWhiteSpace(projectile.VanillaProjectileName))
            return ForProjectileName(VanillaChat.ProjectileNameFromKeyOrSuffix(projectile.VanillaProjectileName));
        if (projectile.TreeShakeProjectileId > 0)
            return ForProjectileId(projectile.TreeShakeProjectileId);
        if (!string.IsNullOrWhiteSpace(projectile.SpriteName))
        {
            if (projectile.SpriteName.StartsWith("NPC_", StringComparison.Ordinal) &&
                int.TryParse(projectile.SpriteName.AsSpan(4), NumberStyles.Integer,
                    CultureInfo.InvariantCulture, out int npcId))
                return ForNpcNetId(npcId);
            return ForProjectileSprite(projectile.SpriteName);
        }
        return PlayerDeathSource.ByOther(Player.VanillaDeathOtherSlain);
    }

    public static PlayerDeathResolution Resolve(
        string deadPlayerName,
        string worldName,
        PlayerDeathSource source,
        int variantRollOverride = -1,
        int genericRollOverride = -1)
    {
        if (string.IsNullOrWhiteSpace(deadPlayerName))
            deadPlayerName = VanillaChat.Text("Main.Terraria3D.MP.DefaultPlayer");
        worldName ??= string.Empty;

        int genericRoll = genericRollOverride > 0
            ? Math.Clamp(genericRollOverride, 1, GenericSuffixes.Length)
            : GD.RandRange(1, GenericSuffixes.Length);
        string genericKey = "Main.DeathTextGeneric." + GenericSuffixes[genericRoll - 1];
        string genericText = VanillaChat.Format(genericKey, deadPlayerName, worldName);

        int Roll(int max) => variantRollOverride > 0
            ? Math.Clamp(variantRollOverride, 1, max)
            : GD.RandRange(1, max);

        switch (source.Kind)
        {
            case PlayerDeathSourceKind.Custom:
                return new PlayerDeathResolution(
                    string.Empty, source.CustomReason ?? string.Empty, genericKey, Player.VanillaDeathOtherSlain);

            case PlayerDeathSourceKind.Player:
                return new PlayerDeathResolution(
                    "Main.DeathSource.Player",
                    VanillaChat.Format("Main.DeathSource.Player", genericText, source.PlayerName, source.ItemName),
                    genericKey,
                    Player.VanillaDeathOtherSlain);

            case PlayerDeathSourceKind.Npc:
                return new PlayerDeathResolution(
                    "Main.DeathSource.NPC",
                    VanillaChat.Format("Main.DeathSource.NPC", genericText, source.NpcName),
                    genericKey,
                    Player.VanillaDeathOtherSlain);

            case PlayerDeathSourceKind.Projectile:
                return new PlayerDeathResolution(
                    "Main.DeathSource.Projectile",
                    VanillaChat.Format("Main.DeathSource.Projectile", genericText, source.ProjectileName),
                    genericKey,
                    Player.VanillaDeathOtherSlain);
        }

        int other = source.Other;
        string key;
        string text;
        switch (other)
        {
            case 0:
                key = $"Main.DeathText.Fell_{Roll(9)}";
                text = VanillaChat.Format(key, deadPlayerName);
                break;
            case 1:
                key = $"Main.DeathText.Drowned_{Roll(7)}";
                text = VanillaChat.Format(key, deadPlayerName);
                break;
            case 2:
                key = $"Main.DeathText.Lava_{Roll(5)}";
                text = VanillaChat.Format(key, deadPlayerName);
                break;
            case 3:
                key = "Main.DeathText.Default";
                text = VanillaChat.Format(key, genericText);
                break;
            case 4:
                key = "Main.DeathText.Slain";
                text = VanillaChat.Format(key, deadPlayerName);
                break;
            case 5:
                key = $"Main.DeathText.Petrified_{Roll(4)}";
                text = VanillaChat.Format(key, deadPlayerName);
                break;
            case 6:
                key = "Main.DeathText.Stabbed";
                text = VanillaChat.Format(key, deadPlayerName);
                break;
            case 7:
                key = $"Main.DeathText.Suffocated_{Roll(2)}";
                text = VanillaChat.Format(key, deadPlayerName);
                break;
            case 8:
                key = $"Main.DeathText.Burned_{Roll(4)}";
                text = VanillaChat.Format(key, deadPlayerName);
                break;
            case 9:
                key = "Main.DeathText.Poisoned";
                text = VanillaChat.Format(key, deadPlayerName);
                break;
            case 10:
                key = $"Main.DeathText.Electrocuted_{Roll(4)}";
                text = VanillaChat.Format(key, deadPlayerName);
                break;
            case 11:
                key = "Main.DeathText.TriedToEscape";
                text = VanillaChat.Format(key, deadPlayerName);
                break;
            case 12:
                key = $"Main.DeathText.WasLicked_{Roll(2)}";
                text = VanillaChat.Format(key, deadPlayerName);
                break;
            case 13:
                key = "Main.DeathText.Teleport_1";
                text = VanillaChat.Format(key, deadPlayerName);
                break;
            case 14:
                key = "Main.DeathText.Teleport_2_Male";
                text = VanillaChat.Format(key, deadPlayerName);
                break;
            case 15:
                key = "Main.DeathText.Teleport_2_Female";
                text = VanillaChat.Format(key, deadPlayerName);
                break;
            case 16:
                key = "Main.DeathText.Inferno";
                text = VanillaChat.Format(key, deadPlayerName);
                break;
            case 17:
                key = "Main.DeathText.DiedInTheDark";
                text = VanillaChat.Format(key, deadPlayerName);
                break;
            case 18:
                key = $"Main.DeathText.Starved_{Roll(3)}";
                text = VanillaChat.Format(key, deadPlayerName);
                break;
            case 19:
                key = $"Main.DeathText.Space_{Roll(5)}";
                text = VanillaChat.Format(key, deadPlayerName, worldName);
                break;
            case 20:
                key = "Main.DeathText.TeamTank";
                text = VanillaChat.Format(key, deadPlayerName);
                break;
            case 21:
                key = $"Main.DeathText.Underground_{Roll(5)}";
                text = VanillaChat.Format(key, deadPlayerName, worldName);
                break;
            case 22:
                key = $"Main.DeathText.VampireBurningInDaylight_{Roll(6)}";
                text = VanillaChat.Format(key, deadPlayerName, worldName);
                break;
            case 23:
                key = "Main.DeathText.Spored";
                text = VanillaChat.Format(key, deadPlayerName);
                break;
            default:
                key = "Main.DeathText.Slain";
                text = VanillaChat.Format(key, deadPlayerName);
                other = Player.VanillaDeathOtherLegacySlain;
                break;
        }
        return new PlayerDeathResolution(key, text, genericKey, other);
    }
}
