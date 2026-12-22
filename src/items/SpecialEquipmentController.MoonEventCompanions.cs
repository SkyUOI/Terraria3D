using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// COM-19 Pumpkin/Frost Moon companions and mounts (vanilla 1.4.8.5):
/// - Six pets with authentic projectile frames: Pumpking Pet (896, 16f), Everscream Pet
///   (897, 11f), Ice Queen Pet (898, 16f), Cursed Sapling (324, 10f), Baby Grinch (353, 14f)
///   and Spider Egg (313, 12f).
/// - Four mounts: Witch Broom (Extra_113, 6 frames, 320-tick hover), Reindeer Bells
///   (Rudolph_1, 12 frames, 160-tick flight), Spooky Wood (Extra_167, 8 frames) and
///   Santank (Extra_168, 27 frames). All support toggling with the mount hotkey/select and
///   preserve the player's mount slot while switching loadouts.
/// </summary>
public partial class SpecialEquipmentController
{
    public const float ReindeerFlightMaxTicks = 160f;

    private float _moonCompanionClock;

    // Pets
    private Hd2dSprite? _pumpkingPetSprite;
    private Hd2dSprite? _everscreamPetSprite;
    private Hd2dSprite? _iceQueenPetSprite;
    private Hd2dSprite? _cursedSaplingPetSprite;
    private Hd2dSprite? _babyGrinchPetSprite;
    private Hd2dSprite? _spiderPetSprite;

    public bool PumpkingPetVisible => _pumpkingPetSprite != null && _pumpkingPetSprite.Visible;
    public string PumpkingPetSpriteName => _pumpkingPetSprite?.SpriteName ?? string.Empty;
    public int PumpkingPetFrameCount => _pumpkingPetSprite?.TotalFrames ?? 16;
    public int PumpkingPetFrame { get; private set; }

    public bool EverscreamPetVisible => _everscreamPetSprite != null && _everscreamPetSprite.Visible;
    public string EverscreamPetSpriteName => _everscreamPetSprite?.SpriteName ?? string.Empty;
    public int EverscreamPetFrameCount => _everscreamPetSprite?.TotalFrames ?? 11;
    public int EverscreamPetFrame { get; private set; }

    public bool IceQueenPetVisible => _iceQueenPetSprite != null && _iceQueenPetSprite.Visible;
    public string IceQueenPetSpriteName => _iceQueenPetSprite?.SpriteName ?? string.Empty;
    public int IceQueenPetFrameCount => _iceQueenPetSprite?.TotalFrames ?? 16;
    public int IceQueenPetFrame { get; private set; }

    public bool CursedSaplingPetVisible => _cursedSaplingPetSprite != null && _cursedSaplingPetSprite.Visible;
    public string CursedSaplingPetSpriteName => _cursedSaplingPetSprite?.SpriteName ?? string.Empty;
    public int CursedSaplingPetFrameCount => _cursedSaplingPetSprite?.TotalFrames ?? 10;
    public int CursedSaplingPetFrame { get; private set; }

    public bool BabyGrinchPetVisible => _babyGrinchPetSprite != null && _babyGrinchPetSprite.Visible;
    public string BabyGrinchPetSpriteName => _babyGrinchPetSprite?.SpriteName ?? string.Empty;
    public int BabyGrinchPetFrameCount => _babyGrinchPetSprite?.TotalFrames ?? 14;
    public int BabyGrinchPetFrame { get; private set; }

    public bool SpiderPetVisible => _spiderPetSprite != null && _spiderPetSprite.Visible;
    public string SpiderPetSpriteName => _spiderPetSprite?.SpriteName ?? string.Empty;
    public int SpiderPetFrameCount => _spiderPetSprite?.TotalFrames ?? 12;
    public int SpiderPetFrame { get; private set; }

    // Mounts
    private Hd2dSprite? _witchBroomMountSprite;
    private Hd2dSprite? _witchBroomTrinketSprite;
    private Hd2dSprite? _reindeerMountSprite;
    private Hd2dSprite? _reindeerMountFrontSprite;
    private Hd2dSprite? _reindeerMountNoseSprite;
    private Hd2dSprite? _spookyWoodMountSprite;
    private Hd2dSprite? _santankMountSprite;

    public bool IsWitchBroomMount => IsMounted && ActiveMountKind == "WitchBroom";
    public bool IsReindeerMount => IsMounted && ActiveMountKind == "Reindeer";
    public bool IsSpookyWoodMount => IsMounted && ActiveMountKind == "SpookyWood";
    public bool IsSantankMount => IsMounted && ActiveMountKind == "Santank";

    public bool WitchBroomMountVisible => _witchBroomMountSprite != null && _witchBroomMountSprite.Visible;
    public string WitchBroomMountSpriteName => _witchBroomMountSprite?.SpriteName ?? string.Empty;
    public int WitchBroomMountFrameCount => _witchBroomMountSprite?.TotalFrames ?? 6;
    public bool WitchBroomTrinketVisible => _witchBroomTrinketSprite != null && _witchBroomTrinketSprite.Visible;
    public string WitchBroomTrinketSpriteName => _witchBroomTrinketSprite?.SpriteName ?? string.Empty;

    public bool ReindeerMountVisible => _reindeerMountSprite != null && _reindeerMountSprite.Visible;
    public string ReindeerMountSpriteName => _reindeerMountSprite?.SpriteName ?? string.Empty;
    public string ReindeerMountFrontSpriteName => _reindeerMountFrontSprite?.SpriteName ?? string.Empty;
    public string ReindeerMountExtraSpriteName => _reindeerMountNoseSprite?.SpriteName ?? string.Empty;
    public int ReindeerMountFrameCount => _reindeerMountSprite?.TotalFrames ?? 12;

    public bool SpookyWoodMountVisible => _spookyWoodMountSprite != null && _spookyWoodMountSprite.Visible;
    public string SpookyWoodMountSpriteName => _spookyWoodMountSprite?.SpriteName ?? string.Empty;
    public int SpookyWoodMountFrameCount => _spookyWoodMountSprite?.TotalFrames ?? 8;

    public bool SantankMountVisible => _santankMountSprite != null && _santankMountSprite.Visible;
    public string SantankMountSpriteName => _santankMountSprite?.SpriteName ?? string.Empty;
    public int SantankMountFrameCount => _santankMountSprite?.TotalFrames ?? 27;

    private static Hd2dSprite CreateMoonPetSprite(string name, string spriteName, int frames,
        float frameHeightPx, bool visible = false)
    {
        return new Hd2dSprite
        {
            Name = name,
            SpriteName = spriteName,
            TotalFrames = frames,
            SheetColumns = 1,
            SheetRows = frames,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = 0,
            AnimationFps = 10f,
            PixelWorldSize = 0.032f,
            BottomOffsetY = -frameHeightPx * 0.032f * 0.5f,
            AlwaysAnimate = false,
            Visible = visible,
        };
    }

    private static Hd2dSprite CreateMoonMountSprite(string name, string spriteName, int frames,
        float frameHeightPx, float fps)
    {
        return new Hd2dSprite
        {
            Name = name,
            SpriteName = spriteName,
            TotalFrames = frames,
            SheetColumns = 1,
            SheetRows = frames,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = frames,
            AnimationFps = fps,
            PixelWorldSize = 0.032f,
            BottomOffsetY = -frameHeightPx * 0.032f * 0.5f,
            AlwaysAnimate = true,
            Visible = false,
        };
    }

    private void SetupMoonEventCompanions()
    {
        // Vanilla Projectile 896 / 897 / 898 / 324 / 353 / 313 sprite sheets.
        _pumpkingPetSprite = CreateMoonPetSprite("PumpkingPet", "Projectile_896", 16, 52f);
        AddChild(_pumpkingPetSprite);
        _everscreamPetSprite = CreateMoonPetSprite("EverscreamPet", "Projectile_897", 11, 62f);
        AddChild(_everscreamPetSprite);
        _iceQueenPetSprite = CreateMoonPetSprite("IceQueenPet", "Projectile_898", 16, 64f);
        AddChild(_iceQueenPetSprite);
        _cursedSaplingPetSprite = CreateMoonPetSprite("CursedSaplingPet", "Projectile_324", 10, 64f);
        AddChild(_cursedSaplingPetSprite);
        _babyGrinchPetSprite = CreateMoonPetSprite("BabyGrinchPet", "Projectile_353", 14, 68f);
        AddChild(_babyGrinchPetSprite);
        _spiderPetSprite = CreateMoonPetSprite("SpiderEggPet", "Projectile_313", 12, 54f);
        AddChild(_spiderPetSprite);

        // Mounts: Extra_113 (Witch Broom 23), Rudolph_1 (Rudolph 0), Extra_167 (Spooky Wood 45),
        // Extra_168 (Santank 46). Total frames and sizes from Mount.Initialize + sheet dimensions.
        _witchBroomMountSprite = CreateMoonMountSprite("WitchBroomMount", "Extra_113", 6, 32f, 7.5f);
        AddChild(_witchBroomMountSprite);
        _witchBroomTrinketSprite = CreateMoonMountSprite("WitchBroomTrinket", "Extra_114", 1, 18f, 8f);
        if (_witchBroomTrinketSprite != null)
        {
            _witchBroomTrinketSprite.WalkFrameCount = 0;
            _witchBroomTrinketSprite.AlwaysAnimate = false;
            _witchBroomTrinketSprite.Visible = false;
            AddChild(_witchBroomTrinketSprite);
        }
        // Rudolph is drawn as three aligned vanilla layers: Rudolph_0 back body,
        // Rudolph_1 front head/harness and Rudolph_2 red nose pixels.
        _reindeerMountSprite = CreateMoonMountSprite("ReindeerMount", "Rudolph_0", 12, 84f, 10f);
        AddChild(_reindeerMountSprite);
        _reindeerMountFrontSprite = CreateMoonMountSprite("ReindeerMountFront", "Rudolph_1", 12, 84f, 10f);
        AddChild(_reindeerMountFrontSprite);
        _reindeerMountNoseSprite = CreateMoonMountSprite("ReindeerMountNose", "Rudolph_2", 12, 84f, 10f);
        AddChild(_reindeerMountNoseSprite);
        _spookyWoodMountSprite = CreateMoonMountSprite("SpookyWoodMount", "Extra_167", 8, 74f, 8f);
        AddChild(_spookyWoodMountSprite);
        _santankMountSprite = CreateMoonMountSprite("SantankMount", "Extra_168", 27, 48f, 8f);
        AddChild(_santankMountSprite);
    }

    public static string ResolveMoonEventMountKind(string selectedId, string mountSlotId)
    {
        if (mountSlotId == "WitchBroom" || selectedId == "WitchBroom") return "WitchBroom";
        if (mountSlotId == "ReindeerBells" || selectedId == "ReindeerBells") return "Reindeer";
        if (mountSlotId == "SpookyWoodMountItem" || selectedId == "SpookyWoodMountItem") return "SpookyWood";
        if (mountSlotId == "SantankMountItem" || selectedId == "SantankMountItem") return "Santank";
        return string.Empty;
    }

    private string ResolveMoonEventMountKindFromEquipment(string selectedId, string mountSlotId)
    {
        string direct = ResolveMoonEventMountKind(selectedId, mountSlotId);
        if (!string.IsNullOrEmpty(direct)) return direct;
        if (Player == null) return string.Empty;
        var eq = Player.Equipment;
        if (eq.HasAccessory("WitchBroom")) return "WitchBroom";
        if (eq.HasAccessory("ReindeerBells")) return "Reindeer";
        if (eq.HasAccessory("SpookyWoodMountItem")) return "SpookyWood";
        if (eq.HasAccessory("SantankMountItem")) return "Santank";
        if (Player.Inventory.HasItem("WitchBroom", 1)) return "WitchBroom";
        if (Player.Inventory.HasItem("ReindeerBells", 1)) return "Reindeer";
        if (Player.Inventory.HasItem("SpookyWoodMountItem", 1)) return "SpookyWood";
        if (Player.Inventory.HasItem("SantankMountItem", 1)) return "Santank";
        return string.Empty;
    }

    public static bool IsMoonEventMountKind(string kind) =>
        kind is "WitchBroom" or "Reindeer" or "SpookyWood" or "Santank";

    private void UpdateMoonEventCompanion(float dt, Hd2dSprite? sprite, string itemId,
        float phase, float radius, float height, float orbitSpeed, float animFps, int frameCount,
        System.Func<int, bool> setFrame)
    {
        if (sprite == null) return;
        bool has = HasItemOrEquip(Player.Equipment.Pet, itemId) ||
            Player.Inventory.HasItem(itemId, 1);
        bool justShown = has && !sprite.Visible;
        sprite.Visible = has;
        if (!has)
        {
            setFrame(0);
            sprite.ShowFrame(0);
            return;
        }
        float t = _moonCompanionClock * orbitSpeed + phase;
        Vector3 target = Player.GlobalPosition + new Vector3(
            Mathf.Cos(t) * radius,
            height + Mathf.Sin(_moonCompanionClock * 2.1f + phase) * 0.14f,
            Mathf.Sin(t) * radius);
        if (justShown || sprite.GlobalPosition.DistanceSquaredTo(target) > 400f)
            sprite.GlobalPosition = target;
        else
            sprite.GlobalPosition = sprite.GlobalPosition.Lerp(target, 1f - Mathf.Exp(-dt * 4.8f));
        int frame = frameCount <= 1 ? 0 :
            Mathf.Abs((int)(_moonCompanionClock * animFps + phase * 2.7f)) % frameCount;
        setFrame(frame);
        sprite.ShowFrame(frame);
    }

    private void UpdateMoonEventCompanions(float dt)
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        _moonCompanionClock += dt;

        UpdateMoonEventCompanion(dt, _pumpkingPetSprite, "PumpkingPetItem", 0.2f, 1.55f, 1.05f,
            1.25f, 12f, 16, frame => { PumpkingPetFrame = frame; return true; });
        UpdateMoonEventCompanion(dt, _everscreamPetSprite, "EverscreamPetItem", 1.5f, 1.65f, 1.25f,
            1.18f, 11f, 11, frame => { EverscreamPetFrame = frame; return true; });
        UpdateMoonEventCompanion(dt, _iceQueenPetSprite, "IceQueenPetItem", 2.9f, 1.7f, 1.5f,
            1.12f, 14f, 16, frame => { IceQueenPetFrame = frame; return true; });
        UpdateMoonEventCompanion(dt, _cursedSaplingPetSprite, "CursedSapling", 4.0f, 1.45f, 0.9f,
            1.3f, 10f, 10, frame => { CursedSaplingPetFrame = frame; return true; });
        UpdateMoonEventCompanion(dt, _babyGrinchPetSprite, "BabyGrinchMischiefWhistle", 5.1f, 1.6f, 0.95f,
            1.22f, 11f, 14, frame => { BabyGrinchPetFrame = frame; return true; });
        UpdateMoonEventCompanion(dt, _spiderPetSprite, "SpiderEgg", 0.8f, 1.35f, 0.72f,
            1.55f, 14f, 12, frame => { SpiderPetFrame = frame; return true; });

        ApplyMoonEventMountVisuals();
    }

    private void ApplyMoonEventMountVisuals()
    {
        bool broom = IsWitchBroomMount;
        bool reindeer = IsReindeerMount;
        bool spooky = IsSpookyWoodMount;
        bool santank = IsSantankMount;
        if (broom || reindeer || spooky || santank)
        {
            if (_slimeMountMesh != null) _slimeMountMesh.Visible = false;
        }
        if (_witchBroomMountSprite != null) _witchBroomMountSprite.Visible = broom;
        if (_witchBroomTrinketSprite != null) _witchBroomTrinketSprite.Visible = broom;
        if (_reindeerMountSprite != null) _reindeerMountSprite.Visible = reindeer;
        if (_reindeerMountFrontSprite != null) _reindeerMountFrontSprite.Visible = reindeer;
        if (_reindeerMountNoseSprite != null) _reindeerMountNoseSprite.Visible = reindeer;
        if (_spookyWoodMountSprite != null) _spookyWoodMountSprite.Visible = spooky;
        if (_santankMountSprite != null) _santankMountSprite.Visible = santank;
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        Vector3 p = Player.GlobalPosition;
        if (broom)
        {
            if (_witchBroomMountSprite != null)
                _witchBroomMountSprite.GlobalPosition = MountSpritePosition(p, 32f, 0.05f);
            if (_witchBroomTrinketSprite != null)
                _witchBroomTrinketSprite.GlobalPosition = MountSpritePosition(p, 18f, 0.05f) + Vector3.Right * 0.58f;
        }
        if (reindeer)
        {
            Vector3 reindeerPos = MountSpritePosition(p, 84f, 0.08f);
            if (_reindeerMountSprite != null) _reindeerMountSprite.GlobalPosition = reindeerPos;
            if (_reindeerMountFrontSprite != null) _reindeerMountFrontSprite.GlobalPosition = reindeerPos;
            if (_reindeerMountNoseSprite != null)
                _reindeerMountNoseSprite.GlobalPosition = reindeerPos + Vector3.Back * 0.01f;
        }
        if (spooky && _spookyWoodMountSprite != null)
            _spookyWoodMountSprite.GlobalPosition = MountSpritePosition(p, 74f, 0.08f);
        if (santank && _santankMountSprite != null)
            _santankMountSprite.GlobalPosition = MountSpritePosition(p, 48f, 0.07f);
    }
}
