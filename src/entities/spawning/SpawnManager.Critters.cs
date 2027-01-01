using System.Collections.Generic;
using Godot;
using Terraria3D.entities.bosses;
using Terraria3D.entities.components;
using Terraria3D.items;
using Terraria3D.modding.hooks;

namespace Terraria3D.entities.spawning;

public partial class SpawnManager
{
    /// <summary>Test/showcase hook: caught item id for a critter type.</summary>
    public string CritterCatchItemForTest(string typeId) =>
        CritterCatalog.TryGetByType(typeId, out var info) ? info.ItemId : string.Empty;

    public bool CritterCatchableForTest(string typeId) =>
        CritterCatalog.TryGetByType(typeId, out var info) && info.Catchable;

    /// <summary>Test/showcase hook: spawn one ambient critter of a specific vanilla type.</summary>
    public AmbientCritter? SpawnAmbientCritterForTest(string typeId, Vector3 worldPosition) =>
        SpawnAmbientCritter(typeId, worldPosition);

    /// <summary>Test/showcase hook: spawn a Butterfly with an explicit style ai[2] 1..8.</summary>
    public AmbientCritter? SpawnButterflyWithStyleForTest(Vector3 worldPosition, int style) =>
        SpawnAmbientCritter("Butterfly", worldPosition, style);

    /// <summary>Test/showcase hook: run one natural critter pool roll immediately.</summary>
    public bool AttemptAmbientCritterSpawnForTest() => AttemptAmbientCritterSpawn();

    /// <summary>Test/showcase hook: force vanilla setFireFlyChance state for calm/windy gates.</summary>
    public void SetFireFlyChancesForTest(int stinkBugChance, int butterflyChance)
    {
        _stinkBugChance = Mathf.Max(1, stinkBugChance);
        _butterflyChance = Mathf.Max(1, butterflyChance);
        _fireFlyChancesInitialized = true;
        _lastFireFlyNight = Main?.IsNight == true;
    }

    /// <summary>Test show-and-tell: roll vanilla setFireFlyChance values immediately.</summary>
    public void RollFireFlyChancesForTest() => RollFireFlyChances();

    private void EnsureFireFlyChances()
    {
        bool night = Main?.IsNight == true;
        if (_fireFlyChancesInitialized && _lastFireFlyNight == night) return;
        RollFireFlyChances();
        _lastFireFlyNight = night;
        _fireFlyChancesInitialized = true;
        _fireFlyTransitionObserved = true;
    }

    private void EnsureFireFlyRng()
    {
        if (_fireFlyGenRand != null && _fireFlyMainRand != null) return;
        _fireFlyGenRand = new RandomNumberGenerator
        {
            Seed = (ulong)WorldPlan.HashSeed(WorldPlan.Seed, 0xF17E),
        };
        _fireFlyMainRand = new RandomNumberGenerator
        {
            Seed = (ulong)WorldPlan.HashSeed(WorldPlan.Seed, 0x5A17),
        };
    }

    private static int RangeInclusive(RandomNumberGenerator rng, int from, int to) =>
        (int)rng.RandiRange(from, to);

    /// <summary>
    /// Vanilla NPC.setFireFlyChance (Main.UpdateTime_StartNight): WorldGen.genRand drives
    /// the firefly branch gates while Main.rand drives fireFlyChance/friendly/multiple
    /// and the mutually exclusive stinkbug/butterfly chance branches.
    /// </summary>
    private void RollFireFlyChances()
    {
        EnsureFireFlyRng();
        var genRand = _fireFlyGenRand!;
        var mainRand = _fireFlyMainRand!;
        if (RangeInclusive(genRand, 0, 8) == 0)
        {
            _fireFlyChance = RangeInclusive(mainRand, 5, 9);
            _fireFlyFriendly = RangeInclusive(mainRand, 1, 3);
            _fireFlyMultiple = RangeInclusive(mainRand, 3, 7);
        }
        else if (RangeInclusive(genRand, 0, 2) == 0)
        {
            _fireFlyChance = 999999;
            _fireFlyFriendly = 999999;
            _fireFlyMultiple = 999999;
        }
        else
        {
            _fireFlyChance = RangeInclusive(mainRand, 10, 59);
            _fireFlyFriendly = RangeInclusive(mainRand, 2, 14);
            _fireFlyMultiple = RangeInclusive(mainRand, 6, 29);
        }
        if (RangeInclusive(mainRand, 0, 2) == 0)
        {
            _butterflyChance = 999999;
            _stinkBugChance = RangeInclusive(mainRand, 1, 13);
            if (RangeInclusive(genRand, 0, 4) == 0)
                _stinkBugChance = 999999;
        }
        else
        {
            _stinkBugChance = 999999;
            _butterflyChance = RangeInclusive(mainRand, 1, 20);
            if (RangeInclusive(genRand, 0, 4) == 0)
                _butterflyChance = 999999;
        }
        if (WorldPlan.TenthAnniversaryWorld)
        {
            _fireFlyChance = System.Math.Max(1, (int)(_fireFlyChance * 0.5f));
            _butterflyChance = System.Math.Max(1, (int)(_butterflyChance * 0.5f));
        }
        FireFlyChanceRollCount++;
    }

    private static bool RollOneIn(int chance)
    {
        if (chance <= 1) return true;
        return GD.RandRange(0, chance - 1) == 0;
    }

    private int PickButterflyStyle()
    {
        if (ButterflyStyleOverrideForTest >= 1)
            return Mathf.Clamp(ButterflyStyleOverrideForTest, 1, 8);
        return CritterCatalog.ButterflyStyleForRoll(GD.RandRange(0, 99));
    }

    private AmbientCritter? SpawnAmbientCritter(string typeId, Vector3 worldPosition, int style = 0)
    {
        if (Main?.Network?.IsClient == true || EntitiesContainer == null) return null;
        if (!CritterCatalog.TryGetByType(typeId, out var info)) return null;
        int butterflyStyle = 0;
        if (info.TypeId == "Butterfly")
            butterflyStyle = style > 0 ? Mathf.Clamp(style, 1, 8) : PickButterflyStyle();
        var size = new Vector3(info.WorldWidth, info.WorldHeight, Mathf.Min(info.WorldWidth, info.WorldHeight));
        var critter = new AmbientCritter
        {
            Name = info.TypeId,
            TypeId = info.TypeId,
            CatchItemId = info.TypeId == "Butterfly"
                ? CritterCatalog.ButterflyCatchItemForStyle(butterflyStyle)
                : info.ItemId,
            Catchable = info.Catchable,
            SkipRegistryDefaults = true,
            MoveSpeed = info.Flies ? 1.5f : 0.8f,
            IsFlying = info.Flies,
            CollisionLayer = 1,
            CollisionMask = 0,
        };
        var collider = new CollisionShape3D
        {
            Name = "HitCollider",
            Shape = new BoxShape3D { Size = size },
        };
        critter.AddChild(collider);
        critter.HitCollider = collider;
        int sheetFrames = info.SheetFrames > 0 ? info.SheetFrames : info.Frames;
        int frameStart = info.TypeId == "Butterfly" ? (butterflyStyle - 1) * info.Frames : 0;
        critter.AddChild(new Hd2dSprite
        {
            Name = "Hd2dSprite",
            SpriteName = string.IsNullOrEmpty(info.SpriteSheet) ? $"NPC_{info.Sheet}" : info.SpriteSheet,
            TotalFrames = sheetFrames,
            IdleFrame = frameStart,
            WalkStartFrame = frameStart,
            WalkFrameCount = info.Frames,
            AnimationFps = info.Flies ? 8f : 6f,
            PixelWorldSize = CritterCatalog.Pixel,
            BottomOffsetY = -size.Y * 0.5f,
            AlwaysAnimate = info.Flies,
        });
        var health = new HealthComponent { Name = "Health", MaxHealth = 5 };
        critter.AddChild(health);
        critter.Health = health;
        critter.DroppedItemScene = DroppedItemScene;
        critter.DropParent = (Node3D)EntitiesContainer;
        critter.Player = Player;
        float lift = size.Y * 0.5f + (info.Flies ? 0.8f : 0.15f);
        critter.Position = Main.Entities.ToLocal(worldPosition + Vector3.Up * lift);
        critter.Rotation = new Vector3(0f, (float)GD.RandRange(0.0, Mathf.Tau), 0f);
        EntitiesContainer.AddChild(critter);
        _ambientCritters.Add(critter);
        LastAmbientCritterTypeId = info.TypeId;
        Main?.Network?.TrackHostEntity(critter);
        Main?.WorldEvents?.RecordBestiarySight(info.TypeId);
        HookManager.Fire("OnSpawn", critter);
        return critter;
    }

    private bool AttemptAmbientCritterSpawn((Vector3I Voxel, DepthLayer Depth, string Biome)? cachedContext = null)
    {
        if (Target == null || Terrain == null || Player == null || !Player.Enable || Player.IsDead ||
            EntitiesContainer == null) return false;
        using var tool = Terrain.GetVoxelTool();
        if (tool == null) return false;
        tool.Channel = (int)VoxelBuffer.ChannelId.ChannelType;
        DepthLayer depth;
        string biome;
        if (cachedContext.HasValue)
        {
            depth = cachedContext.Value.Depth;
            biome = cachedContext.Value.Biome;
        }
        else
        {
            var voxel = (Vector3I)Terrain.ToLocal(Target.GlobalPosition).Floor();
            depth = BiomeDetector.GetDepthLayerAt(voxel.X, voxel.Y, voxel.Z);
            biome = ResolveSpawnBiome(voxel, tool, depth);
        }
        bool night = Main?.IsNight == true;
        bool raining = Main?.WorldEvents?.IsRaining == true || Main?.DayCycleNode?.RainActive == true;
        float windAbs = Mathf.Abs(Main?.WorldEvents?.WindSpeedTarget ?? 0f);
        // Vanilla NPC.SpawnAnNPC dry daytime grass branches: calm wind spawns Stinkbug or
        // Butterfly/GoldButterfly; too windy swaps the slot to LadyBug/GoldLadyBug.
        if (TrySpawnCalmDayCritters(tool, biome, night, depth, raining, windAbs))
            return true;
        if (TrySpawnWindyDayLadyBugs(tool, biome, night, depth, raining, windAbs))
            return true;
        if (TrySpawnNightFireFlies(tool, biome, night, depth, raining, windAbs))
            return true;
        if (TrySpawnProgressionCritters(tool, biome, night, depth))
            return true;
        var picked = CritterCatalog.PickNext(biome, night, depth,
            max => GD.RandRange(0, System.Math.Max(1, max) - 1), raining: raining,
            windAbs: windAbs, excludeFireFlies: true);
        if (picked == null) return false;
        var info = picked.Value;
        return TrySpawnCritterOnGround(tool, info.TypeId);
    }

    /// <summary>
    /// Vanilla NPC.SpawnAnNPC night grass branch: !tooWindy &amp;&amp; !raining &amp;&amp; night,
    /// Next(fireFlyFriendly)==0 spawns one Firefly (LightningBug on Hallow), then
    /// 4 independent Next(fireFlyMultiple)==0 rolls spawn extra individuals.
    /// </summary>
    private bool TryFindCritterGround(VoxelTool tool, out Vector3 ground)
    {
        ground = Vector3.Zero;
        for (int attempt = 0; attempt < 16; attempt++)
        {
            float angle = (float)GD.RandRange(0.0, Mathf.Tau);
            float distance = (float)GD.RandRange(6.0, 16.0);
            var center = Target.GlobalPosition + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
            var hit = tool.Raycast(center + Vector3.Up * EffectiveSpawnVerticalRange, Vector3.Down, 2 * EffectiveSpawnVerticalRange);
            if (hit == null) continue;
            ground = Terrain.ToGlobal((Vector3)hit.Position + new Vector3(0.5f, 1f, 0.5f));
            return true;
        }
        return false;
    }

    private bool TrySpawnNightFireFlies(VoxelTool tool, string biome, bool night,
        DepthLayer depth, bool raining, float windAbs)
    {
        if (!night || raining || depth != DepthLayer.Surface) return false;
        if (biome is not ("Forest" or "Jungle" or "Hallow")) return false;
        if (windAbs >= CritterCatalog.TooWindyForButterfliesThreshold) return false;
        EnsureFireFlyChances();
        bool gateOpen = FireFlyGateRollOverrideForTest >= 0
            ? FireFlyGateRollOverrideForTest == 0
            : RollOneIn(FireFlyFriendlyOverrideForTest >= 0
                ? FireFlyFriendlyOverrideForTest
                : _fireFlyFriendly);
        if (!gateOpen) return false;
        int multiple = FireFlyMultipleOverrideForTest >= 0
            ? FireFlyMultipleOverrideForTest
            : _fireFlyMultiple;
        if (!TryFindCritterGround(tool, out var baseGround)) return false;
        string typeId = biome == "Hallow" ? "LightningBug" : "Firefly";
        if (SpawnAmbientCritter(typeId, baseGround) == null) return false;
        // Vanilla extra spawns at +-16 px (one tile = Constants.BlockSize world units)
        // in x and y (mapped to x/z ground plane in 3D).
        Vector3[] offsets =
        [
            new Vector3(-Constants.BlockSize, 0f, 0f),
            new Vector3(Constants.BlockSize, 0f, 0f),
            new Vector3(0f, 0f, -Constants.BlockSize),
            new Vector3(0f, 0f, Constants.BlockSize),
        ];
        int extraIndex = 0;
        for (int i = 0; i < 4; i++)
        {
            if (!RollOneIn(multiple)) continue;
            if (AmbientCritterCount >= 6) break;
            var extraPos = baseGround + offsets[extraIndex++ % offsets.Length];
            SpawnAmbientCritter(typeId, extraPos);
        }
        return true;
    }

    /// <summary>Deterministic override for vanilla bird variant Next(4): 0=BlueJay, 1=Cardinal, 2/3=Bird. -1=random.</summary>
    public int BirdVariantRollOverrideForTest { get; set; } = -1;

    public string PickBirdSpawnVariantForTest() => PickBirdSpawnVariant();

    private string PickBirdSpawnVariant()
    {
        int roll = BirdVariantRollOverrideForTest >= 0
            ? BirdVariantRollOverrideForTest
            : GD.RandRange(0, 3);
        return CritterCatalog.BirdVariantForRoll(roll);
    }

    private bool TrySpawnCritterOnGround(VoxelTool tool, string typeId, int style = 0)
    {
        if (typeId == "Bird")
            typeId = PickBirdSpawnVariant();
        return TryFindCritterGround(tool, out var ground) && SpawnAmbientCritter(typeId, ground, style) != null;
    }

    /// <summary>Deterministic override for Truffle Worm critter roll (0 passes, 1 fails; -1 random 1/20).</summary>
    public int TruffleWormCritterRollOverrideForTest { get; set; } = -1;
    /// <summary>Deterministic override for Prismatic Lacewing critter roll (0 passes, 1 fails; -1 random 1/10).</summary>
    public int PrismaticLacewingCritterRollOverrideForTest { get; set; } = -1;

    /// <summary>
    /// Vanilla NPC.SpawnAnNPC special critter spawns:
    /// - Truffle Worm (NPC 374) in Hardmode Glowing Mushroom underground/cavern (tile 70),
    ///   RollLuck(5) == 0;
    /// - Prismatic Lacewing / EmpressButterfly (NPC 661) on Hallow surface at night after
    ///   Plantera, RollLuck(10) == 0.
    /// </summary>
    /// <summary>GDScript/test bridge for critter stage+biome+layer gates.</summary>
    public bool CanSpawnProgressionCritterForTest(string typeId, string biome, bool night, int depth) =>
        CanSpawnProgressionCritter(typeId, biome, night, (DepthLayer)depth);

    public bool CanSpawnProgressionCritter(string typeId, string biome, bool night, DepthLayer depth)
    {
        var main = Main;
        if (main == null || !main.IsHardmode) return false;
        return typeId switch
        {
            "TruffleWorm" => biome == "Mushroom" &&
                depth is DepthLayer.Underground or DepthLayer.Cavern,
            "EmpressButterfly" => main.IsBossDefeated("Plantera") && biome == "Hallow" &&
                night && depth == DepthLayer.Surface,
            _ => false,
        };
    }

    private bool TrySpawnProgressionCritters(VoxelTool tool, string biome, bool night, DepthLayer depth)
    {
        if (CanSpawnProgressionCritter("TruffleWorm", biome, night, depth) &&
            RollProgressionCritter(TruffleWormCritterRollOverrideForTest, 20))
            return TrySpawnCritterOnGround(tool, "TruffleWorm");
        if (CanSpawnProgressionCritter("EmpressButterfly", biome, night, depth) &&
            RollProgressionCritter(PrismaticLacewingCritterRollOverrideForTest, 10))
            return TrySpawnCritterOnGround(tool, "EmpressButterfly");
        return false;
    }

    private static bool RollProgressionCritter(int overrideRoll, int denominator)
    {
        if (overrideRoll >= 0) return overrideRoll % denominator == 0;
        return GD.RandRange(0, denominator - 1) == 0;
    }

    private bool TrySpawnWindyDayLadyBugs(VoxelTool tool, string biome, bool night,
        DepthLayer depth, bool raining, float windAbs)
    {
        if (night || raining || depth != DepthLayer.Surface) return false;
        if (biome is not ("Forest" or "Hallow")) return false;
        if (windAbs < CritterCatalog.TooWindyForButterfliesThreshold) return false;
        // Vanilla NPC.SpawnAnNPC: Main.rand.Next(butterflyChance / 2) == 0 (setFireFlyChance).
        int gateRoll = WindyDayCritterGateRollOverrideForTest;
        if (gateRoll >= 0)
        {
            if (gateRoll >= 150) return false;
        }
        else
        {
            EnsureFireFlyChances();
            if (!RollOneIn(Mathf.Max(0, _butterflyChance / 2))) return false;
        }
        bool gold = WindyDayCritterGoldRollOverrideForTest >= 0
            ? WindyDayCritterGoldRollOverrideForTest == 0
            : (Player?.RollLuck(400) ?? GD.RandRange(0, 399)) == 0;
        int extras;
        if (WindyDayCritterExtraRollsForTest >= 0)
        {
            extras = Mathf.Clamp(WindyDayCritterExtraRollsForTest, 0, 4);
        }
        else
        {
            extras = 0;
            if (GD.Randf() < 2f / 3f) extras++;
            if (GD.Randf() < 0.5f) extras++;
            if (GD.Randf() < 1f / 3f) extras++;
            if (GD.Randf() < 0.25f) extras++;
        }
        int maxSpawn = Mathf.Max(1, 6 - AmbientCritterCount);
        int count = Mathf.Min(1 + extras, maxSpawn);
        int spawned = 0;
        for (int i = 0; i < count; i++)
        {
            string typeId = i == 0 && gold ? "GoldLadyBug" : "LadyBug";
            if (TrySpawnCritterOnGround(tool, typeId)) spawned++;
        }
        return spawned > 0;
    }

    private bool TrySpawnCalmDayCritters(VoxelTool tool, string biome, bool night,
        DepthLayer depth, bool raining, float windAbs)
    {
        if (night || raining || depth != DepthLayer.Surface) return false;
        if (biome is not ("Forest" or "Hallow")) return false;
        if (windAbs >= CritterCatalog.TooWindyForButterfliesThreshold) return false;
        // Vanilla NPC.SpawnAnNPC: sequential Next(stinkBugChance)==0 then
        // Next(butterflyChance)==0 gates from setFireFlyChance (one is usually 999999).
        int gateRoll = CalmDayCritterGateRollOverrideForTest;
        bool stinkbug;
        if (gateRoll >= 0)
        {
            if (gateRoll >= 158) return false;
            stinkbug = gateRoll < 62;
        }
        else
        {
            EnsureFireFlyChances();
            stinkbug = RollOneIn(_stinkBugChance);
            if (!stinkbug && !RollOneIn(_butterflyChance)) return false;
        }
        int extras;
        if (CalmDayCritterExtraRollsForTest >= 0)
        {
            extras = Mathf.Clamp(CalmDayCritterExtraRollsForTest, 0, 2);
        }
        else
        {
            extras = 0;
            if (GD.Randf() < 0.25f) extras++;
            if (GD.Randf() < 0.25f) extras++;
        }
        bool gold = false;
        if (!stinkbug)
        {
            gold = CalmDayCritterGoldRollOverrideForTest >= 0
                ? CalmDayCritterGoldRollOverrideForTest == 0
                : (Player?.RollLuck(400) ?? GD.RandRange(0, 399)) == 0;
        }
        int maxSpawn = Mathf.Max(1, 6 - AmbientCritterCount);
        int count = Mathf.Min(1 + extras, maxSpawn);
        int spawned = 0;
        for (int i = 0; i < count; i++)
        {
            string typeId = stinkbug ? "Stinkbug"
                : i == 0 && gold ? "GoldButterfly" : "Butterfly";
            if (TrySpawnCritterOnGround(tool, typeId)) spawned++;
        }
        return spawned > 0;
    }
}
