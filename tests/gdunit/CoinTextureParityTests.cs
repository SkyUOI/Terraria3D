using GdUnit4;
using Godot;
using Terraria3D.items;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// UI-COIN-TEXTURE-VANILLA-PARITY:
/// Vanilla TextureAssets.Coin[0..3] vertical 8-frame strips from vanilla-resource:
/// Coin_0 12x112 (12x14 frame), Coin_1 12x128 (12x16), Coin_2 12x144 (12x18),
/// Coin_3 14x144 (14x18). ItemID 71..74 map Copper/Silver/Gold/Platinum to Coin_0..3.
/// </summary>
[TestSuite]
public partial class CoinTextureParityTests
{
    private static readonly Vector2[] StripSizes =
    [
        new(12, 112), new(12, 128), new(12, 144), new(14, 144),
    ];
    private static readonly Vector2[] FrameSizes =
    [
        new(12, 14), new(12, 16), new(12, 18), new(14, 18),
    ];
    private static readonly string[] CoinIds =
    [
        "CopperCoin", "SilverCoin", "GoldCoin", "PlatinumCoin",
    ];

    [TestCase]
    [RequireGodotRuntime]
    public void CoinStripsAndIconCropsMatchVanillaFrames()
    {
        for (int i = 0; i < 4; i++)
        {
            string path = $"res://resources/images/Coin_{i}.png";
            AssertBool(ResourceLoader.Exists(path)).OverrideFailureMessage($"Missing {path}").IsTrue();
            var strip = LocalAssets.Image($"Coin_{i}");
            AssertObject(strip).OverrideFailureMessage($"Missing Coin_{i} texture").IsNotNull();
            if (strip != null)
                AssertBool(strip.GetSize() == StripSizes[i])
                    .OverrideFailureMessage($"Coin_{i} strip size {strip.GetSize()} != {StripSizes[i]}").IsTrue();
            var icon = ItemIcons.CoinIcon(i, 0);
            AssertObject(icon).OverrideFailureMessage($"Missing CoinIcon({i})").IsNotNull();
            if (icon != null)
                AssertBool(icon.GetSize() == FrameSizes[i])
                    .OverrideFailureMessage($"CoinIcon({i}) frame {icon.GetSize()} != {FrameSizes[i]}").IsTrue();
            var lastFrame = ItemIcons.CoinIcon(i, 7);
            AssertObject(lastFrame).OverrideFailureMessage($"Missing CoinIcon({i},7)").IsNotNull();
            if (lastFrame != null)
                AssertBool(lastFrame.GetSize() == FrameSizes[i]).IsTrue();
            var itemIcon = ItemIcons.Icon(CoinIds[i]);
            AssertObject(itemIcon).OverrideFailureMessage($"ItemIcons.Icon({CoinIds[i]}) null").IsNotNull();
            if (itemIcon != null)
                AssertBool(itemIcon.GetSize() == FrameSizes[i])
                    .OverrideFailureMessage($"{CoinIds[i]} icon {itemIcon.GetSize()} != {FrameSizes[i]}").IsTrue();
        }
        AssertObject(ItemIcons.CoinIcon(-1, 0)).IsNull();
        AssertObject(ItemIcons.CoinIcon(4, 0)).IsNull();
    }
}
