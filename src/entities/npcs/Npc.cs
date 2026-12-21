using System;
using System.Collections.Generic;
using Godot;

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

    private Node3D? _model3d;
    private Node3D? _armL;
    private Node3D? _armR;
    private Node3D? _legL;
    private Node3D? _legR;
    private float _walkPhase;
    private string _loaded3dType = string.Empty;

    public string GivenName => TypeId switch
    {
        "Guide" => Tr("Town.GuideNames.Kevin"),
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
        "Painter" => Tr("Town.PainterNames.Marco"),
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
            TryAttach3dModel(sprite);
            return;
        }
        if (sprite != null)
        {
            sprite.SpriteName = visual.Sprite;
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
        Update3dAnimation((float)delta);
        // Vanilla NPC 37 vanishes once Skeletron (boss 3) has been defeated.
        if (TypeId == "OldMan" && Player?.MainScene?.IsBossDefeated("Skeletron") == true)
            QueueFree();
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
        // Future: schedule respawn after a delay
        QueueFree();
    }
}
