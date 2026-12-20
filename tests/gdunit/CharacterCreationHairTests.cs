using System.Linq;
using GdUnit4;
using Godot;
using Terraria3D.entities.npcs;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>Regression for COM-CHARACTER-CREATION-HAIR-PICKER-BATCH.</summary>
[TestSuite]
public partial class CharacterCreationHairTests
{
    [TestCase]
    public void CharacterCreationExposesVanilla213BaseHairstylesWithHeadPreviews()
    {
        var baseList = StylistHairCatalog.BuildAvailableHairstyles(
            atStylist: false, atCharacterCreation: true,
            downedPlantera: true, downedMartians: true, downedMoonLord: true);
        AssertInt(baseList.Count).IsEqual(213);
        foreach (int unlocked in new[] { 123, 124, 125, 126, 127, 128, 129, 130, 131, 132, 133, 145, 162, 163, 164 })
        {
            AssertBool(baseList.Contains(unlocked))
                .OverrideFailureMessage($"character creation must not expose unlockable vanilla hair {unlocked}")
                .IsFalse();
            AssertBool(ResourceLoader.Exists($"res://resources/images/Player_Hair_{unlocked + 1}.png"))
                .OverrideFailureMessage($"unlockable sprite missing: {unlocked + 1}").IsTrue();
        }
        foreach (int vanillaId in baseList)
        {
            AssertBool(ResourceLoader.Exists($"res://resources/images/Player_Hair_{vanillaId + 1}.png"))
                .OverrideFailureMessage($"base hairstyle sprite missing: {vanillaId + 1}").IsTrue();
        }
        AssertInt(baseList.Distinct().Count()).IsEqual(213);
        AssertBool(baseList.All(id => id >= 0 && id < StylistHairCatalog.HairStyleCount)).IsTrue();

        var composite = PlayerAppearance.BuildCompositeFrame0(null, null, null,
            new CharacterStyle(HairStyle: 1, HairColor: Colors.Red));
        AssertBool(composite != null).IsTrue();
        if (composite != null)
        {
            var head = composite.GetRegion(new Rect2I(0, 0, 40, 44));
            AssertInt(head.GetWidth()).IsEqual(40);
            AssertInt(head.GetHeight()).IsEqual(44);
        }
    }
}
