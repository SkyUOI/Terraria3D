using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// COM-22 Betsy pet (vanilla Item 4817 DD2BetsyPetItem, Buff 304 DD2BetsyPet,
/// Projectile 901 "Itsy Betsy"): a 12-frame 58x46-per-frame sheet hovering beside
/// the player when Betsy's Egg is carried or placed in the pet slot.
/// </summary>
public partial class SpecialEquipmentController
{
    private Hd2dSprite? _betsyPetSprite;

    public bool BetsyPetVisible => _betsyPetSprite != null && _betsyPetSprite.Visible;
    public string BetsyPetSpriteName => _betsyPetSprite?.SpriteName ?? string.Empty;
    public int BetsyPetFrameCount => _betsyPetSprite?.TotalFrames ?? 12;
    public int BetsyPetFrame { get; private set; }

    private void SetupBetsyPet()
    {
        // Projectile_901 is a 58x552 vertical sheet: 12 frames of 58x46
        // (Main.projFrames[901] = 12).
        _betsyPetSprite = new Hd2dSprite
        {
            Name = "BetsyPet",
            SpriteName = "Projectile_901",
            TotalFrames = 12,
            SheetColumns = 1,
            SheetRows = 12,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = 0,
            AnimationFps = 10f,
            PixelWorldSize = 0.032f,
            BottomOffsetY = -46f * 0.032f * 0.5f,
            AlwaysAnimate = false,
            Visible = false,
        };
        AddChild(_betsyPetSprite);
    }

    private void UpdateBetsyPet(float dt)
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        UpdateMoonEventCompanion(dt, _betsyPetSprite, "DD2BetsyPetItem", 2.4f, 1.75f, 1.15f,
            1.15f, 10f, 12, frame => { BetsyPetFrame = frame; return true; });
    }
}
