using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;
using Terraria3D.entities.bosses;
using Terraria3D.ui;
using Terraria3D.world;

namespace Terraria3D.items;

/// <summary>
/// Terraria Fishing System: casts a 3D bobber into a Water/Honey/Lava pool,
/// detects bites, and reels in fish &amp; crates into the player's inventory.
/// </summary>
public partial class FishingSystem : Node3D
{
    public bool IsLineCast { get; private set; }
    public bool HasBite { get; private set; }
    public FluidType ActiveFluid { get; private set; } = FluidType.None;
    public int TotalCatches { get; private set; }
    public int BloodMoonEnemiesSpawned { get; private set; }
    public int LastBloodMoonEnemyNpcId { get; private set; }
    /// <summary>Last computed FishingAttempt.FishingLevel (includes Fishing Potion +15 before weather multiplier).</summary>
    public int LastFishingLevel { get; private set; }
    /// <summary>Last effective fishing level after water quality and luck, used for junk/drop rolls.</summary>
    public int LastRollFishingLevel { get; private set; }
    /// <summary>Number of floating Chum Buckets counted in the bobber's pond on the last cast.</summary>
    public int LastChumsInWater { get; private set; }
    /// <summary>Last Projectile.TryBuildFishingContext fishery atmosphere factor (0.25..1).</summary>
    public float LastFishingAtmosphere { get; private set; } = 1f;
    /// <summary>Last waterNeededToFish after altitude atmosphere scaling of base 300.</summary>
    public int LastWaterNeededToFish { get; private set; } = FishingLoot.BaseWaterNeededToFish;
    public bool CratePotionActive { get; private set; }
    public string SonarText => _sonarLabel?.Text ?? string.Empty;
    public bool SonarTextVisible => _sonarLabel?.Visible == true;
    public string PendingRewardForTest => _pendingReward ?? string.Empty;
    public int PendingEnemyNpcForTest => _pendingEnemyNpcId;
    public bool BiteResolvedForTest => _biteResolved;
    /// <summary>True when ItemCheck_CheckFishingBobber_PullBobber snapped the line (Next(7) == 0 without fishing line).</summary>
    public bool LastReelSnapped { get; private set; }
    /// <summary>Vanilla TryBuildFishingContext sets GameUI.FishingWarning whenever bait is TruffleWorm.</summary>
    public bool LastTruffleWormWarning { get; private set; }
    /// <summary>TypeId of the boss spawned by Truffle Worm fishing on the last reel, if any.</summary>
    public string LastFishingBossSpawned { get; private set; } = string.Empty;
    public int TruffleWormBossesSpawned { get; private set; }
    public bool PendingTruffleWormBossForTest => _pendingTruffleWormBoss;

    /// <summary>Test hook: -1 rolls Next(100) for Projectile.FishingCheck bite success; 0..99 overrides it.</summary>
    public int BiteSuccessRollOverrideForTest { get; set; } = -1;
    /// <summary>Test hook: -1 random 1/6 roll (Blood Fishing Rod 1/3), 0 forces an enemy spawn, &gt;0 skips the enemy roll.</summary>
    public int EnemyChanceRollOverrideForTest { get; set; } = -1;
    /// <summary>Test hook: &gt;=0 forces the exact vanilla Blood Moon enemy NPC id.</summary>
    public int EnemyChoiceOverrideForTest { get; set; } = -1;
    public string BiomeOverrideForTest { get; set; } = string.Empty;
    public int HeightLevelOverrideForTest { get; set; } = -1;
    public int Water1000OverrideForTest { get; set; } = -1;
    public int WaterTilesCountOverrideForTest { get; set; } = -1;
    public int DownedBoss3ForTest { get; set; } = -1;
    public int DidNotUseCombatBookForTest { get; set; } = -1;
    /// <summary>Test hook: -1 evaluates bobber X against WorldPlan ocean band; 0/1 overrides it.</summary>
    public int TruffleOceanEdgeOverrideForTest { get; set; } = -1;

    private readonly Queue<int> _rollQueue = new();
    private readonly Queue<float> _floatRollQueue = new();
    private MeshInstance3D _bobber = null!;
    private Label3D? _sonarLabel;
    private Player? _castPlayer;
    private string? _pendingReward;
    private int _pendingEnemyNpcId = -1;
    private bool _pendingTruffleWormBoss;
    private bool _biteResolved;
    private float _biteTimer;
    private Vector3 _bobberBasePos;

    public override void _Ready()
    {
        base._Ready();
        _bobber = new MeshInstance3D
        {
            Name = "FishingBobber",
            Visible = false,
            Mesh = new SphereMesh { Radius = 0.14f, Height = 0.28f },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.95f, 0.22f, 0.22f), Roughness = 0.25f },
        };
        AddChild(_bobber);
        _sonarLabel = new Label3D
        {
            Name = "FishingSonarText",
            Visible = false,
            Text = "",
            Font = TerrariaUiKit.GetFont(),
            FontSize = 40,
            OutlineSize = 8,
            PixelSize = 0.015f,
            Modulate = new Color(0.55f, 0.88f, 1f),
            OutlineModulate = Colors.Black,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
        };
        AddChild(_sonarLabel);
    }

    public bool CastOrReel(Player player, Camera3D camera, FluidSystem? fluids)
    {
        if (IsLineCast)
            return ReelIn(player);

        Vector3 forward = -camera.GlobalBasis.Z.Normalized();
        Vector3 castPos = player.GlobalPosition + forward * 5.0f;
        FluidType fluid = fluids?.GetFluidAt(castPos) ?? FluidType.None;

        // Also check slightly below forward aim for surface ponds
        if (fluid == FluidType.None && fluids != null)
        {
            for (float d = 2f; d <= 10f; d += 1.5f)
            {
                Vector3 probe = player.GlobalPosition + forward * d + Vector3.Down * 0.8f;
                var f = fluids.GetFluidAt(probe);
                if (f != FluidType.None)
                {
                    castPos = probe;
                    fluid = f;
                    break;
                }
            }
        }

        if (fluid == FluidType.None)
            return false;

        IsLineCast = true;
        HasBite = false;
        ActiveFluid = fluid;
        _castPlayer = player;
        _pendingReward = null;
        _pendingEnemyNpcId = -1;
        _pendingTruffleWormBoss = false;
        _biteResolved = false;
        LastTruffleWormWarning = false;
        HideSonar();
        _bobberBasePos = castPos;
        _bobber.GlobalPosition = castPos;
        _bobber.Visible = true;
        _biteTimer = 1.8f;
        SoundManager.PlaySplash();
        return true;
    }

    public void ForceBite()
    {
        if (!IsLineCast) return;
        HasBite = false;
        _biteTimer = 0f;
        if (_castPlayer == null || !GodotObject.IsInstanceValid(_castPlayer))
        {
            HasBite = true;
            SoundManager.PlaySplash();
            return;
        }
        if (PrepareCatchOnBite(_castPlayer))
        {
            HasBite = true;
            SoundManager.PlaySplash();
        }
        else
        {
            _biteTimer = 1.8f;
        }
    }

    /// <summary>Test helper: force a bite with an explicit player so the catch is rolled at bite time.</summary>
    public void ForceBiteForTest(Player player)
    {
        if (!IsLineCast) return;
        HasBite = false;
        _biteTimer = 0f;
        if (player == null)
        {
            HasBite = true;
            SoundManager.PlaySplash();
            return;
        }
        if (PrepareCatchOnBite(player))
        {
            HasBite = true;
            SoundManager.PlaySplash();
        }
        else
        {
            _biteTimer = 1.8f;
        }
    }

    /// <summary>
    /// Vanilla Projectile.FishingCheck at bite time: build context, roll Next(100) bite
    /// success against (fishingLevel + 75) / 2, then roll Blood Moon enemy spawns before the
    /// item drop rules. Returns true only when a catch, enemy or TruffleWorm boss result was
    /// produced; otherwise no bite occurs (no HasBite, no bait consumption on empty reel).
    /// Sonar (buff 122) displays the localized item or enemy name.
    /// </summary>
    private bool PrepareCatchOnBite(Player player)
    {
        if (_biteResolved) return true;
        var main = GetTree()?.CurrentScene as Main;
        string? reward = SelectReward(player, main, vanillaBiteChecks: true,
            out int enemyNpcId, out bool truffleWormBoss);
        bool biteOccurred = reward != null || enemyNpcId >= 0 || truffleWormBoss;
        if (!biteOccurred)
        {
            _pendingReward = null;
            _pendingEnemyNpcId = -1;
            _pendingTruffleWormBoss = false;
            HideSonar();
            return false;
        }
        _pendingReward = reward;
        _pendingEnemyNpcId = enemyNpcId;
        _pendingTruffleWormBoss = truffleWormBoss;
        _biteResolved = true;
        if (player.HasBuff("Sonar"))
        {
            if (truffleWormBoss)
                HideSonar();
            else if (enemyNpcId >= 0)
                ShowSonarLocalized(BloodMoonEnemySonarName(enemyNpcId));
            else if (reward != null)
                ShowSonarText(reward);
            else
                HideSonar();
        }
        return true;
    }

    private void ShowSonarText(string itemId)
    {
        string key = $"Items.ItemName.{itemId}";
        string localized = TranslationServer.Translate(key).ToString();
        if (string.IsNullOrEmpty(localized) || localized == key)
            localized = itemId;
        ShowSonarLocalized(localized);
    }

    private void ShowSonarLocalized(string localized)
    {
        if (_sonarLabel == null) return;
        _sonarLabel.Text = localized;
        _sonarLabel.Visible = true;
        _sonarLabel.GlobalPosition = _bobberBasePos + Vector3.Up * 0.95f;
    }

    private static string BloodMoonEnemyNameKey(int npcId) => npcId switch
    {
        586 => "ZombieMerman",
        587 => "EyeballFlyingFish",
        619 => "BloodSquid",
        620 => "GoblinShark",
        621 => "BloodEelHead",
        618 => "BloodNautilus",
        _ => string.Empty,
    };

    private static string BloodMoonEnemySonarName(int npcId)
    {
        string typeId = BloodMoonEnemyNameKey(npcId);
        if (!string.IsNullOrEmpty(typeId))
        {
            string key = $"NPCs.NPCName.{typeId}";
            string localized = TranslationServer.Translate(key).ToString();
            if (!string.IsNullOrEmpty(localized) && localized != key)
                return localized;
        }
        return $"NPC {npcId}";
    }

    private void HideSonar()
    {
        if (_sonarLabel != null) _sonarLabel.Visible = false;
    }

    /// <summary>Vanilla FishingCheck_RollEnemySpawns maxValue: Blood Fishing Rod 4325 rolls 1/3, other poles 1/6.</summary>
    public static int BloodMoonEnemyChanceMax(string? poleId) => poleId == "BloodFishingRod" ? 3 : 6;

    /// <summary>
    /// Vanilla Projectile.FishingCheck_RollEnemySpawns adaptation: only Water during a
    /// nighttime Blood Moon can surface fishing enemies.
    /// </summary>
    public static int SelectBloodMoonEnemy(bool hardMode, int poolIndex, int dreadnautilusRoll)
    {
        if (!hardMode)
            return (Math.Abs(poolIndex) & 1) == 0 ? 586 : 587;
        int[] pool = [620, 621, 586, 587];
        int index = Math.Abs(poolIndex) % pool.Length;
        return Math.Abs(dreadnautilusRoll) % 10 == 0 ? 618 : pool[index];
    }

    private int RollBloodMoonFishingEnemy(Main? main, string? poleId, bool inLava, bool inHoney,
        bool bloodMoon, bool night)
    {
        if (inLava || inHoney || !bloodMoon || !night) return -1;
        int maxValue = BloodMoonEnemyChanceMax(poleId);
        int roll = EnemyChanceRollOverrideForTest >= 0
            ? EnemyChanceRollOverrideForTest
            : NextInt(maxValue);
        if (roll != 0) return -1;
        if (EnemyChoiceOverrideForTest >= 0) return EnemyChoiceOverrideForTest;
        bool hardMode = main?.IsHardmode == true;
        if (hardMode)
        {
            int poolIndex = NextInt(4);
            int dreadRoll = NextInt(10);
            return SelectBloodMoonEnemy(true, poolIndex, dreadRoll);
        }
        return SelectBloodMoonEnemy(false, NextInt(2), 0);
    }

    private bool TrySpawnBloodMoonEnemy(Main? main, int npcId)
    {
        if (main == null || !BloodMoonFishingEnemy.Info.ContainsKey(npcId)) return false;
        var enemy = BloodMoonFishingEnemy.Spawn(main, npcId, _bobberBasePos + Vector3.Up * 0.35f);
        if (enemy == null) return false;
        LastBloodMoonEnemyNpcId = npcId;
        BloodMoonEnemiesSpawned++;
        SoundManager.PlaySplash();
        GD.Print($"[Fishing] Blood Moon enemy {npcId} surfaced!");
        return true;
    }

    public bool ReelIn(Player player)
    {
        if (!IsLineCast) return false;
        LastReelSnapped = false;
        LastFishingBossSpawned = string.Empty;
        IsLineCast = false;
        _bobber.Visible = false;
        _castPlayer = null;
        HideSonar();
        string? pendingReward = _pendingReward;
        int pendingEnemy = _pendingEnemyNpcId;
        bool pendingTruffleWormBoss = _pendingTruffleWormBoss;
        bool biteResolved = _biteResolved;
        _pendingReward = null;
        _pendingEnemyNpcId = -1;
        _pendingTruffleWormBoss = false;
        _biteResolved = false;

        if (!HasBite) return false;
        HasBite = false;
        TotalCatches++;

        var main = GetTree()?.CurrentScene as Main;
        if (biteResolved)
        {
            if (pendingTruffleWormBoss)
            {
                // Vanilla ItemCheck_CheckFishingBobber_ConsumeBait/PullBobber:
                // TruffleWorm forces consumption and spawns Duke Fishron with no fish reward.
                ConsumeBaitOnReel(player);
                TrySpawnDukeFishron(main);
                return true;
            }
            if (pendingEnemy >= 0)
            {
                ConsumeBaitOnReel(player);
                TrySpawnBloodMoonEnemy(main, pendingEnemy);
                return true;
            }
            if (pendingReward == null)
            {
                // Vanilla Projectile.FishingCheck bite-success roll failed: no enemy or item.
                ConsumeBaitOnReel(player);
                return true;
            }
            ConsumeBaitOnReel(player);
            if (RollPullBobberLineSnap(player))
                return true;
            ConsumeChumUses(main);
            player.Inventory.AddItem(pendingReward, 1);
            SoundManager.PlayGrab();
            GD.Print($"[Fishing] Caught {pendingReward}!");
            return true;
        }

        // Legacy direct-arm test path (ArmCastForTest / ForceBite without player) keeps
        // the previous reel-time enemy/catch roll for backwards-compatible helpers.
        if (pendingReward == null && main != null &&
            main.WorldEvents?.IsBloodMoon == true && ActiveFluid == FluidType.Water)
        {
            int roll = EnemyChanceRollOverrideForTest >= 0
                ? EnemyChanceRollOverrideForTest
                : GD.RandRange(0, 5);
            if (roll == 0)
            {
                int npcId = EnemyChoiceOverrideForTest >= 0
                    ? EnemyChoiceOverrideForTest
                    : SelectBloodMoonEnemy(main.IsHardmode,
                        GD.RandRange(0, main.IsHardmode ? 3 : 1), GD.RandRange(0, 9));
                if (TrySpawnBloodMoonEnemy(main, npcId))
                {
                    ConsumeBaitOnReel(player);
                    return true;
                }
            }
        }

        bool legacyTruffleWormBoss = false;
        string? selectedReward = pendingReward;
        if (selectedReward == null)
            selectedReward = SelectReward(player, main, vanillaBiteChecks: false,
                out _, out legacyTruffleWormBoss);
        if (legacyTruffleWormBoss)
        {
            ConsumeBaitOnReel(player);
            TrySpawnDukeFishron(main);
            return true;
        }
        string reward = selectedReward ?? "Bass";
        ConsumeBaitOnReel(player);
        if (RollPullBobberLineSnap(player))
            return true;
        ConsumeChumUses(main);
        player.Inventory.AddItem(reward, 1);
        SoundManager.PlayGrab();
        GD.Print($"[Fishing] Caught {reward}!");
        return true;
    }

    private bool TrySpawnDukeFishron(Main? main)
    {
        var boss = main?.SpawnManager?.SpawnBossNearPlayer("DukeFishron");
        if (boss == null) return false;
        LastFishingBossSpawned = "DukeFishron";
        TruffleWormBossesSpawned++;
        SoundManager.PlaySplash();
        GD.Print("[Fishing] Truffle Worm summoned Duke Fishron!");
        return true;
    }

    private bool HasActiveDukeFishron()
    {
        var tree = GetTree();
        if (tree == null) return false;
        foreach (Node node in tree.GetNodesInGroup("boss"))
        {
            if (node is Boss boss && GodotObject.IsInstanceValid(boss) && !boss.IsQueuedForDeletion() &&
                !boss.IsDead && boss.TypeId == "DukeFishron")
                return true;
        }
        return false;
    }

    private bool IsTruffleWormOceanEdge(Main? main)
    {
        if (main?.Terrain == null) return false;
        float voxelX = main.Terrain.ToLocal(_bobberBasePos).X;
        return WorldPlan.IsInOceanBandVoxelX(voxelX);
    }

    /// <summary>
    /// Vanilla Player.ItemCheck_CheckFishingBobber_PullBobber: Next(7) is rolled before
    /// checking accFishingLine; a 0 without HighTestFishingLine/AnglerTackleBag/LavaproofTackleBag
    /// snaps the line (bait already consumed, no catch awarded).
    /// </summary>
    private bool RollPullBobberLineSnap(Player player)
    {
        int snapRoll = NextInt(7);
        if (snapRoll != 0 || HasEquippedFishingLine(player)) return false;
        LastReelSnapped = true;
        GD.Print("[Fishing] Line snapped!");
        return true;
    }

    private static bool HasEquippedFishingLine(Player player) =>
        HasAnyEquippedAccessory(player, "HighTestFishingLine", "AnglerTackleBag", "LavaproofTackleBag");

    private static bool HasEquippedTackleBox(Player player) =>
        HasAnyEquippedAccessory(player, "TackleBox", "AnglerTackleBag", "LavaproofTackleBag");

    private static bool HasAnyEquippedAccessory(Player player, string first, string second, string third)
    {
        foreach (var stack in player.Equipment.EnumerateActiveAccessories())
        {
            if (stack.IsEmpty) continue;
            if (stack.ItemId == first || stack.ItemId == second || stack.ItemId == third)
                return true;
        }
        return false;
    }

    /// <summary>Vanilla Player.UpdateEquips: AnglerEarring, AnglerTackleBag and LavaproofTackleBag each grant +10 fishing skill.</summary>
    private static int FishingAccessorySkill(Player player)
    {
        int skill = 0;
        foreach (var stack in player.Equipment.EnumerateActiveAccessories())
        {
            if (stack.IsEmpty) continue;
            if (stack.ItemId is "AnglerEarring" or "AnglerTackleBag" or "LavaproofTackleBag")
                skill += 10;
        }
        return skill;
    }

    private static ItemStack? FindBait(Player player, out int baitPower)
    {
        baitPower = 0;
        foreach (var stack in player.Inventory.Ammo)
        {
            if (stack.IsEmpty) continue;
            int candidate = FishingLoot.GetBaitPower(stack.ItemId);
            if (candidate <= 0) continue;
            baitPower = candidate;
            return stack;
        }
        foreach (var stack in player.Inventory.Main)
        {
            if (stack.IsEmpty) continue;
            int candidate = FishingLoot.GetBaitPower(stack.ItemId);
            if (candidate <= 0) continue;
            baitPower = candidate;
            return stack;
        }
        return null;
    }

    /// <summary>
    /// Vanilla Player.ItemCheck_CheckFishingBobber_ConsumeBait happens when reeling after the
    /// bite-time catch roll: NextFloat() * (1 + baitPower / 6) &lt; 1 consumes one bait.
    /// </summary>
    private void ConsumeBaitOnReel(Player player)
    {
        if (FishingLoot.GetBestPolePower(player.Inventory, out _) <= 0) return;
        ItemStack? bait = FindBait(player, out int baitPower);
        if (bait == null) return;
        float roll = NextFloat();
        bool consumed = FishingLoot.RollBaitConsumption(baitPower, roll, HasEquippedTackleBox(player));
        // Vanilla ItemCheck_CheckFishingBobber_ConsumeBait: GoldWorm (2895) overrides the
        // normal roll with Main.rand.Next(20) == 0 after NextFloat has already been drawn.
        if (bait.ItemId == "TruffleWorm")
            consumed = true;
        else if (bait.ItemId == "GoldWorm")
            consumed = NextInt(20) == 0;
        if (!consumed) return;
        // Vanilla ItemCheck_CheckFishingBobber_ConsumeBait: consuming LadyBug (4361) /
        // GoldLadyBug (4362) calls NPC.LadyBugKilled -> ladyBugRainBoost += 1800 (cap 18000)
        // and full bad luck at the player center.
        if (bait.ItemId is "LadyBug" or "GoldLadyBug")
            player.MainScene?.WorldEvents?.NotifyLadyBugKilled(
                player.GlobalPosition + Vector3.Up * 0.6f, bait.ItemId == "GoldLadyBug");
        bait.Amount--;
        if (bait.Amount <= 0)
        {
            bait.ItemId = null;
            bait.Amount = 0;
            bait.PrefixId = 0;
        }
    }

    private string? SelectReward(Player player, Main? main, bool vanillaBiteChecks,
        out int enemyNpcId, out bool truffleWormBoss)
    {
        enemyNpcId = -1;
        truffleWormBoss = false;
        LastTruffleWormWarning = false;
        LastFishingLevel = 0;
        LastRollFishingLevel = 0;
        LastChumsInWater = 0;
        LastFishingAtmosphere = 1f;
        LastWaterNeededToFish = FishingLoot.BaseWaterNeededToFish;
        CratePotionActive = false;
        // Preserve the legacy catch table when the inventory holds no fishing pole:
        // existing tests arm a bobber directly without granting a pole.
        int polePower = FishingLoot.GetBestPolePower(player.Inventory, out string? poleId);
        if (polePower <= 0)
        {
            return NextFloat() switch
            {
                < 0.25f => "GoldenCrate",
                < 0.60f => "WoodenCrate",
                _ => "Bass",
            };
        }

        ItemStack? bait = FindBait(player, out int baitPower);
        int waterTilesCount = WaterTilesCountOverrideForTest >= 0
            ? WaterTilesCountOverrideForTest
            : EstimateWaterTiles(main, _bobberBasePos);
        if (bait?.ItemId == "TruffleWorm")
        {
            // Vanilla Projectile.TryBuildFishingContext bait 2673 branch: always
            // displays GameUI.FishingWarning and returns FinalFishingLevel 0; a bite
            // is only armed at ocean outer 380 tiles with >1000 water tiles and no
            // active Duke Fishron (NPC 370).
            LastTruffleWormWarning = true;
            bool oceanEdge = TruffleOceanEdgeOverrideForTest >= 0
                ? TruffleOceanEdgeOverrideForTest == 1
                : IsTruffleWormOceanEdge(main);
            if (oceanEdge && waterTilesCount > 1000 && !HasActiveDukeFishron())
                truffleWormBoss = true;
            return null;
        }

        bool raining = main?.WorldEvents?.IsRaining == true;
        bool bloodMoon = main?.WorldEvents?.IsBloodMoon == true;
        double minutes = main?.DayCycleNode?.Minutes ?? 600.0;
        bool wet = main?.FluidSystem?.GetFluidAt(player.GlobalPosition) is { } bodyFluid &&
            bodyFluid != FluidType.None;
        int buffFishingSkill = player.Buffs.GetCombinedEffects().FishingPowerBonus +
            FishingAccessorySkill(player) +
            (player.Buffs.HasBuff("Tipsy") ? 5 : 0) +
            (player.CanFloatInWater && wet ? 5 : 0) +
            (player.IsSittingOnSeat ? 5 : 0) +
            player.PermanentFishingPowerBonus;
        bool cratePotion = player.HasBuff("Crate");
        int moonPhase = main?.DayCycleNode?.MoonPhase ?? 2;
        bool cloudBackground = main?.WorldEvents?.CloudBackgroundActive == true;
        int fishingLevel = FishingLoot.ComputeFishingLevel(polePower, baitPower, raining, minutes, bloodMoon, buffFishingSkill, moonPhase, cloudBackground);
        LastFishingLevel = fishingLevel;
        CratePotionActive = cratePotion;
        LastChumsInWater = CountChumsInWater(main);
        fishingLevel = FishingLoot.ApplyChum(fishingLevel, LastChumsInWater);
        bool inWater = ActiveFluid == FluidType.Water;
        bool inLava = ActiveFluid == FluidType.Lava;
        bool inHoney = ActiveFluid == FluidType.Honey;
        // Projectile.TryBuildFishingContext: Not the Bees rolls 1/2 to clear
        // inHoney before GetFishingConditions (applies in Remix too).
        if (WorldPlan.NotTheBeesWorld && NextInt(2) == 0)
            inHoney = false;
        float atmosphere = GetFishingAtmosphere(main, _bobberBasePos);
        LastFishingAtmosphere = atmosphere;
        int waterNeededToFish = FishingLoot.WaterNeededToFishFromAtmosphere(atmosphere);
        LastWaterNeededToFish = waterNeededToFish;
        fishingLevel = FishingLoot.ApplyWaterQuality(fishingLevel, waterTilesCount, waterNeededToFish);
        fishingLevel = FishingLoot.ApplyLuck(fishingLevel, player.Luck, NextFloat);
        LastRollFishingLevel = fishingLevel;
        bool junk = FishingLoot.RollJunk(fishingLevel, waterTilesCount, waterNeededToFish, NextInt);
        var levels = FishingLoot.RollDropLevels(fishingLevel, cratePotion, NextInt);
        bool hardMode = main?.IsHardmode == true;
        bool canFishInLava = FishingLoot.CanFishInLava(poleId,
            player.Equipment.HasAccessory("LavaproofTackleBag"));
        string biome = string.IsNullOrEmpty(BiomeOverrideForTest) ? player.GetPlayerBiome() : BiomeOverrideForTest;
        HashSet<string> zones = string.IsNullOrEmpty(BiomeOverrideForTest)
            ? player.GetActiveBiomes()
            : new HashSet<string> { biome };
        // Projectile.PrepareFishingContext: Remix height 0 clears Corruption/Crimson,
        // otherwise overlapping Corruption/Crimson picks one at random; overlapping
        // Snow/Jungle clears the rolled Snow flag 50% of the time.
        int heightLevel = HeightLevelOverrideForTest >= 0 ? HeightLevelOverrideForTest : GetFishingHeightLevel(main, player.GlobalPosition);
        bool rolledCorruption = zones.Contains("Corruption");
        bool rolledCrimson = zones.Contains("Crimson");
        bool rolledSnow = zones.Contains("Snow");
        bool rolledJungle = zones.Contains("Jungle");
        // Projectile.PrepareFishingContext: Not the Bees clears rolled Jungle 1/2
        // before Remix/evil rolls, except in Remix worlds.
        if (WorldPlan.NotTheBeesWorld && !WorldPlan.RemixTerrainActive && NextInt(2) == 0)
            rolledJungle = false;
        if (WorldPlan.RemixTerrainActive && heightLevel == 0)
        {
            rolledCorruption = false;
            rolledCrimson = false;
        }
        else if (rolledCorruption && rolledCrimson)
        {
            if (NextInt(2) == 0) rolledCrimson = false;
            else rolledCorruption = false;
        }
        if (rolledSnow && rolledJungle && NextInt(2) == 0) rolledSnow = false;
        bool water1000 = Water1000OverrideForTest >= 0 ? Water1000OverrideForTest == 1 : waterTilesCount > 1000;
        bool downedBoss3 = DownedBoss3ForTest >= 0 ? DownedBoss3ForTest == 1 : main?.IsBossDefeated("Skeletron") == true;
        bool didNotUseCombatBook = DidNotUseCombatBookForTest >= 0 ? DidNotUseCombatBookForTest == 1 : true;
        bool rolledDesert = zones.Contains("Desert") && !(zones.Contains("Dungeon") && downedBoss3);
        bool underRockLayer = IsUnderRockLayer(main, player.GlobalPosition);
        bool rolledRemixOcean = WorldPlan.RemixTerrainActive && heightLevel == 1 &&
            underRockLayer && NextInt(3) == 0;
        bool rolledInfectedDesert = rolledDesert && NextInt(2) == 0;
        string questFish = AnglerQuestSystem.CanCatchQuestFish(main, player) ?? string.Empty;
        var context = BuildCatchContext(hardMode, inWater, inLava, inHoney, canFishInLava,
            levels, bloodMoon, didNotUseCombatBook, downedBoss3, water1000, zones,
            rolledCorruption, rolledCrimson, rolledSnow, rolledJungle, heightLevel, questFish, junk,
            rolledInfectedDesert, rolledRemixOcean, underRockLayer);
        if (vanillaBiteChecks)
        {
            // Projectile.FishingCheck: (fisher.fishingLevel + 75) / 2 vs Main.rand.Next(100).
            int biteSuccessRoll = BiteSuccessRollOverrideForTest >= 0
                ? BiteSuccessRollOverrideForTest
                : NextInt(100);
            if (biteSuccessRoll > (LastRollFishingLevel + 75) / 2)
                return null;
            // FishingCheck_RollEnemySpawns happens before item drops; an enemy replaces the fish.
            bool night = main?.DayCycleNode?.IsNight ?? (minutes < 270.0 || minutes >= 1170.0);
            enemyNpcId = RollBloodMoonFishingEnemy(main, poleId, inLava, inHoney, bloodMoon, night);
            if (enemyNpcId >= 0)
                return null;
        }
        return FishingLoot.SelectCatch(context, NextInt) ?? "Bass";
    }

    private static HashSet<string> SingleZone(string biome) => new() { biome };

    private static FishingCatchContext BuildCatchContext(
        bool hardMode, bool inWater, bool inLava, bool inHoney, bool canFishInLava,
        FishingDropLevels levels, bool bloodMoon, bool didNotUseCombatBook, bool downedBoss3,
        bool water1000, IReadOnlySet<string> zones,
        bool rolledCorruption, bool rolledCrimson, bool rolledSnow, bool rolledJungle,
        int heightLevel, string questFish = "", bool junk = false,
        bool rolledInfectedDesert = false, bool rolledRemixOcean = false,
        bool underRockLayer = false)
    {
        bool zoneSnow = zones.Contains("Snow");
        bool zoneDesert = zones.Contains("Desert");
        bool zoneHallow = zones.Contains("Hallow");
        bool zoneDungeon = zones.Contains("Dungeon");
        bool beach = zones.Contains("Ocean");
        bool glowingMushrooms = zones.Contains("Glowshroom");
        if (WorldPlan.RemixTerrainActive && heightLevel == 0)
        {
            rolledCorruption = false;
            rolledCrimson = false;
        }
        bool dungeon = zoneDungeon && downedBoss3;
        bool rolledDesert = zoneDesert && !dungeon;
        // Ocean = RolledRemixOcean || IsOriginalOcean (ZoneBeach + heightLevel <= 1 + >1000 water).
        bool ocean = FishingLoot.IsOceanContext(beach, heightLevel, water1000, rolledRemixOcean);
        return new FishingCatchContext(
            HardMode: hardMode, InWater: inWater, InLava: inLava, InHoney: inHoney,
            CanFishInLava: canFishInLava, Crate: levels.Crate, Common: levels.Common,
            Uncommon: levels.Uncommon, Rare: levels.Rare, VeryRare: levels.VeryRare,
            Legendary: levels.Legendary, BloodMoon: bloodMoon,
            DidNotUseCombatBook: didNotUseCombatBook, DownedBoss3: downedBoss3,
            Water1000: water1000, RolledCorruption: rolledCorruption, RolledCrimson: rolledCrimson,
            RolledJungle: rolledJungle, RolledSnow: rolledSnow, RolledDesert: rolledDesert,
            ZoneHallow: zoneHallow, ZoneSnow: zoneSnow, ZoneDesert: zoneDesert, ZoneBeach: beach,
            Ocean: ocean, ZoneDungeon: zoneDungeon, GlowingMushrooms: glowingMushrooms,
            HeightLevel: heightLevel, QuestFish: string.IsNullOrEmpty(questFish) ? null : questFish,
            Junk: junk, Remix: WorldPlan.RemixTerrainActive,
            RolledInfectedDesert: rolledDesert && rolledInfectedDesert,
            UnderRockLayer: underRockLayer, RolledRemixOcean: rolledRemixOcean);
    }

    private int CountChumsInWater(Main? main)
    {
        if (main?.FluidSystem == null) return 0;
        int count = 0;
        foreach (Node node in GetTree().GetNodesInGroup(ChumBucketProjectile.GroupName))
        {
            if (node is not ChumBucketProjectile chum || !GodotObject.IsInstanceValid(chum) ||
                chum.IsQueuedForDeletion() || !chum.ActiveForFishing) continue;
            if (!SameWaterBody(main.FluidSystem, _bobberBasePos, chum.GlobalPosition)) continue;
            count++;
        }
        return count;
    }

    private static bool SameWaterBody(FluidSystem fluids, Vector3 bobber, Vector3 chum)
    {
        foreach (var volume in fluids.Volumes)
            if (volume.Type == FluidType.Water &&
                volume.Bounds.HasPoint(bobber) && volume.Bounds.HasPoint(chum))
                return true;
        // Simulated liquid cells / small streams: treat nearby floating chum as the same
        // compressed 3D pond (vanilla sums chum over every water tile in the bobber pond).
        return bobber.DistanceTo(chum) <= 16f;
    }

    private void ConsumeChumUses(Main? main)
    {
        if (main?.FluidSystem == null) return;
        foreach (Node node in GetTree().GetNodesInGroup(ChumBucketProjectile.GroupName))
        {
            if (node is not ChumBucketProjectile chum || !GodotObject.IsInstanceValid(chum) ||
                chum.IsQueuedForDeletion() || !chum.ActiveForFishing) continue;
            if (!SameWaterBody(main.FluidSystem, _bobberBasePos, chum.GlobalPosition)) continue;
            chum.ConsumeFishingUse();
        }
    }

    private static int EstimateWaterTiles(Main? main, Vector3 bobberPos)
    {
        if (main?.FluidSystem == null) return 0;
        int tiles = 0;
        foreach (var volume in main.FluidSystem.Volumes)
        {
            if (volume.Type != FluidType.Water || !volume.Bounds.HasPoint(bobberPos)) continue;
            int bx = Math.Max(1, (int)(volume.Bounds.Size.X / Constants.BlockSize));
            int by = Math.Max(1, (int)(volume.Bounds.Size.Y / Constants.BlockSize));
            int bz = Math.Max(1, (int)(volume.Bounds.Size.Z / Constants.BlockSize));
            tiles += bx * by * bz;
        }
        return tiles;
    }

    private int NextInt(int maxExclusive)
    {
        if (maxExclusive <= 1)
        {
            if (_rollQueue.Count > 0) _rollQueue.Dequeue();
            return 0;
        }
        if (_rollQueue.Count > 0)
            return Math.Clamp(_rollQueue.Dequeue(), 0, maxExclusive - 1);
        return GD.RandRange(0, maxExclusive - 1);
    }

    private float NextFloat()
    {
        if (_floatRollQueue.Count > 0)
            return Math.Clamp(_floatRollQueue.Dequeue(), 0f, 0.99999f);
        return GD.Randf();
    }

    /// <summary>
    /// Projectile.TryBuildFishingContext atmosphere factor mapped to 3D coordinates:
    /// bobber voxel Y relative to BiomeDetector.GetPlayableSurfaceHeight (relocated
    /// surface in Remix worlds) with the compressed project width 360 voxels.
    /// </summary>
    private static float GetFishingAtmosphere(Main? main, Vector3 bobberWorld)
    {
        if (main?.Terrain == null) return 1f;
        Vector3 local = main.Terrain.ToLocal(bobberWorld);
        float surface = BiomeDetector.GetPlayableSurfaceHeight(local.X, local.Z);
        return FishingLoot.ComputeFishingAtmosphere(local.Y, surface,
            WorldPlan.MacroHalfX * 2f, FishingLoot.ProjectWorldSurfaceVoxels);
    }

    public float FishingAtmosphereForTest(float bobberVoxelY, float surfaceVoxelY,
        float worldWidthVoxels, float worldSurfaceVoxels) =>
        FishingLoot.ComputeFishingAtmosphere(bobberVoxelY, surfaceVoxelY, worldWidthVoxels, worldSurfaceVoxels);

    public int WaterNeededToFishForTest(float atmo) =>
        FishingLoot.WaterNeededToFishFromAtmosphere(atmo);

    public int BloodMoonEnemyChanceMaxForTest(string poleId) => BloodMoonEnemyChanceMax(poleId);

    private static bool IsUnderRockLayer(Main? main, Vector3 worldPos)
    {
        if (main?.Terrain == null) return false;
        Vector3 local = main.Terrain.ToLocal(worldPos);
        int x = Mathf.FloorToInt(local.X);
        int z = Mathf.FloorToInt(local.Z);
        int depth = BiomeDetector.GetSurfaceHeight(local.X, local.Z) - Mathf.FloorToInt(local.Y);
        return depth >= WorldFeatures.GetRockLayerDepth(x, z);
    }

    private static int GetFishingHeightLevel(Main? main, Vector3 worldPos)
    {
        if (main?.Terrain == null) return 1;
        Vector3 local = main.Terrain.ToLocal(worldPos);
        if (WorldPlan.RemixTerrainActive)
        {
            int sx = Mathf.FloorToInt(local.X), sy = Mathf.FloorToInt(local.Y), sz = Mathf.FloorToInt(local.Z);
            if (local.Y >= BiomeDetector.GetSurfaceHeight(local.X, local.Z) + 180f) return 0;
            return BiomeDetector.GetDepthLayerAt(sx, sy, sz) switch
            {
                DepthLayer.Underworld => 4,
                DepthLayer.Cavern => 3,
                DepthLayer.Underground => 2,
                _ => 1,
            };
        }
        int surface = BiomeDetector.GetSurfaceHeight(local.X, local.Z);
        float delta = local.Y - surface;
        if (delta >= 180f) return 0; // high sky (vanilla heightLevel 0)
        if (delta <= -400f) return 4; // underworld
        if (delta <= -100f) return 3; // cavern
        if (delta <= -6f) return 2; // underground
        return 1; // surface
    }

    public void SetRollQueueForTest(int[]? rolls)
    {
        _rollQueue.Clear();
        if (rolls == null) return;
        foreach (int roll in rolls) _rollQueue.Enqueue(roll);
    }

    public void SetFloatRollQueueForTest(float[]? rolls)
    {
        _floatRollQueue.Clear();
        if (rolls == null) return;
        foreach (float roll in rolls) _floatRollQueue.Enqueue(roll);
    }

    /// <summary>
    /// Player.GetFishingConditions.FinalFishingLevel preview used by the
    /// Fisherman's Pocket Guide info display when no bobber is being watched.
    /// </summary>
    public bool IsTruffleWormBait(Player player) =>
        FindBait(player, out _)?.ItemId == "TruffleWorm";

    public int CurrentFishingLevel(Player player)
    {
        int polePower = FishingLoot.GetBestPolePower(player.Inventory, out _);
        int baitPower = 0;
        string? baitId = null;
        foreach (var stack in player.Inventory.Ammo)
        {
            if (stack.IsEmpty) continue;
            int candidate = FishingLoot.GetBaitPower(stack.ItemId);
            if (candidate > 0) { baitPower = candidate; baitId = stack.ItemId; break; }
        }
        if (baitPower <= 0)
        {
            foreach (var stack in player.Inventory.Main)
            {
                if (stack.IsEmpty) continue;
                int candidate = FishingLoot.GetBaitPower(stack.ItemId);
                if (candidate > 0) { baitPower = candidate; baitId = stack.ItemId; break; }
            }
        }
        if (baitId == "TruffleWorm") return 0;
        var main = player.MainScene;
        bool raining = main?.WorldEvents?.IsRaining == true;
        bool bloodMoon = main?.WorldEvents?.IsBloodMoon == true;
        double minutes = main?.DayCycleNode?.Minutes ?? 600.0;
        bool wet = main?.FluidSystem?.GetFluidAt(player.GlobalPosition) is { } bodyFluid &&
            bodyFluid != FluidType.None;
        int buffFishingSkill = player.Buffs.GetCombinedEffects().FishingPowerBonus +
            FishingAccessorySkill(player) +
            (player.Buffs.HasBuff("Tipsy") ? 5 : 0) +
            (player.CanFloatInWater && wet ? 5 : 0) +
            (player.IsSittingOnSeat ? 5 : 0) +
            player.PermanentFishingPowerBonus;
        int moonPhase = main?.DayCycleNode?.MoonPhase ?? 2;
        bool cloudBackground = main?.WorldEvents?.CloudBackgroundActive == true;
        return FishingLoot.ComputeFishingLevel(polePower, baitPower, raining, minutes, bloodMoon, buffFishingSkill, moonPhase, cloudBackground);
    }

    public int PolePowerForTest(string itemId) => FishingLoot.GetPolePower(itemId);
    public int BaitPowerForTest(string itemId) => FishingLoot.GetBaitPower(itemId);
    public int FishingLevelForTest(int polePower, int baitPower, bool raining, double minutes, bool bloodMoon) =>
        FishingLoot.ComputeFishingLevel(polePower, baitPower, raining, minutes, bloodMoon);

    public int FishingLevelWithMoonPhaseForTest(int polePower, int baitPower, bool raining, double minutes, bool bloodMoon, int moonPhase) =>
        FishingLoot.ComputeFishingLevel(polePower, baitPower, raining, minutes, bloodMoon, 0, moonPhase);

    public string SelectCrateForTest(
        bool hardMode, string biome, int heightLevel,
        bool crate, bool common, bool uncommon, bool rare, bool veryRare, bool legendary,
        int[]? rolls)
    {
        var queue = rolls != null ? new Queue<int>(rolls) : new Queue<int>();
        int Next(int max)
        {
            if (max <= 1)
            {
                if (queue.Count > 0) queue.Dequeue();
                return 0;
            }
            return queue.Count > 0 ? Math.Clamp(queue.Dequeue(), 0, max - 1) : max - 1;
        }
        var levels = new FishingDropLevels(common, uncommon, rare, veryRare, legendary, crate);
        return FishingLoot.SelectCrateItem(hardMode, biome, heightLevel, levels, Next) ?? string.Empty;
    }

    public string SelectCrateWithRemixOceanForTest(
        bool hardMode, bool remix, bool underRockLayer, int heightLevel,
        bool crate, bool common, bool uncommon, bool rare, bool veryRare, bool legendary,
        int[]? rolls)
    {
        var queue = rolls != null ? new Queue<int>(rolls) : new Queue<int>();
        int Next(int max)
        {
            if (max <= 1)
            {
                if (queue.Count > 0) queue.Dequeue();
                return 0;
            }
            return queue.Count > 0 ? Math.Clamp(queue.Dequeue(), 0, max - 1) : max - 1;
        }
        var levels = new FishingDropLevels(common, uncommon, rare, veryRare, legendary, crate);
        return FishingLoot.SelectCrateItem(hardMode, "Forest",
            heightLevel, levels, Next, remix, underRockLayer) ?? string.Empty;
    }

    public bool UnderRockLayerForTest(Vector3 worldPos) =>
        IsUnderRockLayer(GetTree()?.CurrentScene as Main, worldPos);

    public string SelectLavaCrateForTest(bool hardMode, bool canFishInLava, bool crate, int rollSix) =>
        FishingLoot.SelectLavaCrate(hardMode, canFishInLava, crate, rollSix) ?? string.Empty;

    public string SelectCatchForTest(
        bool hardMode, string biome, int heightLevel, int fluid, bool canFishInLava,
        bool crate, bool common, bool uncommon, bool rare, bool veryRare, bool legendary,
        bool bloodMoon, bool downedBoss3, bool water1000, bool didNotUseCombatBook,
        int[]? rolls)
    {
        var queue = rolls != null ? new Queue<int>(rolls) : new Queue<int>();
        int Next(int max)
        {
            if (max <= 1)
            {
                if (queue.Count > 0) queue.Dequeue();
                return 0;
            }
            return queue.Count > 0 ? Math.Clamp(queue.Dequeue(), 0, max - 1) : max - 1;
        }
        var levels = new FishingDropLevels(common, uncommon, rare, veryRare, legendary, crate);
        var zones = SingleZone(biome);
        var context = BuildCatchContext(
            hardMode, fluid == (int)FluidType.Water, fluid == (int)FluidType.Lava,
            fluid == (int)FluidType.Honey, canFishInLava, levels, bloodMoon,
            didNotUseCombatBook, downedBoss3, water1000, zones,
            zones.Contains("Corruption"), zones.Contains("Crimson"), zones.Contains("Snow"),
            zones.Contains("Jungle"), heightLevel);
        return FishingLoot.SelectCatch(context, Next) ?? string.Empty;
    }

    public string SelectCatchWithJunkForTest(
        bool hardMode, string biome, int heightLevel, int fluid, bool canFishInLava,
        bool crate, bool common, bool uncommon, bool rare, bool veryRare, bool legendary,
        bool bloodMoon, bool downedBoss3, bool water1000, bool didNotUseCombatBook,
        int[]? rolls, bool junk)
    {
        var queue = rolls != null ? new Queue<int>(rolls) : new Queue<int>();
        int Next(int max)
        {
            if (max <= 1)
            {
                if (queue.Count > 0) queue.Dequeue();
                return 0;
            }
            return queue.Count > 0 ? Math.Clamp(queue.Dequeue(), 0, max - 1) : max - 1;
        }
        var levels = new FishingDropLevels(common, uncommon, rare, veryRare, legendary, crate);
        var zones = SingleZone(biome);
        var context = BuildCatchContext(
            hardMode, fluid == (int)FluidType.Water, fluid == (int)FluidType.Lava,
            fluid == (int)FluidType.Honey, canFishInLava, levels, bloodMoon,
            didNotUseCombatBook, downedBoss3, water1000, zones,
            zones.Contains("Corruption"), zones.Contains("Crimson"), zones.Contains("Snow"),
            zones.Contains("Jungle"), heightLevel, string.Empty, junk);
        return FishingLoot.SelectCatch(context, Next) ?? string.Empty;
    }

    public string SelectCatchWithQuestForTest(
        bool hardMode, string biome, int heightLevel, int fluid, bool canFishInLava,
        bool crate, bool common, bool uncommon, bool rare, bool veryRare, bool legendary,
        bool bloodMoon, bool downedBoss3, bool water1000, bool didNotUseCombatBook,
        int[]? rolls, string questFish)
    {
        var queue = rolls != null ? new Queue<int>(rolls) : new Queue<int>();
        int Next(int max)
        {
            if (max <= 1)
            {
                if (queue.Count > 0) queue.Dequeue();
                return 0;
            }
            return queue.Count > 0 ? Math.Clamp(queue.Dequeue(), 0, max - 1) : max - 1;
        }
        var levels = new FishingDropLevels(common, uncommon, rare, veryRare, legendary, crate);
        var zones = SingleZone(biome);
        var context = BuildCatchContext(
            hardMode, fluid == (int)FluidType.Water, fluid == (int)FluidType.Lava,
            fluid == (int)FluidType.Honey, canFishInLava, levels, bloodMoon,
            didNotUseCombatBook, downedBoss3, water1000, zones,
            zones.Contains("Corruption"), zones.Contains("Crimson"), zones.Contains("Snow"),
            zones.Contains("Jungle"), heightLevel, questFish);
        return FishingLoot.SelectCatch(context, Next) ?? string.Empty;
    }

    public bool RollBaitConsumptionForTest(int baitPower, float roll) =>
        FishingLoot.RollBaitConsumption(baitPower, roll);

    public bool RollBaitConsumptionWithTackleBoxForTest(int baitPower, float roll, bool tackleBox) =>
        FishingLoot.RollBaitConsumption(baitPower, roll, tackleBox);

    public bool CanFishInLavaForTest(string? poleId, bool hasLavaFishingAccessory) =>
        FishingLoot.CanFishInLava(poleId, hasLavaFishingAccessory);

    /// <summary>Deterministic test/setup helpers: arm a ready bobber in Water (1), Lava (2) or Honey (3).</summary>
    public void ArmCastForTest(Vector3 bobberPosition)
    {
        ArmCastWithFluidForTest(bobberPosition, (int)FluidType.Water);
    }

    public void ArmCastWithFluidForTest(Vector3 bobberPosition, int fluidType)
    {
        _castPlayer = null;
        _pendingReward = null;
        _pendingEnemyNpcId = -1;
        _pendingTruffleWormBoss = false;
        _biteResolved = false;
        LastFishingBossSpawned = string.Empty;
        LastTruffleWormWarning = false;
        HideSonar();
        IsLineCast = true;
        HasBite = true;
        ActiveFluid = (FluidType)Mathf.Clamp(fluidType, 0, 3);
        _bobberBasePos = bobberPosition;
        _bobber.GlobalPosition = bobberPosition;
        _bobber.Visible = true;
        _biteTimer = 0f;
    }

    public override void _Process(double delta)
    {
        if (!IsLineCast) return;
        float dt = (float)delta;
        if (!HasBite)
        {
            _biteTimer -= dt;
            if (_biteTimer <= 0f)
            {
                if (_castPlayer != null && GodotObject.IsInstanceValid(_castPlayer) &&
                    PrepareCatchOnBite(_castPlayer))
                {
                    HasBite = true;
                    SoundManager.PlaySplash();
                }
                else
                {
                    _biteTimer = 1.8f;
                }
            }
        }
        float bob = HasBite ? -0.22f : Mathf.Sin((float)Time.GetTicksMsec() * 0.006f) * 0.06f;
        _bobber.GlobalPosition = _bobberBasePos + new Vector3(0f, bob, 0f);
        if (_sonarLabel != null && _sonarLabel.Visible)
            _sonarLabel.GlobalPosition = _bobberBasePos + new Vector3(0f, 0.95f + (HasBite ? -0.22f : 0f), 0f);
    }
}
