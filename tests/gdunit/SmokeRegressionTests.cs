using System;
using System.IO;
using GdUnit4;
using static GdUnit4.Assertions;

namespace Terraria3D.Tests;

/// <summary>
/// Cross-platform isolated gdUnit4 runner for all world-mutating integration smoke scripts.
/// Each case executes in a fresh Godot process with its own disposable user-data directory
/// and seeded Test.wld so static C# state and chunk edits never leak across tests.
/// </summary>
[TestSuite]
public partial class SmokeRegressionTests
{
    [TestCase("voxel_world_smoke", TestName = "voxel_world_smoke", Timeout = 105_000)]
    [TestCase("menu_flow_smoke", TestName = "menu_flow_smoke", Timeout = 105_000)]
    [TestCase("font_smoke", TestName = "font_smoke", Timeout = 105_000)]
    [TestCase("theme_smoke", TestName = "theme_smoke", Timeout = 105_000)]
    [TestCase("item_visual_smoke", TestName = "item_visual_smoke", Timeout = 105_000)]
    [TestCase("multiplayer_ui_smoke", TestName = "multiplayer_ui_smoke", Timeout = 105_000)]
    [TestCase("mining_placing_smoke", TestName = "mining_placing_smoke", Timeout = 105_000)]
    [TestCase("boss_summon_smoke", TestName = "boss_summon_smoke", Timeout = 105_000)]
    [TestCase("com_boss_smoke", TestName = "com_boss_smoke", Timeout = 105_000)]
    [TestCase("moon_lord_smoke", TestName = "moon_lord_smoke", Timeout = 105_000)]
    [TestCase("progression_smoke", TestName = "progression_smoke", Timeout = 105_000)]
    [TestCase("world_systems_smoke", TestName = "world_systems_smoke", Timeout = 105_000)]
    [TestCase("endgame_and_magic_smoke", TestName = "endgame_and_magic_smoke", Timeout = 105_000)]
    [TestCase("hud_layout_smoke", TestName = "hud_layout_smoke", Timeout = 105_000)]
    [TestCase("reforge_smoke", TestName = "reforge_smoke", Timeout = 105_000)]
    [TestCase("npc_town_smoke", TestName = "npc_town_smoke", Timeout = 105_000)]
    [TestCase("hammer_shapes_smoke", TestName = "hammer_shapes_smoke", Timeout = 105_000)]
    [TestCase("platform_plants_smoke", TestName = "platform_plants_smoke", Timeout = 105_000)]
    [TestCase("lighting_smoke", TestName = "lighting_smoke", Timeout = 105_000)]
    [TestCase("world_plan_smoke", TestName = "world_plan_smoke", Timeout = 105_000)]
    [TestCase("altar_smash_smoke", TestName = "altar_smash_smoke", Timeout = 105_000)]
    [TestCase("lunar_armor_smoke", TestName = "lunar_armor_smoke", Timeout = 105_000)]
    [TestCase("fluid_flow_smoke", TestName = "fluid_flow_smoke", Timeout = 105_000)]
    [TestCase("weather_event_smoke", TestName = "weather_event_smoke", Timeout = 105_000)]
    [TestCase("frameworks_smoke", TestName = "frameworks_smoke", Timeout = 105_000)]
    [RequireGodotRuntime]
    public void SmokeScriptPassesInIsolatedProcess(string testName)
    {
        string tempDir = Path.Combine(
            Path.GetTempPath(),
            $"terraria3d_gdunit_{testName}_{Guid.NewGuid():N}"
        );
        try
        {
            var result = ProcessTestHelper.RunChildScript(
                $"tests/{testName}.gd",
                tempDir,
                seedTestWorld: true,
                timeoutMs: 90_000
            );
            AssertInt(result.ExitCode)
                .OverrideFailureMessage($"[{testName}] exited with {result.ExitCode}:\n{result.Output}")
                .IsEqual(0);
            AssertBool(ProcessTestHelper.ErrorLineRegex.IsMatch(result.Output))
                .OverrideFailureMessage($"[{testName}] emitted engine/script/shader error:\n{result.Output}")
                .IsFalse();
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }
}
