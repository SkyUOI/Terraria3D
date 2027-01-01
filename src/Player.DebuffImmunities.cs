using System;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 Player.UpdateEquips buffImmune accessory flags + UpdateBuffs removal:
/// - Adhesive Bandage 885: Bleeding (30)
/// - Armor Polish 886: Broken Armor (36)
/// - Bezoar 887: Poisoned (20)
/// - Blindfold 888: Darkness (22)
/// - Fast Clock 889: Slow (32)
/// - Megaphone 890: Silenced (35)
/// - Nazar 891: Cursed (23)
/// - Vitamins 892: Weak (33)
/// - Trifold Map 893: Confused (31)
/// - Pocket Mirror 3781: Stoned (156)
/// - Armor Bracing 901: Weak + Broken Armor
/// - Medicated Bandage 902: Bleeding + Poisoned
/// - The Plan 903: Slow + Confused
/// - Countercurse Mantra 904: Silenced + Cursed
/// - Reflective Shades 5354: Darkness + Stoned
/// - Ankh Charm 1612: all ten above
/// - Ankh Shield 1613: all ten above + Chilled (46)
/// Obsidian Skin (buff 1) also blocks On Fire!/Hellfire/Burning (24/323/67).
/// </summary>
public partial class Player
{
    public bool HasAnkhCharmImmunities => Equipment.HasAccessory("AnkhCharm") ||
        Equipment.HasAccessory("AnkhShield");

    public bool IsImmuneToBuff(string buffId)
    {
        if (string.IsNullOrEmpty(buffId)) return false;
        if (Buffs.HasBuff("ObsidianSkin") && buffId is "OnFire" or "OnFire3" or "Burning")
            return true;
        if (Equipment.HasMoltenSet && buffId == "OnFire")
            return true;
        if (buffId == "Chilled")
            return Equipment.HasAccessory("AnkhShield");
        if (HasAnkhCharmImmunities)
        {
            return buffId is "Bleeding" or "BrokenArmor" or "Poisoned" or "Darkness" or
                "Slow" or "Silenced" or "Cursed" or "Weak" or "Confused" or "Stoned";
        }
        return buffId switch
        {
            "Bleeding" => Equipment.HasAccessory("AdhesiveBandage") ||
                Equipment.HasAccessory("MedicatedBandage"),
            "BrokenArmor" => Equipment.HasAccessory("ArmorPolish") ||
                Equipment.HasAccessory("ArmorBracing"),
            "Poisoned" => Equipment.HasAccessory("Bezoar") ||
                Equipment.HasAccessory("MedicatedBandage"),
            "Darkness" => Equipment.HasAccessory("Blindfold") ||
                Equipment.HasAccessory("ReflectiveShades"),
            "Slow" => Equipment.HasAccessory("FastClock") ||
                Equipment.HasAccessory("ThePlan"),
            "Silenced" => Equipment.HasAccessory("Megaphone") ||
                Equipment.HasAccessory("CountercurseMantra"),
            "Cursed" => Equipment.HasAccessory("Nazar") ||
                Equipment.HasAccessory("CountercurseMantra"),
            "Weak" => Equipment.HasAccessory("Vitamins") ||
                Equipment.HasAccessory("ArmorBracing"),
            "Confused" => Equipment.HasAccessory("TrifoldMap") ||
                Equipment.HasAccessory("ThePlan"),
            "Stoned" => Equipment.HasAccessory("PocketMirror") ||
                Equipment.HasAccessory("ReflectiveShades"),
            _ => false,
        };
    }

    /// <summary>Vanilla UpdateBuffs: remove active buffs that become buffImmune.</summary>
    private void TickDebuffImmunities()
    {
        for (int i = Buffs.ActiveBuffs.Count - 1; i >= 0; i--)
        {
            string id = Buffs.ActiveBuffs[i].BuffId;
            if (IsImmuneToBuff(id))
                Buffs.RemoveBuff(id);
        }
    }

    public void ApplyDebuffImmunityCleanupForTest() => TickDebuffImmunities();

    /// <summary>Test hook: call BuffManager.ApplyBuff directly to verify OwnerPlayer buffImmune.</summary>
    public void ApplyBuffViaManagerForTest(string buffId, float duration) =>
        Buffs.ApplyBuff(buffId, duration, log: false);
}
