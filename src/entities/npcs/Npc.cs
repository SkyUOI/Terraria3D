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
    /// <summary>Unique NPC instance ID for save/load &amp; housing (e.g. "Guide", "Merchant#2", "OldMan@Dungeon:1,-2").</summary>
    [Export]
    public string NpcId { get; set; } = string.Empty;

    /// <summary>
    /// Optional <see cref="WorldSite.SiteKey"/> binding site-specific NPCs such as per-dungeon
    /// <c>OldMan</c> guardians (<c>"Dungeon:0,0"</c>, <c>"Dungeon:1,-2"</c>, etc.).
    /// </summary>
    [Export]
    public string BoundSiteKey { get; set; } = string.Empty;

    /// <summary>Whether this NPC has moved into the world permanently.</summary>
    public bool HasMovedIn { get; set; }

    /// <summary>Vanilla NPC.homelessDespawn: unhoused arrival departs at dusk/evening.</summary>
    public bool VanillaHomelessDespawn { get; set; }

    /// <summary>Where the NPC returns when idle.</summary>
    public Vector3 HomePosition { get; set; }

    public bool Talking { get; set; }

    /// <summary>Vanilla NPC.townNpcVariationIndex == 1 shimmered town form (saved with world).</summary>
    public bool ShimmerVariant { get; set; }

    /// <summary>Vanilla <c>NPC.townNpcVariationIndex</c> for town pets (6 breed/color variants).</summary>
    public int TownPetVariationIndex { get; set; }
    public const int VanillaTownPetVariantCount = 6;

    private static readonly string[] TownCatNameKeys =
    [
        "Town.CatNames_Siamese.Zen", "Town.CatNames_Black.Luna",
        "Town.CatNames_OrangeTabby.Linkle", "Town.CatNames_RussianBlue.Alexi",
        "Town.CatNames_Silver.Roo", "Town.CatNames_White.Misty",
    ];
    private static readonly string[] TownDogNameKeys =
    [
        "Town.DogNames_Labrador.Penny", "Town.DogNames_PitBull.Max",
        "Town.DogNames_Beagle.Zelda", "Town.DogNames_Corgi.Bella",
        "Town.DogNames_Dalmation.Spot", "Town.DogNames_Husky.Rosalie",
    ];
    private static readonly string[] TownBunnyNameKeys =
    [
        "Town.BunnyNames_White.Bunnicula", "Town.BunnyNames_Angora.Breadbuns",
        "Town.BunnyNames_Dutch.Oreo", "Town.BunnyNames_Flemish.Thumper",
        "Town.BunnyNames_Lop.Bunbun", "Town.BunnyNames_Silver.Bugz",
    ];

    /// <summary>Localized vanilla name key for a town pet at the given variation index.</summary>
    public static string TownPetNameKey(string typeId, int variation)
    {
        int index = ((variation % VanillaTownPetVariantCount) + VanillaTownPetVariantCount) % VanillaTownPetVariantCount;
        return typeId switch
        {
            "TownCat" => TownCatNameKeys[index],
            "TownDog" => TownDogNameKeys[index],
            "TownBunny" => TownBunnyNameKeys[index],
            _ => string.Empty,
        };
    }
    /// <summary>Vanilla NPC buff 165 (Dryad's Blessing) remaining seconds.</summary>
    public float DryadWardBuffRemaining { get; private set; }
    /// <summary>Vanilla NPC buff 25 (Tipsy) remaining seconds.</summary>
    public float TipsyBuffRemaining { get; private set; }
    public bool DryadWardActive => DryadWardBuffRemaining > 0f;
    public bool TipsyActive => TipsyBuffRemaining > 0f;

    /// <summary>Apply vanilla NPC buffs used by AI_007 (25 Tipsy, 165 Dryad's Blessing).</summary>
    public void ApplyTownBuff(int buffId, float seconds)
    {
        if (seconds <= 0f) return;
        switch (buffId)
        {
            case 25:
                TipsyBuffRemaining = Math.Max(TipsyBuffRemaining, seconds);
                break;
            case 165:
                DryadWardBuffRemaining =
                    Math.Max(DryadWardBuffRemaining, seconds);
                break;
        }
    }

    public void ApplyTownBuffForTest(int buffId, float seconds) =>
        ApplyTownBuff(buffId, seconds);

    internal void TickTownBuffTimers(float dt)
    {
        if (DryadWardBuffRemaining > 0f)
            DryadWardBuffRemaining = Math.Max(0f, DryadWardBuffRemaining - dt);
        if (TipsyBuffRemaining > 0f)
            TipsyBuffRemaining = Math.Max(0f, TipsyBuffRemaining - dt);
    }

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

    private static readonly Dictionary<string, string[]> AlternateNameKeys = new()
    {
        ["Guide"] = ["Town.GuideNames.Andrew", "Town.GuideNames.Asher", "Town.GuideNames.Bradley", "Town.GuideNames.Brandon", "Town.GuideNames.Brett", "Town.GuideNames.Brian", "Town.GuideNames.Cody", "Town.GuideNames.Cole", "Town.GuideNames.Colin", "Town.GuideNames.Connor"],
        ["Merchant"] = ["Town.MerchantNames.Alfred", "Town.MerchantNames.Barney", "Town.MerchantNames.Calvin", "Town.MerchantNames.Edmund", "Town.MerchantNames.Edwin", "Town.MerchantNames.Eugene", "Town.MerchantNames.Frank", "Town.MerchantNames.Frederick", "Town.MerchantNames.Gilbert", "Town.MerchantNames.Gus"],
        ["Nurse"] = ["Town.NurseNames.Caitlin", "Town.NurseNames.Abigail", "Town.NurseNames.Allison", "Town.NurseNames.Amy", "Town.NurseNames.Cathy", "Town.NurseNames.Claire", "Town.NurseNames.Emily", "Town.NurseNames.Emma", "Town.NurseNames.Hannah", "Town.NurseNames.Heather"],
        ["Demolitionist"] = ["Town.DemolitionistNames.Dolbere", "Town.DemolitionistNames.Bazdin", "Town.DemolitionistNames.Beldin", "Town.DemolitionistNames.Boften", "Town.DemolitionistNames.Darur", "Town.DemolitionistNames.Dias", "Town.DemolitionistNames.Dolgen", "Town.DemolitionistNames.Dolgrim"],
        ["ArmsDealer"] = ["Town.ArmsDealerNames.DeShawn", "Town.ArmsDealerNames.Andre", "Town.ArmsDealerNames.Brimst", "Town.ArmsDealerNames.Dante", "Town.ArmsDealerNames.Darius", "Town.ArmsDealerNames.Darnell", "Town.ArmsDealerNames.Darryl", "Town.ArmsDealerNames.Dominique"],
        ["Dryad"] = ["Town.DryadNames.Alalia", "Town.DryadNames.Alura", "Town.DryadNames.Ariella", "Town.DryadNames.Caelia", "Town.DryadNames.Calista", "Town.DryadNames.Celestia", "Town.DryadNames.Chryseis", "Town.DryadNames.Elysia"],
        ["GoblinTinkerer"] = ["Town.GoblinTinkererNames.Grodax", "Town.GoblinTinkererNames.Arback", "Town.GoblinTinkererNames.Dalek", "Town.GoblinTinkererNames.Darz", "Town.GoblinTinkererNames.Durnok", "Town.GoblinTinkererNames.Fjell", "Town.GoblinTinkererNames.Gnudar", "Town.GoblinTinkererNames.Grod"],
        ["Clothier"] = ["Town.ClothierNames.Sebastian", "Town.ClothierNames.Alfred", "Town.ClothierNames.Arthur", "Town.ClothierNames.Benjamin", "Town.ClothierNames.Cedric", "Town.ClothierNames.Cyril", "Town.ClothierNames.Edgar", "Town.ClothierNames.Edmund"],
        ["Mechanic"] = ["Town.MechanicNames.Nancy", "Town.MechanicNames.Amy", "Town.MechanicNames.Autumn", "Town.MechanicNames.Brooke", "Town.MechanicNames.Dawn", "Town.MechanicNames.Ella", "Town.MechanicNames.Ginger", "Town.MechanicNames.Kayla"],
        ["Wizard"] = ["Town.WizardNames.Dalamar", "Town.WizardNames.Albus", "Town.WizardNames.Arondon", "Town.WizardNames.Bertrand", "Town.WizardNames.Bram", "Town.WizardNames.Elric", "Town.WizardNames.Fizban", "Town.WizardNames.Gandalf"],
        ["Steampunker"] = ["Town.SteampunkerNames.Whitney", "Town.SteampunkerNames.Ada", "Town.SteampunkerNames.Ayesha", "Town.SteampunkerNames.Cora", "Town.SteampunkerNames.Harriet", "Town.SteampunkerNames.Isabella", "Town.SteampunkerNames.Lydia", "Town.SteampunkerNames.Selene"],
        ["Painter"] = ["Town.PainterNames.Jim", "Town.PainterNames.Bruno", "Town.PainterNames.Carlo", "Town.PainterNames.Darren", "Town.PainterNames.Enzo", "Town.PainterNames.Escher", "Town.PainterNames.Guido", "Town.PainterNames.Leonardo"],
        ["PartyGirl"] = ["Town.PartyGirlNames.Candy", "Town.PartyGirlNames.Amanda", "Town.PartyGirlNames.Bailey", "Town.PartyGirlNames.Bambi", "Town.PartyGirlNames.Bunny", "Town.PartyGirlNames.Cherry", "Town.PartyGirlNames.Dazzle", "Town.PartyGirlNames.Fantasia"],
        ["WitchDoctor"] = ["Town.WitchDoctorNames.Abibe", "Town.WitchDoctorNames.Izzy", "Town.WitchDoctorNames.Jamundi", "Town.WitchDoctorNames.Konah", "Town.WitchDoctorNames.Opobo", "Town.WitchDoctorNames.Uduak", "Town.WitchDoctorNames.Umanah", "Town.WitchDoctorNames.Zopah"],
        ["Pirate"] = ["Town.PirateNames.David", "Town.PirateNames.Blackbeard", "Town.PirateNames.Captain", "Town.PirateNames.Douglas", "Town.PirateNames.Ezekiel", "Town.PirateNames.George", "Town.PirateNames.Henry", "Town.PirateNames.Morgan"],
        ["Stylist"] = ["Town.StylistNames.Bri", "Town.StylistNames.Ann", "Town.StylistNames.Betsy", "Town.StylistNames.Charlotte", "Town.StylistNames.Chloe", "Town.StylistNames.Clara", "Town.StylistNames.Hazel", "Town.StylistNames.Iris"],
        ["DyeTrader"] = ["Town.DyeTraderNames.Abdosir", "Town.DyeTraderNames.Aharon", "Town.DyeTraderNames.Ahi", "Town.DyeTraderNames.Ahmose", "Town.DyeTraderNames.Akbar", "Town.DyeTraderNames.Amun", "Town.DyeTraderNames.Anees", "Town.DyeTraderNames.Baraq"],
        ["Angler"] = ["Town.AnglerNames.Bobby", "Town.AnglerNames.Bart", "Town.AnglerNames.Billy", "Town.AnglerNames.Charles", "Town.AnglerNames.Danny", "Town.AnglerNames.Grayson", "Town.AnglerNames.Ivan", "Town.AnglerNames.Jack"],
        ["TaxCollector"] = ["Town.TaxCollectorNames.McKinly", "Town.TaxCollectorNames.Agnew", "Town.TaxCollectorNames.Blaine", "Town.TaxCollectorNames.Carroll", "Town.TaxCollectorNames.Cecil", "Town.TaxCollectorNames.Chester", "Town.TaxCollectorNames.Dwight", "Town.TaxCollectorNames.Ernest"],
        ["Cyborg"] = ["Town.CyborgNames.Alpha", "Town.CyborgNames.Beta", "Town.CyborgNames.Delta", "Town.CyborgNames.Gamma", "Town.CyborgNames.Omega", "Town.CyborgNames.Sigma", "Town.CyborgNames.Theta", "Town.CyborgNames.Zeta"],
        ["BestiaryGirl"] = ["Town.BestiaryGirlNames.Name_1", "Town.BestiaryGirlNames.Name_2", "Town.BestiaryGirlNames.Name_3", "Town.BestiaryGirlNames.Name_4", "Town.BestiaryGirlNames.Name_5", "Town.BestiaryGirlNames.Name_6"],
        ["Golfer"] = ["Town.GolferNames.Name_1", "Town.GolferNames.Name_2", "Town.GolferNames.Name_3", "Town.GolferNames.Name_4", "Town.GolferNames.Name_5", "Town.GolferNames.Name_6"],
        ["Tavernkeep"] = ["Town.BartenderNames.Name_1", "Town.BartenderNames.Name_2", "Town.BartenderNames.Name_3", "Town.BartenderNames.Name_4", "Town.BartenderNames.Name_5", "Town.BartenderNames.Name_6"],
        ["Princess"] = ["Town.PrincessNames.Ai", "Town.PrincessNames.Alice", "Town.PrincessNames.Aurelia", "Town.PrincessNames.Belle", "Town.PrincessNames.Charlotte", "Town.PrincessNames.Eliza", "Town.PrincessNames.Faye", "Town.PrincessNames.Flora"],
        ["Truffle"] = ["Town.TruffleNames.Reishi", "Town.TruffleNames.Agaric", "Town.TruffleNames.Amanita", "Town.TruffleNames.Chanterelle", "Town.TruffleNames.Cremini", "Town.TruffleNames.Enoki", "Town.TruffleNames.Maitake", "Town.TruffleNames.Morel"],
    };

    private int ParseInstanceOrdinal()
    {
        if (string.IsNullOrEmpty(NpcId)) return 1;
        int hash = NpcId.IndexOf('#');
        if (hash > 0 && int.TryParse(NpcId[(hash + 1)..], out int n) && n > 1)
            return n;
        return 1;
    }

    public string GivenName
    {
        get
        {
            int ordinal = ParseInstanceOrdinal();
            if (ordinal > 1 && AlternateNameKeys.TryGetValue(TypeId, out var keys) && keys.Length > 1)
            {
                string key = keys[(ordinal - 1) % keys.Length];
                string translated = Tr(key);
                if (!string.IsNullOrEmpty(translated) && translated != key)
                    return translated;
            }
            string baseName = DefaultGivenName;
            return ordinal > 1 ? $"{baseName} #{ordinal}" : baseName;
        }
    }

    private string DefaultGivenName => TypeId switch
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
        "TownCat" => TranslateName(TownPetNameKey("TownCat", TownPetVariationIndex), "Zen"),
        "TownDog" => TranslateName(TownPetNameKey("TownDog", TownPetVariationIndex), "Penny"),
        "TownBunny" => TranslateName(TownPetNameKey("TownBunny", TownPetVariationIndex), "Bunnicula"),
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
        ConfigureAi007();
        ConfigureAi000();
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
        var packed = LocalAssets.Scene(path);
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

    private bool _terrainReady;

    public override void _PhysicsProcess(double delta)
    {
        // Vanilla NPC 37 vanishes once its owning Dungeon's Skeletron curse has been lifted.
        if (TypeId == "OldMan" && Player?.MainScene is { } main)
        {
            string siteKey = string.IsNullOrEmpty(BoundSiteKey)
                ? WorldSiteRegistry.PrimaryDungeonSiteKey
                : BoundSiteKey;
            if (main.IsDungeonCleared(siteKey))
            {
                QueueFree();
                return;
            }
        }
        if (_ai007ConfiguredType != TypeId)
        {
            ConfigureAi007();
            ConfigureAi000();
        }

        // Keep town NPCs from falling through unloaded voxel chunks during initial world
        // entry or while outside the player's collision bubble (mirrors Player.StartRunning).
        // Voxel collision streams in a 3D box around the viewer, so vertical distance must
        // be checked too: a player deep underground below a surface town still unloads the
        // surface floor even when XZ proximity is close.
        if (Player != null && GodotObject.IsInstanceValid(Player))
        {
            Vector3 toPlayer = GlobalPosition - Player.GlobalPosition;
            if (toPlayer.LengthSquared() > 32f * 32f)
            {
                _terrainReady = false;
                Velocity = Vector3.Zero;
                Update3dAnimation((float)delta);
                return;
            }
        }
        if (!_terrainReady)
        {
            if (IsOnFloor() || TestMove(GlobalTransform, Vector3.Down * 4f))
            {
                _terrainReady = true;
            }
            else
            {
                Velocity = Vector3.Zero;
                Update3dAnimation((float)delta);
                return;
            }
        }

        if (_ai007Active)
        {
            if (!TickEntityBaseStatus((float)delta)) return;
            AdvanceAi007Runtime((float)delta);
        }
        else
        {
            if (_ai000Active)
                AdvanceAi000((float)delta);
            base._PhysicsProcess(delta);
        }
        UpdateShimmer((float)delta);
        Update3dAnimation((float)delta);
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
        if (GetTree()?.CurrentScene is Main main)
        {
            // Vanilla NPC.checkDead townNPC branch: type 37 (Old Man) and 453 (Skeleton
            // Merchant) are excluded; bound NPCs are not townNPC yet and stay silent.
            bool announcesDeath = !BoundTownNpcSystem.IsBoundType(TypeId) &&
                TypeId is not ("OldMan" or "SkeletonMerchant" or "BartenderUnconscious" or
                    "BoundGoblin" or "BoundWizard" or "BoundMechanic" or "WebbedStylist" or
                    "SleepingAngler" or "GolferRescue");
            if (announcesDeath)
                VanillaChat.AnnounceTownNpcDeath(main, this);
            // Vanilla NPC.checkDead: night Clothier death while a player holds
            // ClothierVoodooDoll spawns Red Hat Skeletron (ai[3] = 1).
            if (TypeId == "Clothier" && main.IsNight &&
                main.Player?.Inventory.SelectedItem?.ItemId == "ClothierVoodooDoll" &&
                main.SpawnManager != null && !main.SpawnManager.AnySkeletronAlive())
                main.SpawnManager.SpawnRedHatSkeletron(GlobalPosition + Vector3.Up * 1.8f);
            if (main.SpawnManager != null)
            {
                int Next(int max) => max <= 1 ? 0 : GD.RandRange(0, max - 1);
                foreach (var (itemId, amount) in TownNpcDeathDrops.Roll(TypeId, GivenName, main.IsHardmode, Next))
                    main.SpawnManager.SpawnDroppedItem(itemId, amount, GlobalPosition);
            }
        }
        // Future: schedule respawn after a delay
        QueueFree();
    }
}
