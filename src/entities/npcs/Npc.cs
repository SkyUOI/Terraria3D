using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D.entities.npcs;

/// <summary>
/// Friendly town NPC base class. NPCs are permanent world residents that
/// provide services (shops, healing, quests) and are saved with the world.
/// </summary>
public partial class Npc : Entity
{
    /// <summary>Unique NPC ID for save/load (e.g. "Guide", "Merchant").</summary>
    [Export]
    public string NpcId { get; set; } = string.Empty;

    /// <summary>Whether this NPC has moved into the world permanently.</summary>
    public bool HasMovedIn { get; set; }

    /// <summary>Where the NPC returns when idle.</summary>
    public Vector3 HomePosition { get; set; }

    public bool Talking { get; set; }

    /// <summary>Vanilla NPC.townNpcVariationIndex == 1 shimmered town form (saved with world).</summary>
    public bool ShimmerVariant { get; set; }
    /// <summary>Seconds submerged in Shimmer toward the vanilla 90-tick (1.5s) transform.</summary>
    public float ShimmerExposure { get; private set; }
    public int ShimmerTransformCount { get; private set; }
    public const float ShimmerTransformSeconds = 1.5f;

    private float _shimmerTransformCooldown;
    private Node3D? _shimmerGlow;
    private static StandardMaterial3D? _shimmerOverlayMaterial;

    private Node3D? _model3d;
    private Node3D? _armL;
    private Node3D? _armR;
    private Node3D? _legL;
    private Node3D? _legR;
    private float _walkPhase;
    private string _loaded3dType = string.Empty;

    public string GivenName => TypeId switch
    {
        "Guide" => Tr("Town.GuideNames.Andrew"),
        "Merchant" => Tr("Town.MerchantNames.Alfred"),
        "Nurse" => Tr("Town.NurseNames.Caitlin"),
        "GoblinTinkerer" => Tr("Town.GoblinTinkererNames.Grodax"),
        "ArmsDealer" => Tr("Town.ArmsDealerNames.DeShawn"),
        "Dryad" => Tr("Town.DryadNames.Alalia"),
        "Demolitionist" => Tr("Town.DemolitionistNames.Dolbere"),
        "DyeTrader" => Tr("Town.DyeTraderNames.Abdosir"),
        "Clothier" => Tr("Town.ClothierNames.Sebastian"),
        "Wizard" => Tr("Town.WizardNames.Dalamar"),
        "Mechanic" => Tr("Town.MechanicNames.Nancy"),
        "Steampunker" => Tr("Town.SteampunkerNames.Whitney"),
        "BestiaryGirl" => Tr("Town.BestiaryGirlNames.Name_1"),
        "Golfer" => Tr("Town.GolferNames.Name_1"),
        "Cyborg" => Tr("Town.CyborgNames.Alpha"),
        "PartyGirl" => Tr("Town.PartyGirlNames.Candy"),
        "WitchDoctor" => Tr("Town.WitchDoctorNames.Abibe"),
        "Pirate" => Tr("Town.PirateNames.David"),
        "Stylist" => Tr("Town.StylistNames.Bri"),
        "Truffle" => Tr("Town.TruffleNames.Reishi"),
        "Painter" => Tr("Town.PainterNames.Jim"),
        "Princess" => Tr("Town.PrincessNames.Ai"),
        "SantaClaus" => TranslateName("NPCs.NPCName.SantaClaus", "Santa Claus"),
        "SkeletonMerchant" => Tr("Town.SkeletonMerchantNames.Skellington"),
        "Angler" => Tr("Town.AnglerNames.Bobby"),
        "TaxCollector" => Tr("Town.TaxCollectorNames.McKinly"),
        "TravellingMerchant" => Tr("Town.TravelingMerchantNames.Abraham"),
        "OldMan" => TranslateName("NPCs.NPCName.OldMan", "Old Man"),
        "TownCat" => Tr("Town.CatNames_Siamese.Zen"),
        "TownDog" => Tr("Town.DogNames_Labrador.Penny"),
        "TownBunny" => Tr("Town.BunnyNames_White.Bunnicula"),
        "TownSlimeBlue" => Tr("Town.SlimeNames_Blue.Steve"),
        "TownSlimeGreen" => Tr("Town.SlimeNames_Green.Sylvester"),
        "TownSlimeOld" => Tr("Town.SlimeNames_Old.Stooge"),
        "TownSlimePurple" => Tr("Town.SlimeNames_Purple.Stewy"),
        "TownSlimeRainbow" => Tr("Town.SlimeNames_Rainbow.Sylvia"),
        "TownSlimeRed" => Tr("Town.SlimeNames_Red.Sparky"),
        "TownSlimeYellow" => Tr("Town.SlimeNames_Yellow.Sandy"),
        "TownSlimeCopper" => Tr("Town.SlimeNames_Copper.Solomon"),
        "Tavernkeep" => Tr("Town.BartenderNames.Name_1"),
        "BartenderUnconscious" => TranslateName("NPCs.NPCName.BartenderUnconscious", "Unconscious Man"),
        "BoundGoblin" => TranslateName("NPCs.NPCName.BoundGoblin", "Bound Goblin"),
        "BoundWizard" => TranslateName("NPCs.NPCName.BoundWizard", "Bound Wizard"),
        "BoundMechanic" => TranslateName("NPCs.NPCName.BoundMechanic", "Bound Mechanic"),
        "WebbedStylist" => TranslateName("NPCs.NPCName.WebbedStylist", "Webbed Stylist"),
        "SleepingAngler" => TranslateName("NPCs.NPCName.SleepingAngler", "Sleeping Angler"),
        "GolferRescue" => TranslateName("NPCs.NPCName.GolferRescue", "Golfer"),
        _ => TypeId,
    };

    // New town NPCs reuse the Guide template scene and override the vanilla sprite sheet here.
    private static readonly Dictionary<string, (string Sprite, int Frames)> TownSpriteOverrides = new()
    {
        ["ArmsDealer"] = ("NPC_19", 25),
        ["Dryad"] = ("NPC_20", 21),
        ["Demolitionist"] = ("NPC_38", 25),
        ["DyeTrader"] = ("NPC_207", 25),
        ["Clothier"] = ("NPC_54", 23),
        ["GoblinTinkerer"] = ("NPC_107", 25),
        ["Wizard"] = ("NPC_108", 23),
        ["Mechanic"] = ("NPC_124", 23),
        ["Steampunker"] = ("NPC_178", 23),
        ["BestiaryGirl"] = ("NPC_633", 23),
        ["Golfer"] = ("NPC_588", 25),
        ["Cyborg"] = ("NPC_209", 26),
        ["PartyGirl"] = ("NPC_208", 23),
        ["WitchDoctor"] = ("NPC_228", 26),
        ["Pirate"] = ("NPC_229", 26),
        ["Stylist"] = ("NPC_353", 23),
        ["Truffle"] = ("NPC_160", 23),
        ["Painter"] = ("NPC_227", 25),
        ["Princess"] = ("NPC_663", 23),
        ["SantaClaus"] = ("NPC_142", 25),
        ["SkeletonMerchant"] = ("NPC_453", 26),
        ["Angler"] = ("NPC_369", 23),
        ["TaxCollector"] = ("NPC_441", 25),
        ["TravellingMerchant"] = ("NPC_368", 26),
        ["OldMan"] = ("NPC_37", 21),
        ["Tavernkeep"] = ("NPC_550", 25),
        ["BartenderUnconscious"] = ("NPC_579", 1),
    };

    // Vanilla NPCID.Sets.ShimmerTownTransform: town NPCs that toggle their shimmered
    // variation when they soak in Shimmer (NPCID values map to NPC_<id>_Alt_1 sprites).
    private static readonly Dictionary<string, int> ShimmerTownNpcIds = new()
    {
        ["Guide"] = 22,
        ["Merchant"] = 17,
        ["Nurse"] = 18,
        ["ArmsDealer"] = 19,
        ["Dryad"] = 20,
        ["Demolitionist"] = 38,
        ["DyeTrader"] = 207,
        ["Clothier"] = 54,
        ["Wizard"] = 108,
        ["Mechanic"] = 124,
        ["Steampunker"] = 178,
        ["BestiaryGirl"] = 633,
        ["Golfer"] = 588,
        ["Cyborg"] = 209,
        ["PartyGirl"] = 208,
        ["WitchDoctor"] = 228,
        ["Pirate"] = 229,
        ["Stylist"] = 353,
        ["Truffle"] = 160,
        ["Painter"] = 227,
        ["Princess"] = 663,
        ["SantaClaus"] = 142,
        ["SkeletonMerchant"] = 453,
        ["Angler"] = 369,
        ["TaxCollector"] = 441,
        ["TravellingMerchant"] = 368,
        ["OldMan"] = 37,
        ["Tavernkeep"] = 550,
    };

    private static readonly Dictionary<string, string> DefaultTownSprites = new()
    {
        ["Guide"] = "NPC_22",
        ["Merchant"] = "NPC_17",
        ["Nurse"] = "NPC_18",
        ["GoblinTinkerer"] = "NPC_107",
    };

    // Town pets/slimes use the vanilla locomotion frame ranges (total frames minus
    // NPCID.Sets.ExtraFramesCount): Cat 28-18=10, Dog 28-11=17, Bunny 27-20=7, Slimes 14-6=8.
    private static readonly Dictionary<string, (string Sprite, int Frames, int WalkFrames)> TownPetVisuals = new()
    {
        ["TownCat"] = ("NPC_637", 28, 9),
        ["TownDog"] = ("NPC_638", 28, 16),
        ["TownBunny"] = ("NPC_656", 27, 6),
        ["TownSlimeBlue"] = ("NPC_670", 14, 7),
        ["TownSlimeGreen"] = ("NPC_678", 14, 7),
        ["TownSlimeOld"] = ("NPC_679", 14, 7),
        ["TownSlimePurple"] = ("NPC_680", 14, 7),
        ["TownSlimeRainbow"] = ("NPC_681", 14, 7),
        ["TownSlimeRed"] = ("NPC_682", 14, 7),
        ["TownSlimeYellow"] = ("NPC_683", 14, 7),
        ["TownSlimeCopper"] = ("NPC_684", 14, 7),
    };

    private string TranslateName(string key, string fallback)
    {
        string value = Tr(key);
        return value == key ? fallback : value;
    }

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("npc");
        if (TypeId == "BartenderUnconscious")
            AddToGroup("bartender_unconscious");
        if (BoundTownNpcSystem.IsBoundType(TypeId))
            AddToGroup("bound_town_npc");
        if (HomePosition == Vector3.Zero)
            HomePosition = GlobalPosition;
        ApplyVisualForType();
    }

    /// <summary>
    /// Apply the vanilla sheet/animation for the current TypeId. Called on spawn and
    /// when the unconscious Tavernkeep (NPC 579) wakes up into the Tavernkeep (NPC 550).
    /// </summary>
    public void ApplyVisualForType()
    {
        var sprite = GetNodeOrNull<Hd2dSprite>("Hd2dSprite");
        if (TypeId == "BartenderUnconscious")
        {
            if (Ai != null) Ai.SetPhysicsProcess(false);
            if (sprite != null)
            {
                sprite.SpriteName = "NPC_579";
                sprite.TotalFrames = 1;
                sprite.SheetColumns = 1;
                sprite.SheetRows = 1;
                sprite.IdleFrame = 0;
                sprite.WalkStartFrame = 0;
                sprite.WalkFrameCount = 0;
                sprite.AnimationFps = 12f;
                sprite.PixelWorldSize = 0.036f;
                sprite.BottomOffsetY = -0.95f;
                sprite.AlwaysAnimate = false;
                sprite.Rebuild();
            }
            TryAttach3dModel(sprite);
            return;
        }
        if (BoundTownNpcSystem.TryGetVisual(TypeId, out var boundVisual))
        {
            // Vanilla NPCID.Sets.BoundTownNPCs (105/106/123/354/376/589) lie still and
            // use their authentic trapped sprite until right-click rescue transforms them.
            if (Ai != null) Ai.SetPhysicsProcess(false);
            if (sprite != null)
            {
                sprite.Visible = true;
                sprite.SpriteName = boundVisual.Sprite;
                sprite.TotalFrames = boundVisual.Frames;
                sprite.SheetColumns = 1;
                sprite.SheetRows = boundVisual.Frames;
                sprite.IdleFrame = boundVisual.IdleFrame;
                sprite.WalkStartFrame = boundVisual.WalkStartFrame;
                sprite.WalkFrameCount = boundVisual.WalkFrameCount;
                sprite.AnimationFps = boundVisual.AnimationFps;
                sprite.PixelWorldSize = 0.041f;
                sprite.BottomOffsetY = -0.95f;
                sprite.AlwaysAnimate = boundVisual.AlwaysAnimate;
                sprite.Rebuild();
            }
            TryAttach3dModel(sprite);
            return;
        }
        if (Ai != null) Ai.SetPhysicsProcess(true);
        if (TownPetVisuals.TryGetValue(TypeId, out var pet))
        {
            if (sprite != null)
            {
                sprite.SpriteName = pet.Sprite;
                sprite.TotalFrames = pet.Frames;
                sprite.SheetColumns = 1;
                sprite.SheetRows = pet.Frames;
                sprite.IdleFrame = 0;
                sprite.WalkStartFrame = 1;
                sprite.WalkFrameCount = pet.WalkFrames;
                sprite.AnimationFps = 12f;
                sprite.PixelWorldSize = 0.041f;
                sprite.BottomOffsetY = -0.95f;
                sprite.AlwaysAnimate = false;
                sprite.Rebuild();
            }
            TryAttach3dModel(sprite);
            return;
        }
        if (!TownSpriteOverrides.TryGetValue(TypeId, out var visual))
        {
            if (sprite != null && ShimmerTownNpcIds.TryGetValue(TypeId, out int defaultNpcId))
            {
                string baseSprite = DefaultTownSprites.TryGetValue(TypeId, out string? known) ? known : sprite.SpriteName;
                string altSprite = $"NPC_{defaultNpcId}_Alt_1";
                string wanted = ShimmerVariant && LocalAssets.RawImage(altSprite) != null ? altSprite : baseSprite;
                if (sprite.SpriteName != wanted)
                {
                    sprite.SpriteName = wanted;
                    sprite.Rebuild();
                }
            }
            TryAttach3dModel(sprite);
            ApplyShimmerVisual();
            return;
        }
        if (sprite != null)
        {
            string spriteName = visual.Sprite;
            if (ShimmerVariant && ShimmerTownNpcIds.TryGetValue(TypeId, out int npcId))
            {
                string altSprite = $"NPC_{npcId}_Alt_1";
                if (LocalAssets.RawImage(altSprite) != null)
                    spriteName = altSprite;
            }
            sprite.SpriteName = spriteName;
            sprite.TotalFrames = visual.Frames;
            sprite.SheetColumns = 1;
            sprite.SheetRows = visual.Frames;
            sprite.IdleFrame = 0;
            sprite.WalkStartFrame = 1;
            sprite.WalkFrameCount = 15;
            sprite.AnimationFps = 12f;
            sprite.PixelWorldSize = TypeId == "DyeTrader" ? 0.036f : 0.041f;
            sprite.BottomOffsetY = -0.95f;
            sprite.AlwaysAnimate = false;
            sprite.Rebuild();
        }
        TryAttach3dModel(sprite);
        ApplyShimmerVisual();
    }

    private static StandardMaterial3D ShimmerOverlayMaterial => _shimmerOverlayMaterial ??= new StandardMaterial3D
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        AlbedoColor = new Color(0.86f, 0.46f, 1f, 0.22f),
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        BlendMode = BaseMaterial3D.BlendModeEnum.Mix,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled,
    };

    /// <summary>Apply the vanilla shimmered town portrait/sprite/model glow for ShimmerVariant.</summary>
    private void ApplyShimmerVisual()
    {
        bool on = ShimmerVariant && ShimmerTownNpcIds.ContainsKey(TypeId);
        if (_model3d != null && GodotObject.IsInstanceValid(_model3d))
            ApplyShimmerOverlay(_model3d, on);
        if (on)
        {
            if (_shimmerGlow == null || !GodotObject.IsInstanceValid(_shimmerGlow))
            {
                _shimmerGlow = new OmniLight3D
                {
                    Name = "ShimmerGlow",
                    LightColor = new Color(0.88f, 0.52f, 1f),
                    LightEnergy = 1.1f,
                    OmniRange = 3.4f,
                    Position = new Vector3(0f, 0.1f, 0f),
                    ShadowEnabled = false,
                };
                AddChild(_shimmerGlow);
            }
            _shimmerGlow.Visible = true;
        }
        else if (_shimmerGlow != null && GodotObject.IsInstanceValid(_shimmerGlow))
        {
            _shimmerGlow.Visible = false;
        }
    }

    private static void ApplyShimmerOverlay(Node node, bool on)
    {
        if (node is MeshInstance3D mesh)
            mesh.MaterialOverlay = on ? ShimmerOverlayMaterial : null;
        foreach (Node child in node.GetChildren())
            ApplyShimmerOverlay(child, on);
    }

    /// <summary>True while this town NPC is submerged in Shimmer (FluidType 4).</summary>
    public bool IsInShimmer()
    {
        var fluids = Player?.MainScene?.FluidSystem;
        if (fluids == null) return false;
        return fluids.GetFluidAt(GlobalPosition) == FluidType.Shimmer ||
            fluids.GetFluidAt(GlobalPosition - Vector3.Up * 0.5f) == FluidType.Shimmer;
    }

    /// <summary>Vanilla NPC.GetShimmered town transform: toggle the shimmered variation.</summary>
    public bool TransformWithShimmer()
    {
        if (!ShimmerTownNpcIds.ContainsKey(TypeId)) return false;
        ShimmerVariant = !ShimmerVariant;
        ShimmerTransformCount++;
        ShimmerExposure = 0f;
        _shimmerTransformCooldown = 1.5f;
        ApplyVisualForType();
        TeleportOutOfShimmer();
        return true;
    }

    private void TeleportOutOfShimmer()
    {
        var main = Player?.MainScene;
        if (main?.Terrain == null) return;
        var fluids = main.FluidSystem;
        if (fluids == null || fluids.GetFluidAt(GlobalPosition) != FluidType.Shimmer) return;
        var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return;
        try
        {
            Vector3 local = main.Terrain.ToLocal(GlobalPosition);
            Vector3I origin = new(Mathf.FloorToInt(local.X), Mathf.FloorToInt(local.Y), Mathf.FloorToInt(local.Z));
            // Vanilla AI_007_TownEntities_Shimmer_TeleportToLandingSpot: exit the shimmer
            // onto the nearest free spot that is not submerged in Shimmer.
            for (int radius = 1; radius <= 10; radius++)
                for (int dy = -5; dy <= 14; dy++)
                    for (int dx = -radius; dx <= radius; dx++)
                        for (int dz = -radius; dz <= radius; dz++)
                        {
                            if (Math.Abs(dx) != radius && Math.Abs(dz) != radius) continue;
                            var cell = origin + new Vector3I(dx, dy, dz);
                            if (tool.GetVoxel(cell) != 0 || tool.GetVoxel(cell + Vector3I.Up) != 0) continue;
                            if (tool.GetVoxel(cell + Vector3I.Down) == 0) continue;
                            Vector3 world = main.Terrain.ToGlobal(new Vector3(
                                cell.X + 0.5f, cell.Y + 1.05f, cell.Z + 0.5f));
                            if (fluids.GetFluidAt(world) == FluidType.Shimmer) continue;
                            GlobalPosition = world;
                            Velocity = Vector3.Zero;
                            return;
                        }
            GlobalPosition += Vector3.Up * 3f;
            Velocity = Vector3.Zero;
        }
        finally
        {
            tool.Dispose();
        }
    }

    private void TryAttach3dModel(Hd2dSprite? sprite)
    {
        if (_loaded3dType == TypeId && _model3d != null && GodotObject.IsInstanceValid(_model3d))
        {
            if (sprite != null) sprite.Visible = false;
            return;
        }
        if (_model3d != null && GodotObject.IsInstanceValid(_model3d))
        {
            _model3d.QueueFree();
            _model3d = null;
            _armL = _armR = _legL = _legR = null;
        }
        _loaded3dType = TypeId;
        string path = $"res://src/entities/npcs/models/{TypeId}.scn";
        if (!ResourceLoader.Exists(path))
        {
            if (sprite != null) sprite.Visible = true;
            return;
        }
        var packed = GD.Load<PackedScene>(path);
        if (packed == null) return;
        var root = packed.Instantiate<Node3D>();
        if (root == null) return;
        root.Name = "Npc3dModel";
        root.Position = new Vector3(0f, -0.95f, 0f);
        AddChild(root);
        _model3d = root;
        _armL = root.GetNodeOrNull<Node3D>("ArmL");
        _armR = root.GetNodeOrNull<Node3D>("ArmR");
        _legL = root.GetNodeOrNull<Node3D>("LegL");
        _legR = root.GetNodeOrNull<Node3D>("LegR");
        if (sprite != null) sprite.Visible = false;
    }

    /// <summary>True while this NPC is one of the six vanilla bound town NPCs (105/106/123/354/376/589).</summary>
    public bool IsBoundTownNpc => BoundTownNpcSystem.IsBoundType(TypeId);

    /// <summary>Corresponding vanilla town NPC type after rescue (e.g. BoundGoblin -> GoblinTinkerer).</summary>
    public string BoundRescueTargetTypeId => BoundTownNpcSystem.TownTypeFor(TypeId) ?? string.Empty;

    /// <summary>
    /// Right-click rescue transform in place: BoundGoblin -> GoblinTinkerer, BoundWizard -> Wizard,
    /// BoundMechanic -> Mechanic, WebbedStylist -> Stylist, SleepingAngler -> Angler, GolferRescue -> Golfer.
    /// The world progress flag is recorded by Main.RescueBoundTownNpc.
    /// </summary>
    public bool RescueBoundTownNpc()
    {
        if (!BoundTownNpcSystem.TryGetTownType(TypeId, out string target)) return false;
        if (IsInGroup("bound_town_npc")) RemoveFromGroup("bound_town_npc");
        TypeId = target;
        Name = target;
        if (EntityRegistry.Exists(target))
        {
            var data = EntityRegistry.Get(target);
            MoveSpeed = data.MoveSpeed;
            ContactDamage = data.ContactDamage;
            AggroRange = data.AggroRange;
            IsFlying = data.IsFlying;
            if (Ai != null) Ai.AggroRange = AggroRange;
        }
        HasMovedIn = false;
        HomePosition = GlobalPosition;
        ApplyVisualForType();
        return true;
    }

    /// <summary>Transform NPC 579 into the Tavernkeep (NPC 550) in place after being spoken to.</summary>
    public void WakeIntoBartender()
    {
        if (TypeId != "BartenderUnconscious") return;
        TypeId = "Tavernkeep";
        Name = "Tavernkeep";
        RemoveFromGroup("bartender_unconscious");
        HasMovedIn = false;
        HomePosition = GlobalPosition;
        ApplyVisualForType();
    }

    public override void _PhysicsProcess(double delta)
    {
        base._PhysicsProcess(delta);
        UpdateShimmer((float)delta);
        Update3dAnimation((float)delta);
        // Vanilla NPC 37 vanishes once Skeletron (boss 3) has been defeated.
        if (TypeId == "OldMan" && Player?.MainScene?.IsBossDefeated("Skeletron") == true)
            QueueFree();
    }

    private float _shimmerProbeTimer;
    private bool _cachedInShimmer;

    private void UpdateShimmer(float dt)
    {
        if (_shimmerTransformCooldown > 0f)
            _shimmerTransformCooldown = Math.Max(0f, _shimmerTransformCooldown - dt);
        if (!ShimmerTownNpcIds.ContainsKey(TypeId) || TypeId == "BartenderUnconscious")
            return;
        _shimmerProbeTimer -= dt;
        if (_shimmerProbeTimer <= 0f)
        {
            _shimmerProbeTimer = 0.15f;
            _cachedInShimmer = IsInShimmer();
        }
        if (_cachedInShimmer && _shimmerTransformCooldown <= 0f)
        {
            ShimmerExposure += dt;
            if (ShimmerExposure >= ShimmerTransformSeconds)
                TransformWithShimmer();
        }
        else
        {
            ShimmerExposure = Math.Max(0f, ShimmerExposure - dt * 0.5f);
        }
    }

    private void Update3dAnimation(float dt)
    {
        if (_model3d == null || !GodotObject.IsInstanceValid(_model3d)) return;
        Vector2 horiz = new(Velocity.X, Velocity.Z);
        float speed = horiz.Length();
        if (Talking && Player != null && GodotObject.IsInstanceValid(Player))
        {
            Vector3 toPlayer = Player.GlobalPosition - GlobalPosition;
            if (toPlayer.X * toPlayer.X + toPlayer.Z * toPlayer.Z > 0.01f)
            {
                float targetYaw = Mathf.Atan2(toPlayer.X, toPlayer.Z);
                _model3d.Rotation = new Vector3(0f, Mathf.LerpAngle(_model3d.Rotation.Y, targetYaw, MathF.Min(1f, dt * 10f)), 0f);
            }
        }
        else if (speed > 0.25f)
        {
            float targetYaw = Mathf.Atan2(horiz.X, horiz.Y);
            _model3d.Rotation = new Vector3(0f, Mathf.LerpAngle(_model3d.Rotation.Y, targetYaw, MathF.Min(1f, dt * 10f)), 0f);
        }

        float swing = 0f;
        if (speed > 0.25f)
        {
            _walkPhase += dt * MathF.Min(12f, 4f + speed * 2.2f);
            swing = MathF.Sin(_walkPhase) * 0.55f;
        }
        else
        {
            _walkPhase = 0f;
        }
        float blend = MathF.Min(1f, dt * 14f);
        if (_armL != null) _armL.Rotation = new Vector3(Mathf.Lerp(_armL.Rotation.X, swing, blend), 0f, 0f);
        if (_armR != null) _armR.Rotation = new Vector3(Mathf.Lerp(_armR.Rotation.X, -swing, blend), 0f, 0f);
        if (_legL != null) _legL.Rotation = new Vector3(Mathf.Lerp(_legL.Rotation.X, -swing, blend), 0f, 0f);
        if (_legR != null) _legR.Rotation = new Vector3(Mathf.Lerp(_legR.Rotation.X, swing, blend), 0f, 0f);
        // Town Pets & Slimes have no humanoid limbs: give them a bouncy hop squash-and-stretch when moving.
        if (_armL == null)
        {
            float hop = speed > 0.25f ? MathF.Abs(MathF.Sin(_walkPhase)) : 0f;
            float sy = 1f + hop * 0.14f;
            float sxz = 1f - hop * 0.07f;
            _model3d.Scale = _model3d.Scale.Lerp(new Vector3(sxz, sy, sxz), blend);
        }
    }

    public override void OnDeath()
    {
        // Town NPCs don't permanently die — they respawn later
        GD.Print($"[NPC] {NpcId} has been slain (will respawn)");
        if (GetTree()?.CurrentScene is Main main && main.SpawnManager != null)
        {
            int Next(int max) => max <= 1 ? 0 : GD.RandRange(0, max - 1);
            foreach (var (itemId, amount) in TownNpcDeathDrops.Roll(TypeId, GivenName, main.IsHardmode, Next))
                main.SpawnManager.SpawnDroppedItem(itemId, amount, GlobalPosition);
        }
        // Future: schedule respawn after a delay
        QueueFree();
    }
}
