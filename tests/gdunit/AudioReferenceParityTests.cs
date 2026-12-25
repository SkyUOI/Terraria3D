using GdUnit4;
using Godot;
using Terraria3D;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// AUDIO-SFX-PATH-TYPO-FIX-AND-CULTIST-SOUND:
/// Bombs/Dynamite (Item_14), Purification Powder (Item_16), pylon teleport
/// (Item_6) and Lunatic Cultist ritual (Item_123) must resolve imported
/// vanilla WAV assets; legacy unnormalized typo names must stay absent.
/// </summary>
[TestSuite]
public partial class AudioReferenceParityTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void FixedVanillaSfxReferencesResolveImportedWavs()
    {
        foreach (string name in new[] { "Item_14", "Item_16", "Item_6", "Item_123" })
        {
            string path = $"res://resources/sounds/{name}.wav";
            AssertBool(ResourceLoader.Exists(path)).OverrideFailureMessage($"Missing {path}").IsTrue();
            AssertObject(LocalAssets.Sound(name)).OverrideFailureMessage($"Failed loading {name}").IsNotNull();
        }

        foreach (string typo in new[] { "Item14", "Item16", "Item6" })
        {
            AssertBool(!ResourceLoader.Exists($"res://resources/sounds/{typo}.wav"))
                .OverrideFailureMessage($"Legacy typo sound {typo}.wav should not exist").IsTrue();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void Item14IsBombExplosionAndItem123IsCultistRitualSource()
    {
        var item123 = LocalAssets.Sound("Item_123");
        AssertObject(item123).OverrideFailureMessage("Missing cultist Item_123 sound").IsNotNull();
        if (item123 != null)
        {
            // Vanilla Item_123.wav is ~404 KB and must be the full imported asset, not an empty placeholder.
            AssertBool(item123.GetLength() > 0.5f)
                .OverrideFailureMessage($"Item_123 length {item123.GetLength()} seems truncated").IsTrue();
        }
        var item14 = LocalAssets.Sound("Item_14");
        AssertObject(item14).OverrideFailureMessage("Missing bomb Item_14 sound").IsNotNull();
        if (item14 != null)
            AssertBool(item14.GetLength() > 0.1f).IsTrue();
    }
}
