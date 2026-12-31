using System;
using Godot;
using Terraria3D.audio;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 permanent upgrade items and town pet licenses:
/// Player.ItemCheck_UseCombatBook / ItemCheck_UsePeddlersSatchel / ItemCheck_UsePetLicenses
/// and NPC.UnlockOrExchangePet.
/// </summary>
public partial class Player
{
    private bool TryUseVanillaUnlockItem(string itemId)
    {
        if (_main == null) return false;
        bool unlockItem = itemId is "CombatBook" or "CombatBookVolumeTwo" or "PeddlersSatchel" or
            "LicenseCat" or "LicenseDog" or "LicenseBunny";
        bool specialItem = itemId is "SolarTablet" or "BloodMoonStarter" or "BeachBall" or "ScryingOrb";
        bool golfItem = IsVanillaGolfItem(itemId);
        if (!unlockItem && !specialItem && !golfItem) return false;
        // Vanilla ItemCheck_Use* requires ItemTimeIsZero (45-tick ApplyItemTime animation).
        if (_useCooldown > 0f) return true;
        if (golfItem) return TryUseVanillaGolfItem(itemId);
        if (specialItem) return TryUseVanillaSpecialItem(itemId);
        return itemId switch
        {
            "CombatBook" => TryUseVanillaPermanentUpgrade(
                itemId, _main.CombatBookUsed, () => _main.CombatBookUsed = true, "Main.Misc.CombatBookUsed"),
            "CombatBookVolumeTwo" => TryUseVanillaPermanentUpgrade(
                itemId, _main.CombatBookVolumeTwoUsed, () => _main.CombatBookVolumeTwoUsed = true,
                "Main.Misc.CombatBookVolumeTwoUsed"),
            "PeddlersSatchel" => TryUseVanillaPermanentUpgrade(
                itemId, _main.PeddlersSatchelUsed, () => _main.PeddlersSatchelUsed = true,
                "Main.Misc.PeddlersSatchelUsed"),
            "LicenseCat" => TryUseVanillaPetLicense(itemId, "TownCat", "Main.Misc.LicenseCatUsed"),
            "LicenseDog" => TryUseVanillaPetLicense(itemId, "TownDog", "Main.Misc.LicenseDogUsed"),
            "LicenseBunny" => TryUseVanillaPetLicense(itemId, "TownBunny", "Main.Misc.LicenseBunnyUsed"),
            _ => false,
        };
    }

    /// <summary>
    /// Vanilla Player.ItemCheck_UseEventItems (Solar Tablet 2767 / Bloody Tear 4271) and
    /// ItemCheck_Shoot for the special Beach Ball (Item 859 -> Projectile 155).
    /// </summary>
    private bool TryUseVanillaSpecialItem(string itemId)
    {
        if (_main == null) return false;
        switch (itemId)
        {
            case "SolarTablet":
                return TryUseSolarTablet();
            case "BloodMoonStarter":
                return TryUseBloodMoonStarter();
            case "BeachBall":
                return TryUseBeachBall();
            case "ScryingOrb":
                return TryUseScryingOrb();
            default:
                return false;
        }
    }

    /// <summary>Test override for vanilla AnyoneToSpectate(): -1 normal, 0 none, 1 present.</summary>
    public int ScryingOrbAnyoneOverrideForTest { get; set; } = -1;

    private bool TryUseScryingOrb()
    {
        var main = _main;
        if (main == null) return false;
        var net = main.Network;
        bool multiplayer = net is { SessionActive: true };
        bool anyone = ScryingOrbAnyoneOverrideForTest >= 0
            ? ScryingOrbAnyoneOverrideForTest != 0
            : multiplayer && (net!.IsHosting ? net.RemotePlayerCount > 0 : true);
        if (anyone)
        {
            // Vanilla: SoundEngine.PlaySound(SoundID.Item197) + SpectateNextPlayer(1, includeSelf:false);
            // no chat line. The 3D camera has no spectate mode, so only feedback is played.
            PlayItemUseOrSound("ScryingOrb", "Item_197", -4f, 0.04f);
            _useCooldown = Mathf.Max(_useCooldown, 100f / 60f);
            return true;
        }
        PlayItemUseOrSound("ScryingOrb", "Item_198", -4f, 0.04f);
        VanillaChat.SayServerMessageLocal(main, multiplayer ? "Main.Game.SpectateNoTargets" : "Main.Game.SpectateSinglePlayer");
        _useCooldown = Mathf.Max(_useCooldown, 100f / 60f);
        return true;
    }

    private bool TryUseSolarTablet()
    {
        var main = _main;
        var events = main?.WorldEvents;
        if (main == null || events == null) return false;
        if (main.Network?.IsClient == true) return true;
        bool day = main.DayCycleNode != null && !main.DayCycleNode.IsNight;
        if (!day || events.IsSolarEclipse) return true;
        // StartEclipse enforces Hardmode and broadcasts LegacyMisc.20 / 106 in ChatColors.World.
        if (!events.StartEclipse()) return true;
        CompleteVanillaEventItemUse("SolarTablet");
        return true;
    }

    private bool TryUseBloodMoonStarter()
    {
        var main = _main;
        var events = main?.WorldEvents;
        if (main == null || events == null) return false;
        if (main.Network?.IsClient == true) return true;
        bool night = main.DayCycleNode != null && main.DayCycleNode.IsNight;
        if (!night || events.IsBloodMoon) return true;
        // StartBloodMoon broadcasts LegacyMisc.8 in ChatColors.World.
        events.StartBloodMoon();
        CompleteVanillaEventItemUse("BloodMoonStarter");
        return true;
    }

    private bool TryUseBeachBall()
    {
        var main = _main;
        if (main == null || _camera3D == null) return false;
        if (main.Network?.IsClient == true) return true;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        if (forward.LengthSquared() < 0.0001f) forward = -GlobalBasis.Z.Normalized();
        var ball = new BeachBallProjectile
        {
            OwnerPlayer = this,
            // Item 859 shootSpeed = 6 px/tick -> 11.25 world units/s.
            Velocity = forward * (6f * Constants.BlockSize / 16f * 60f),
        };
        main.AddChild(ball);
        ball.GlobalPosition = GlobalPosition + Vector3.Up * 1.05f + forward * 0.45f;
        PlayItemUseOrSound("BeachBall", "Item_1", -4f, 0.08f);
        _useCooldown = Mathf.Max(_useCooldown, 20f / 60f);
        Inventory.RemoveItem(Inventory.SelectedIndex, 1);
        return true;
    }

    private void CompleteVanillaEventItemUse(string itemId)
    {
        // Vanilla Player.ItemCheck_UseEventItems: ApplyItemTime (useTime 45) + SoundEngine 15 (Roar_0).
        PlayItemUseOrSound(itemId, "Roar_0", -4f, 0.04f);
        _useCooldown = Mathf.Max(_useCooldown, 45f / 60f);
        Inventory.RemoveItem(Inventory.SelectedIndex, 1);
    }

    // ── Vanilla golf (Item 3989/4242..4255 balls, Item 4039/4092..4094/4587..4598 clubs) ──

    private readonly record struct GolfClubProperties(
        float MinX, float MinY, float MaxX, float MaxY, float RoughLandResistance)
    {
        public float HorizontalMinLength => MinX;
        public float HorizontalMaxLength => MaxX;
    }

    private static bool IsVanillaGolfBallItem(string itemId) =>
        itemId == "GolfBall" || itemId.StartsWith("GolfBallDyed", StringComparison.Ordinal);

    private static bool IsVanillaGolfClubItem(string? itemId) => itemId != null &&
        TryGetGolfClubProperties(itemId, out _);

    private static bool IsVanillaGolfItem(string itemId) =>
        IsVanillaGolfBallItem(itemId) || IsVanillaGolfClubItem(itemId);

    private static string GolfBallProjectileNameKey(string itemId) =>
        "Projectiles.ProjectileName." + (itemId == "GolfBall" ? "DirtGolfBall" : itemId);

    private static bool TryGetGolfClubProperties(string itemId, out GolfClubProperties props)
    {
        // Vanilla GolfHelper.GetClubProperties(short itemId) (Item IDs in comments).
        props = itemId switch
        {
            "GolfClubIron" or "GolfClubStoneIron" or "GolfClubMythrilIron" or "GolfClubTitaniumIron" =>
                new(0.25f, 0.25f, 1f, 1f, 0f), // 4039 / 4587 / 4591 / 4595
            "GolfClubPutter" or "GolfClubRustyPutter" or "GolfClubLeadPutter" or "GolfClubShroomitePutter" =>
                new(0f, 0f, 0.25f, 0.25f, 0f), // 4092 / 4588 / 4592 / 4596
            "GolfClubWedge" or "GolfClubBronzeWedge" or "GolfClubGoldWedge" or "GolfClubDiamondWedge" =>
                new(0.25f, 0.25f, 0.65f, 1.5f, 1f), // 4093 / 4589 / 4593 / 4597
            "GolfClubDriver" or "GolfClubWoodDriver" or "GolfClubPearlwoodDriver" or "GolfClubChlorophyteDriver" =>
                new(0.25f, 0.25f, 1.5f, 0.65f, 0f), // 4094 / 4590 / 4594 / 4598
            _ => default,
        };
        return props.MaxX > 0.0001f || props.MaxY > 0.0001f;
    }

    /// <summary>Vanilla GolfHelper.CalculateShotStrength for a straight horizontal 300px mouse offset.</summary>
    private static float GolfHorizontalShotStrengthPxPerTick(GolfClubProperties props)
    {
        float num = props.HorizontalMaxLength;
        float num2 = props.HorizontalMinLength;
        float num3 = Mathf.Clamp(1f, num2, num);
        return num3 * 32f;
    }

    private bool TryUseVanillaGolfItem(string itemId)
    {
        if (_main == null) return false;
        return IsVanillaGolfBallItem(itemId) ? TryUseGolfBall(itemId) : TryUseGolfClub(itemId);
    }

    private bool TryUseGolfBall(string itemId)
    {
        var main = _main;
        if (main == null) return false;
        Vector3 forward = _camera3D != null
            ? -_camera3D.GlobalBasis.Z.Normalized()
            : -GlobalBasis.Z.Normalized();
        if (forward.LengthSquared() < 0.0001f) forward = Vector3.Back;

        // Vanilla TryPlacingAGolfBallNearANearbyTee: using a ball near a placed Golf Tee (tile 494)
        // clears the owner's previous balls and rests a fresh ball on the tee (ai[1] = -1).
        var tee = FindNearestPlacedFurniture("GolfTee", GlobalPosition, 4f);
        if (tee != null)
        {
            foreach (Node node in GetTree().GetNodesInGroup("golf_ball_projectile"))
            {
                if (node is GolfBallProjectile old && old.OwnerPlayer == this)
                    old.QueueFree();
            }
            var teeBall = SpawnGolfBall(itemId, tee.GlobalPosition + Vector3.Up * 0.18f, Vector3.Zero);
            teeBall.PlaceOnTee();
        }
        else
        {
            // DefaultToGolfBall: shootSpeed 12 px/tick, gravity applies after spawning.
            SpawnGolfBall(itemId,
                GlobalPosition + Vector3.Up * 0.55f + forward * 0.45f,
                forward * (12f * GolfBallProjectile.VelocityScale));
        }
        PlayItemUseOrSound(itemId, "Item_1", -4f, 0.04f);
        _useCooldown = Mathf.Max(_useCooldown, 15f / 60f);
        Inventory.RemoveItem(Inventory.SelectedIndex, 1);
        return true;
    }

    private bool TryUseGolfClub(string itemId)
    {
        var main = _main;
        if (main == null || !TryGetGolfClubProperties(itemId, out var props)) return false;

        var ball = FindNearestGolfBallForClub();
        if (ball == null)
        {
            // Vanilla AI_150_GolfClubHelper: with no nearby ball, try placing one near a Golf Tee
            // using any golf ball found in the inventory.
            var tee = FindNearestPlacedFurniture("GolfTee", GlobalPosition, 4f);
            string? preferredBall = FindPreferredGolfBallItemId();
            if (tee != null && preferredBall != null)
            {
                var placed = SpawnGolfBall(preferredBall, tee.GlobalPosition + Vector3.Up * 0.18f, Vector3.Zero);
                placed.PlaceOnTee();
                ball = placed;
            }
        }

        if (ball != null)
        {
            Vector3 forward = _camera3D != null
                ? -_camera3D.GlobalBasis.Z.Normalized()
                : -GlobalBasis.Z.Normalized();
            Vector3 dir = new(forward.X, 0f, forward.Z);
            if (dir.LengthSquared() < 0.0001f)
            {
                Vector3 facing = -GlobalBasis.Z;
                dir = new(facing.X, 0f, facing.Z);
            }
            if (dir.LengthSquared() < 0.0001f) dir = Vector3.Forward;
            dir = dir.Normalized();
            float strength = GolfHorizontalShotStrengthPxPerTick(props);
            ball.ApplyClubHit(dir * (strength * GolfBallProjectile.VelocityScale));
            // Vanilla AI_150: SoundID.Item1 at player, then SoundID.Item126 at the struck ball.
            SoundManager.PlayLegacyNamedCue("Item_1");
            SoundManager.PlayLegacyNamedCue("Item_126");
        }
        else
        {
            SoundManager.PlayLegacyNamedCue("Item_1");
        }
        _useCooldown = Mathf.Max(_useCooldown, 12f / 60f);
        return true;
    }

    private GolfBallProjectile SpawnGolfBall(string itemId, Vector3 position, Vector3 velocity)
    {
        var ball = new GolfBallProjectile
        {
            OwnerPlayer = this,
            OwnerNameSnapshot = PlayerName,
            ItemId = itemId,
            ProjectileNameKey = GolfBallProjectileNameKey(itemId),
            Velocity = velocity,
        };
        _main!.AddChild(ball);
        ball.GlobalPosition = position;
        return ball;
    }

    private GolfBallProjectile? FindNearestGolfBallForClub()
    {
        GolfBallProjectile? best = null;
        float bestDistance = float.MaxValue;
        foreach (Node node in GetTree().GetNodesInGroup("golf_ball_projectile"))
        {
            if (node is not GolfBallProjectile ball || !GodotObject.IsInstanceValid(ball) ||
                ball.IsQueuedForDeletion() || ball.Sunk || ball.OwnerPlayer != this)
                continue;
            Vector3 delta = ball.GlobalPosition - GlobalPosition;
            if (new Vector2(delta.X, delta.Z).Length() > 2.5f || Mathf.Abs(delta.Y) > 2.0f)
                continue;
            float d = delta.LengthSquared();
            if (d >= bestDistance) continue;
            bestDistance = d;
            best = ball;
        }
        return best;
    }

    private string? FindPreferredGolfBallItemId()
    {
        // Vanilla GetPreferredGolfBallToUse: selected item first, then inventory slots.
        var selected = Inventory.SelectedItem;
        if (selected != null && !selected.IsEmpty && selected.ItemId != null &&
            IsVanillaGolfBallItem(selected.ItemId))
            return selected.ItemId;
        foreach (var slot in Inventory.Main)
        {
            if (!slot.IsEmpty && slot.ItemId != null && IsVanillaGolfBallItem(slot.ItemId))
                return slot.ItemId;
        }
        return null;
    }

    private PlacedHouseItem? FindNearestPlacedFurniture(string furnitureId, Vector3 from, float maxDistance)
    {
        PlacedHouseItem? best = null;
        float bestDistance = maxDistance * maxDistance;
        foreach (Node node in GetTree().GetNodesInGroup("placed_furniture"))
        {
            if (node is not PlacedHouseItem item || !GodotObject.IsInstanceValid(item) ||
                item.IsQueuedForDeletion() || item.FurnitureId != furnitureId)
                continue;
            float d = item.GlobalPosition.DistanceSquaredTo(from);
            if (d > bestDistance) continue;
            bestDistance = d;
            best = item;
        }
        return best;
    }

    private bool TryUseVanillaPermanentUpgrade(
        string itemId, bool alreadyUsed, Action markUsed, string chatKey)
    {
        // Vanilla: once used the item stays in the inventory, is not consumed, and prints nothing.
        if (alreadyUsed) return true;
        markUsed();
        VanillaChat.SayWorld(_main, chatKey);
        if (itemId == "PeddlersSatchel")
            entities.npcs.TownNpcSystem.ResetTravellingMerchantStockCache(_main);
        CompleteVanillaUnlockItemUse(itemId);
        return true;
    }

    private bool TryUseVanillaPetLicense(string itemId, string petTypeId, string licenseChatKey)
    {
        if (_main == null) return false;
        bool bought = _main.IsPetLicensePurchased(petTypeId);
        bool petExists = _main.FindTownPet(petTypeId) != null;
        // Vanilla LicenseOrExchangePet requires ItemTimeIsZero && (!petBoughtFlag || AnyNPCs(npcType)).
        if (bought && !petExists) return true;
        if (!bought)
        {
            _main.MarkPetLicensePurchased(petTypeId);
            VanillaChat.SayWorld(_main, licenseChatKey);
        }
        else if (_main.TryRerollVanillaPetVariation(petTypeId))
        {
            VanillaChat.SayWorld(_main, "Main.Misc.PetExchangeSuccess");
        }
        else
        {
            VanillaChat.SayWorld(_main, "Main.Misc.PetExchangeFail");
        }
        CompleteVanillaUnlockItemUse(itemId);
        return true;
    }

    private void CompleteVanillaUnlockItemUse(string itemId)
    {
        PlayItemUseOrSound(itemId, "Item_92", -4f, 0.06f);
        _useCooldown = Mathf.Max(_useCooldown, 45f / 60f);
        Inventory.RemoveItem(Inventory.SelectedIndex, 1);
    }

    /// <summary>Test hook: clear the 45-tick item use cooldown between item-use probes.</summary>
    public void ResetItemUseCooldownForTest() => _useCooldown = 0f;
}
