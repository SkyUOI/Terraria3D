using GdUnit4;
using Godot;
using Terraria3D.entities.npcs;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>Regression for COM-TOWN-DRYAD-STARDEW-ANIMATION-BATCH.</summary>
[TestSuite]
public partial class DryadStardewAnimationTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void VanillaDryadJojaTimelinePortalFramesAndAssets()
    {
        // NPC.cs ai[0] == 24f: 480 ticks; frames 19/20 every 6 ticks until 240, then idle 0.
        AssertInt(DryadStardewAnimation.DurationTicks).IsEqual(480);
        AssertInt(DryadStardewAnimation.FrameSwapStopTick).IsEqual(240);
        AssertInt(DryadStardewAnimation.DanceFrameA).IsEqual(19);
        AssertInt(DryadStardewAnimation.DanceFrameB).IsEqual(20);
        AssertInt(DryadStardewAnimation.DryadFrameAtTick(0)).IsEqual(19);
        AssertInt(DryadStardewAnimation.DryadFrameAtTick(5)).IsEqual(19);
        AssertInt(DryadStardewAnimation.DryadFrameAtTick(6)).IsEqual(20);
        AssertInt(DryadStardewAnimation.DryadFrameAtTick(11)).IsEqual(20);
        AssertInt(DryadStardewAnimation.DryadFrameAtTick(12)).IsEqual(19);
        AssertInt(DryadStardewAnimation.DryadFrameAtTick(239)).IsEqual(20);
        AssertInt(DryadStardewAnimation.DryadFrameAtTick(240)).IsEqual(0);
        AssertInt(DryadStardewAnimation.DryadFrameAtTick(480)).IsEqual(0);
        AssertInt(DryadStardewAnimation.Emote87Tick).IsEqual(60);
        AssertInt(DryadStardewAnimation.Emote87Duration).IsEqual(60);
        AssertInt(DryadStardewAnimation.Emote3Tick).IsEqual(150);
        AssertInt(DryadStardewAnimation.Emote3Duration).IsEqual(90);

        // Projectile 995 AI_192 + StardewValleyAnimation timeline.
        AssertInt(StardewValleyPortalAnimation.LifetimeTicks).IsEqual(650);
        AssertInt(StardewValleyPortalAnimation.AppearStartTick).IsEqual(128);
        AssertInt(StardewValleyPortalAnimation.DisappearTick).IsEqual(548);
        AssertInt(StardewValleyPortalAnimation.ItemSpawnTick).IsEqual(650);
        AssertFloat(StardewValleyPortalAnimation.PortalScaleAtTick(127)).IsEqual(-1f);
        AssertFloat(StardewValleyPortalAnimation.PortalScaleAtTick(128)).IsEqual(0f);
        float midGrow = StardewValleyPortalAnimation.PortalScaleAtTick(158);
        AssertBool(Mathf.Abs(midGrow - 0.8660254f) < 0.002f)
            .OverrideFailureMessage($"OutCircleScale mid grow mismatch: {midGrow}").IsTrue();
        AssertFloat(StardewValleyPortalAnimation.PortalScaleAtTick(188)).IsEqual(1f);
        AssertFloat(StardewValleyPortalAnimation.PortalScaleAtTick(488)).IsEqual(1f);
        float midShrink = StardewValleyPortalAnimation.PortalScaleAtTick(518);
        AssertBool(Mathf.Abs(midShrink - (1f - 0.8660254f)) < 0.002f)
            .OverrideFailureMessage($"OutCircleScale mid shrink mismatch: {midShrink}").IsTrue();
        AssertFloat(StardewValleyPortalAnimation.PortalScaleAtTick(548)).IsEqual(0f);
        AssertFloat(StardewValleyPortalAnimation.PortalScaleAtTick(549)).IsEqual(-1f);
        AssertInt(StardewValleyPortalAnimation.StarFrameAtTick(127)).IsEqual(0);
        AssertInt(StardewValleyPortalAnimation.StarFrameAtTick(128)).IsEqual(0);
        AssertInt(StardewValleyPortalAnimation.StarFrameAtTick(132)).IsEqual(1);
        AssertInt(StardewValleyPortalAnimation.StarFrameAtTick(156)).IsEqual(7);
        AssertInt(StardewValleyPortalAnimation.StarFrameAtTick(160)).IsEqual(0);

        foreach (string path in new[]
        {
            "res://resources/images/Extra_247.png",
            "res://resources/images/Extra_249.png",
            "res://resources/images/Extra_48.png",
            "res://resources/images/NPC_20.png",
            "res://resources/images/Item_5276.png",
        })
        {
            AssertBool(ResourceLoader.Exists(path))
                .OverrideFailureMessage($"missing Dryad Stardew animation asset: {path}").IsTrue();
        }
        ModLoader.Initialize();
        AssertBool(ModLoader.Content.Items.ContainsKey(DryadStardewSystem.ColaItemId))
            .OverrideFailureMessage("JojaCola must be registered").IsTrue();
        AssertBool(ModLoader.Content.Items.ContainsKey(StardewValleyPortalAnimation.RewardItemId))
            .OverrideFailureMessage("JunimoPetItem reward must be registered").IsTrue();

        // Extra_48 8x39 sheet composite: 34x28 bubble cell with border + emote overlay.
        var emote87 = DryadStardewAnimation.GetEmoteTexture(87, 0, blinkBorderOnly: false);
        AssertObject(emote87).IsNotNull();
        AssertInt(emote87!.GetWidth()).IsEqual(34);
        AssertInt(emote87.GetHeight()).IsEqual(28);
        var blink = DryadStardewAnimation.GetEmoteTexture(87, 0, blinkBorderOnly: true);
        AssertObject(blink).IsNotNull();
        AssertInt(blink!.GetWidth()).IsEqual(34);
        AssertInt(blink.GetHeight()).IsEqual(28);
    }
}
