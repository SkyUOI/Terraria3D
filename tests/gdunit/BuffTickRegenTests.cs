using GdUnit4;
using Terraria3D.buffs;
using Terraria3D.modding;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// BUFF-TICK-FRACTIONAL-REGEN-DOT: BuffManager regeneration, mana regeneration and
/// damage-over-time must accumulate fractional per-frame amounts instead of truncating
/// 2 HP/s * (1/60) to zero every tick.
/// </summary>
[TestSuite]
public partial class BuffTickRegenTests
{
    private static void InitializeBuffs()
    {
        ModLoader.Initialize();
        BuffRegistry.SetRegistry(ModLoader.Content.Buffs);
    }

    private static void Tick(BuffManager buffs, Player player, int frames, float delta)
    {
        for (int i = 0; i < frames; i++)
            buffs.Process(delta, player);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void RegenerationManaAndDotApplyAtSixtyHertz()
    {
        InitializeBuffs();
        var player = new Player { Health = 50, HealthMax = 100, Mana = 5, ManaMax = 50 };
        try
        {
            player.Buffs.ApplyBuff("Regeneration", 60f, log: false);
            player.Buffs.ApplyBuff("ManaRegeneration", 60f, log: false);
            Tick(player.Buffs, player, 100, 1f / 60f);
            // 100 frames = 1.6667s at 2/s = 3.333 -> +3 HP and +3 mana.
            AssertInt(player.Health).OverrideFailureMessage("Regeneration should heal 3 HP in 100 ticks")
                .IsEqual(53);
            AssertInt(player.Mana).OverrideFailureMessage("Mana Regeneration should restore 3 mana")
                .IsEqual(8);

            // Poisoned 2/s on a fresh player heals nothing and deals 3 damage over 100 ticks.
            var poisoned = new Player { Health = 50, HealthMax = 100 };
            poisoned.Buffs.ApplyBuff("Poisoned", 10f, log: false);
            Tick(poisoned.Buffs, poisoned, 100, 1f / 60f);
            AssertInt(poisoned.Health).OverrideFailureMessage("Poisoned should deal 3 damage in 100 ticks")
                .IsEqual(47);
            poisoned.Free();
        }
        finally
        {
            player.Free();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void FractionalCarryAcuteDeltaClampAndResetBehavior()
    {
        InitializeBuffs();
        var player = new Player { Health = 50, HealthMax = 100 };
        try
        {
            player.Buffs.ApplyBuff("Regeneration", 60f, log: false);
            // 0.4s * 2/s = 0.8 -> no heal yet; 0.5s -> +1; 1.0s -> +2.
            Tick(player.Buffs, player, 4, 0.1f);
            AssertInt(player.Health).IsEqual(50);
            Tick(player.Buffs, player, 1, 0.1f);
            AssertInt(player.Health).IsEqual(51);
            Tick(player.Buffs, player, 5, 0.1f);
            AssertInt(player.Health).IsEqual(52);

            // Clamp at max health.
            player.Health = 100;
            Tick(player.Buffs, player, 60, 1f / 60f);
            AssertInt(player.Health).IsEqual(100);

            // Removing the buff resets stale fractional progress.
            player.Health = 50;
            player.Buffs.RemoveBuff("Regeneration");
            player.Buffs.ApplyBuff("Regeneration", 60f, log: false);
            Tick(player.Buffs, player, 20, 1f / 60f); // 0.667 accumulated
            AssertInt(player.Health).IsEqual(50);
            player.Buffs.RemoveBuff("Regeneration");
            Tick(player.Buffs, player, 1, 1f / 60f); // no regen active -> accumulator reset
            player.Buffs.ApplyBuff("Regeneration", 60f, log: false);
            Tick(player.Buffs, player, 20, 1f / 60f); // 0.667 again, not 1.333
            AssertInt(player.Health).OverrideFailureMessage(
                "Stale fractional regen must not carry across buff removal").IsEqual(50);

            // Damage-over-time clamps at zero instead of going negative.
            player.Buffs.ClearAll();
            player.Health = 1;
            player.Buffs.ApplyBuff("OnFire", 5f, log: false);
            Tick(player.Buffs, player, 100, 1f / 60f);
            AssertInt(player.Health).IsEqual(0);
        }
        finally
        {
            player.Free();
        }
    }
}
