# Weather Vanilla Parity Audit (1.4.6.2)

Authoritative source: `vanilla-source/decompiled/Terraria/` (`Main.cs`, `SceneMetrics.cs`,
`SceneState.cs`, `Rain.cs`, `Dust.cs`, `Player.cs`, `WorldGen.cs`,
`GameContent/Events/Sandstorm.cs`, `Projectile.cs`).

Status values:
- **Ported** - same rule/number as vanilla, covered by `tests/gdunit/test_weather_vanilla_parity.gd`
  or a weather support suite.
- **Mapped** - vanilla 2D rule adapted to the 3D voxel world with an explicit mapping noted.
- **Gap** - known vanilla behavior not yet ported (remaining work).

## Main.UpdateWeather

| Vanilla behavior | Source | Status | Notes |
| --- | --- | --- | --- |
| Background thunder delay / distance / decay / speed + instant values | `Main.NewLightning`, `Main.UpdateWeather` | Ported | Round 27/29; `TriggerLightning`, `UpdateWeatherVisuals`. |
| Thunder cue X offset `thunderDistance * 15 px * rand sign` and Y clamp `worldSurface * 16 - 500` | `Main.UpdateWeather` | Ported | Round 47/48; `UpdateWeatherVisuals` uses local X offset and `max(localY, surface + 31.25)`. |
| `FlashyEffectsWorld && !(shimmerAlpha > 0)` gate | `Main.NewLightning` | Ported | Covered by parity shimmer assertion. |
| Lightning scheduling `TileCenter.Y < rockLayer && atmo == 1 && !remixWorld` | `Main.UpdateWeather` | Mapped | Rounds 49-52; `CanScheduleBackgroundLightningAtPlayer` checks per-column 3D `GetRockLayerDepth` and computes vanilla row threshold `65 + 10*num + surfaceRow/5` using each column's actual 3D surface row `SkyCeilingY - GetPlayableSurfaceHeight(x,z)`; `num` uses WorldSize's vanilla maxTilesX. |
| Lightning interval `600..1600` scaled by `maxRaining` and `|windSpeedTarget|` | `Main.UpdateWeather` | Ported | `ComputeLightningRollInterval`; uses `maxRaining` not `cloudAlpha`. |
| Lightning chance `num5 *= (1 - maxRaining + 1)/2 * (1 - windSpeedTarget + 1)/2` | `Main.UpdateWeather` | Ported | `ComputeLightningChanceDenominator`. |
| Graveyard visual intensity `>= 0.9` lightning `rand.Next(120) == 0` | `Main.UpdateWeather` | Ported | `TryScheduleLightning`. |
| Wind current smoothing `windSpeedTarget * (1 + 5/9 * maxRaining)` | `Main.UpdateWeather` | Ported | Round 48; uses `MaxRaining` float. |
| Wind counter drift, extreme wind counter, 120 max-life clamp, sign reversal roll | `Main.UpdateWeather`, `ResetWindCounter` | Ported | `AdvanceWindTargets`; `_windCounterTicks` aggregated by delta ticks. |
| Cloud count simulation `numCloudsTemp` / `numClouds` / `weatherCounter` | `Main.UpdateWeather` | Ported | `UpdateWeatherClouds`; aggregated per-tick probabilities clamped to 240 steps/frame. |
| `LanternNight.LanternsUp` clears overcast and stops rain | `Main.UpdateTime`, `Main.UpdateWeather` | Ported | `ApplyLanternNightWeatherEffect` (also clamps `numCloudsTemp`, minor difference). |
| `UpdateWindyDayState` hysteresis 0.34/0.4 wind, 0.4/0.5 rain, 7:30-16:30 window | `Main.UpdateWindyDayState` | Ported | `UpdateWindyDayState`; Round 48 removed Blizzard exclusion from `IsItStorming`. |
| `updateCloudLayer` cloudBGActive/cloudBGAlpha + `1 + 4 * cloudAlpha` factor | `Main.updateCloudLayer` | Ported | `UpdateCloudBackground`; alpha only advances while surface background is visible (DrunkWorld guard). |

## Rain (`Rain.cs`, `Main.UpdateTime`, `WorldGen.UpdateWorld`)

| Vanilla behavior | Source | Status | Notes |
| --- | --- | --- | --- |
| `StartRain`/`StopRain`/`ChangeRain` duration, strength ranges, `IsRainingForever` | `Main.StopRain/StartRain/ChangeRain` | Ported | `StartRainInternal`, `ChangeRain`, `StopRain`. |
| Natural rain chances `5.75/4.25/1` day denominators + 120 max-life gate + lantern/slime gates | `Main.UpdateTime` | Ported | `UpdateRainTimeAndNaturalStart`. |
| `rainTime` countdown and `ChangeRain` roll `3600 * 2` | `Main.UpdateTime` | Ported | Same method; aggregated probability. |
| LadyBug rain boost +1800 ticks (cap 18000) and kill luck | `NPC.LadyBugKilled`, `Main.UpdateTime` | Ported | `AddLadyBugRainBoost`; parity assertions. |
| Coin rain luck roll / chat / `coinRain` spawn in sky band + 390 cap | `Main.StartRain`, `WorldGen.UpdateWorld` | Ported | `SpawnCoinRainDrop`; 3D sky band and 2x2x2 solid spawn check. |
| `Rain.MakeRain`: requires `ZoneRain` (`raining && SurfaceAtmospherics`), `!shimmerAlpha` | `Rain.MakeRain`, `SceneMetrics` | Ported | Round 48; `UpdateRainVisuals` gates on `IsRaining`, surface, `ShimmerAlpha <= 0`, no ZoneSandstorm. |
| `Rain.MakeRain` boss danger `AnyDanger` reduces spawn count to 5% (min 1) | `Rain.MakeRain` | Ported | Round 51; `RainSpawnAttemptsPerTick` computes `(screenWidth/1920)*25*(0.25+cloudAlpha)` then scales by 5% (floor 1 when original > 1); `RainAnyDanger` covers bosses/invasions/moon events. |
| `Rain.MakeRain` per-tick spawn attempts and `NewRain` cap separation | `Rain.MakeRain`, `Rain.NewRain` | Ported | Round 51; drops activate per tick by `ceil(attempts)` into inactive slots and deactivate on ground/out-of-range; `NewRain` cap controls max active drops separately. |
| `Rain.GetRainFallVelocity` = `(windSpeedCurrent * 18, 14)` px/tick | `Rain.GetRainFallVelocity` | Ported | Round 48; mapped through `PlayerMovementRules.PxPerTickToWorldPerSec` (26.25 / 33.75*world/s). |
| `Rain.NewRain`: count = `maxRain * cloudAlpha`, `(1 - snowCoverage^2)`, `atmo^9`, `atmo < 0.4 => 0` | `Rain.NewRain` | Mapped | 3D pool of 160 drops scales by `CloudAlpha * (1 - snowCoverage^2)`; underground hides pool (`atmo` mapped to surface layer). |
| `Rain.Update` collision/wet -> water splash Dust | `Rain.Update` | Mapped | 3D surface-column hit -> `SpawnRainSplash` Dust water; splash lifetime 0.22s custom 3D effect. |
| `Main.snowing`: Dust 76 white snow whenever `SnowTileCount > 0 && SurfaceAtmospherics`, exponent `4 - cloudAlpha*3`, `SnowTileMax = 6000`, `num4` cap + velocity branches | `Main.snowing` | Mapped | Rounds 49-52; density exponent, integer `num4`, gfx cap, dry/raining velocity branches, scale/cloud multipliers, player falling Y spawn offset, Deerclops modifiers (`num /= 20`, `num4 /= 3`, `scale -= 0.5`) are ported. Overlay maps 16 px = 1 voxel on the fixed local X/Y plane at the player's Z slice; spawn tile lookup snaps the containing 16x16 px cell to the corresponding voxel for active tile/wall checks. |
| Per-drop scale `1 + rand(-20,21)*0.01` and waterStyle type byte | `Rain.NewRain`, `Main.CalculateWaterStyle`, `Main.DrawRain` | Mapped | Rounds 51-52; `CalculateWaterStyle` maps active fountains, blood moon night, DayCycle visual biome and depth to waterStyle 0..13; `type = waterStyle*3 + rand(3)` selects all 42 vanilla `weather/Rain.png` 2x40 frames at `x = type*4` on camera-facing quads. |

## SceneMetrics / SceneState / Blizzard / Sandstorm

| Vanilla behavior | Source | Status | Notes |
| --- | --- | --- | --- |
| `ZoneScanSize` 169x124 zone scan | `SceneMetrics` | Ported | Round 37; planar X/Y copy on player local Z slice. |
| Snow/Desert thresholds 1500 / 300 skyblock | `SceneMetrics` | Ported | `SnowTileThreshold` / `DesertTileThreshold`, skyblock tests. |
| `BehindBackwall` = wall at tile | `SceneMetrics` | Mapped | Any background wall face adjacent to player voxel cell. |
| `ZoneRain` / `ZoneSandstorm` / `SurfaceAtmospherics` / ZoneSnow | `SceneMetrics`, `WorldGen.IsSurfaceForAtmospherics` | Ported | Round 48; `SurfaceAtmospherics` mapped to `DepthLayer.Surface` (sky and <=5 below surface). |
| `SceneState` blizzard visual strength `min(1, cloudAlpha*2) * outsideWeatherEffectIntensity` | `SceneState.Update` | Ported | `BlizzardOverlayStrength`, `UpdateStormNoiseFilter`. |
| `SceneState` Deerclops smoothed blizzard effect (MoveTowards 0.003333/tick, intensity/opacity lerp 50% toward half) | `SceneState.Update` | Ported | Round 50; `_deerclopsBlizzardSmoothedEffect` and `IsDeerclopsNearScreen` (live Deerclops boss). |
| `SceneState` sandstorm filter opacity/intensity/overlay formulas | `SceneState.Update` | Ported | `UpdateStormNoiseFilter`, parity assertions for preshader constants. |
| `outsideWeatherEffectIntensity` easing `0.005/tick` toward -0.1/1.1 | `SceneState.Update` | Ported | `AdvanceOutsideWeatherEffectIntensity`. |
| Blizzard active = `ZoneRain && ZoneSnow` | `SceneState.Update` | Ported | Round 48 added `SurfaceAtmospherics` gate; ZoneSnow threshold from scan. |
| Blizzard strong/inside audio loop volumes | `SceneState.Update` | Ported | `UpdateBlizzardAudio` (with `Volume(0.5)` strong loop). |
| `IsItStorming = _shouldUseStormMusic` independent of Blizzard | `Main.IsItStorming` | Ported | Round 48 fixed prior `!BlizzardActive` deviation. |
| `Sandstorm.WorldClear`, start/stop duration 28800..86400, hardmode 2x vs 3x start chance | `Sandstorm.UpdateTime` | Ported | `UpdateSandstorm`. |
| `Sandstorm` wind drain 15x, zero wind clears, 0.003/tick severity smoothing and sign snap | `Sandstorm.UpdateTime/UpdateSeverity` | Ported | `UpdateSandstorm`. |
| `Sandstorm.ChangeSeverityIntentions` triggered by `rand.Next(18000) == 0` per tick | `Sandstorm.UpdateTime` | Ported | Round 49; aggregated per-delta probability `1-(1-1/18000)^ticks` with deterministic test roll override. |
| `Sandstorm.EmitDust` wind/desert gates, `20*Severity` attempts, `rand.Next(num5/4)`, `num9` budget, palette weights, inner `maxValue2` repeat, InWorld/wall rejection | `Sandstorm.EmitDust` | Mapped | Round 53; `WeatherOverlay` runs per-tick attempt loop with exact `num4=2000/desertCount`, divisor `(int)num4/4`, `value=clamp(3/num4,0.77,1)`, `maxValue2=Lerp(1,10,amount)`, `num9=1100*screenWidth/1920-currentDust`, and fixed local X/Y tile projection for `InWorld(...,10)` / `tile.wall != 0` rejection (active tiles allowed). Palette and spawn geometry/velocity multipliers follow vanilla. |
| `Dust 268` update velocity `*1.0050251`, scale `+0.01` / `-0.05`, falling drag, solid collision `scale*=0.9 velocity*=0.25`, Y sine `0.004398` | `Dust.cs` | Mapped | Round 53; overlay applies per-tick constants, falling-player lerp 0.04 / position shift 0.2*velocity.Y, exact 10x10 px solid collision via the local X/Y voxel plane, and else-branch Y sine fall. |
| `Dust 76` scale `+0.009`, player falling drag, velocity integration, bottom removal, solid collision damping | `Dust.cs` | Mapped | Rounds 49-52; overlay applies `scale += 0.009/tick`, falling-player velocity lerp (0.04) and position shift (0.2*velocity.Y), solid collision damping (`scale*=0.9`, `velocity*=0.25`), per-tick velocity integration and bottom removal. Round 52 converts the exact 10x10 px box `position-(5,5)` at 16 px = 1 voxel to the overlapping local X/Y voxel cells. |

## Player / Storm Lightning

| Vanilla behavior | Source | Status | Notes |
| --- | --- | --- | --- |
| Buff 194 WindPushed under `ZoneSandstorm && !BehindBackwall` | `Player.UpdateBuffs` | Ported | Round 45; `Player.Movement`. |
| Horizontal wind push formula `0.06 * sign`, >0.5 *1.37, airborne *1.5, steering *0.8 clamp ±0.072 px/tick | `Player.HorizontalMovement` | Ported | Round 45/46 with deterministic regression test. |
| `WorldGen.SpawnStormLightning` seed gates, denominator 150, danger*1.5, moreLightning divide, sleep/fishing *2, AFK 10800, ZoneRain/ZoneSnow, safe spots, 800px existing bolt | `WorldGen.SpawnStormLightning` | Ported | Rounds 27-44; `WorldEventManager.StormLightning.cs`. |
| Leafy tree top check / topmost canopy fallback | `WorldGen.IsTileALeafyTreeTop` | Ported | Rounds 40-44 with per-chunk frame sidecar. |
| Projectile 1091 AI_203 homing, omni light, windup/leaf particles, damage/heal, 10-tick per-target immunity, green treatment | `Projectile.cs` | Ported | Rounds 27-34, 39-43. |
| Storm lightning player damage + horizontal knockback + remote peer hit sync | `Projectile.cs` AI_203 hit path | Ported | `WorldEventManager.StormLightning.cs` (`TakeDamage(raw, knockback)`, `SendStormLightningRemoteHit`). |

## Remaining mapped approximations / gaps

1. `Main.snowing`/Dust 76 tile plane is the fixed local X/Y plane through the player's Z
   slice with 16 px = 1 voxel (the 3D mapping of the 2D side-view tile plane); exact 10x10 px
   box overlap maps to that plane's voxel cells. Wall checks map any wall face on the cell.
2. Rain `CalculateWaterStyle` uses the simplified 3D mapping (visual biome + placed active
   fountains + blood moon + depth); blended tile-count background styles / tree-line forest
   variants 10..12 are not selected. Rain drops reuse the 160-streak 3D pool while spawn
   attempts follow vanilla MakeRain numbers.
3. Background lightning `atmo == 1` maps each column's `SkyCeilingY - surface` as its world
   surface row and uses WorldSize's vanilla maxTilesX for `num`; this is not the exact 2D
   worldSurface/maxTilesY row coordinate system.
4. `Sandstorm.EmitDust`/Dust 268 use the same fixed local X/Y 16px=voxel plane mapping as
   snowing for `tile.wall`/InWorld and 10x10 px collision; damage/camera-screen-space
   details (dust.fadeIn accumulation, exact 2D screenPosition/background-style check,
   gfxQuality below 1) are mapped or fixed at gfxQuality=1.
5. Remaining weather paths not fully audited after Round 53: Sandstorm
   `ShowSandstormVisuals` background-style desert variant/bgDelay transition, other
   SceneMetrics biome/background-style combinations, and non-rain/Blizzard weather
   effects (Aurora/HeatDistortion) are still only partially covered by existing suites.
