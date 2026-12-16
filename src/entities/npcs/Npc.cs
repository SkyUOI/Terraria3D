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
        "Tavernkeep" => Tr("Town.BartenderNames.Name_1"),
        _ => TypeId,
    };

    // New town NPCs reuse the Guide template scene and override the vanilla sprite sheet here.
    private static readonly Dictionary<string, (string Sprite, int Frames)> TownSpriteOverrides = new()
    {
        ["ArmsDealer"] = ("NPC_19", 25),
        ["Dryad"] = ("NPC_20", 21),
        ["Demolitionist"] = ("NPC_38", 25),
        ["DyeTrader"] = ("NPC_207", 25),
        ["Tavernkeep"] = ("NPC_550", 25),
    };

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("npc");
        if (HomePosition == Vector3.Zero)
            HomePosition = GlobalPosition;
        if (TownSpriteOverrides.TryGetValue(TypeId, out var visual))
        {
            var sprite = GetNodeOrNull<Hd2dSprite>("Hd2dSprite");
            if (sprite != null)
            {
                sprite.SpriteName = visual.Sprite;
                sprite.TotalFrames = visual.Frames;
                sprite.IdleFrame = 0;
                sprite.WalkStartFrame = 1;
                sprite.WalkFrameCount = 15;
                sprite.AnimationFps = 12f;
                sprite.PixelWorldSize = TypeId == "DyeTrader" ? 0.036f : 0.041f;
                sprite.BottomOffsetY = -0.95f;
                sprite.Rebuild();
            }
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
