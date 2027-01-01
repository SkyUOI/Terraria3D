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
| Background thunder cue `SoundEngine.PlaySound(43, center)` | `Main.UpdateWeather`, `LegacySoundPlayer` case 43 | Ported | Legacy type 43 resolves `Thunder_0..5` with volume 1 (ambient volume scaled only), pitch jitter 0.10 and restart-previous; no extra dB attenuation. |
| Thunder cue X offset `thunderDistance * 15 px * rand sign` and Y clamp `worldSurface * 16 - 500` | `Main.UpdateWeather` | Mapped | Rounds 47-63; local X offset and clamp uses shared global `worldSurface` row inverse-mapped through vanilla `maxTilesY` to local Y (`LocalYAtWorldRow(GlobalWorldSurfaceRow) + 31.25`). |
| `FlashyEffectsWorld && !(shimmerAlpha > 0)` gate | `Main.NewLightning` | Ported | Covered by parity shimmer assertion. |
| Lightning scheduling `TileCenter.Y < rockLayer && atmo == 1 && !remixWorld` | `Main.UpdateWeather`, `Main.UpdateAtmosphereTransparencyToSkyColor` | Mapped | Rounds 49-63; `CanScheduleBackgroundLightningAtPlayer` checks per-column 3D `GetRockLayerDepth`; shared row formula `(tileRow-(65+10*num))/(worldSurface/5) >= 1` uses global `worldSurface = max sampled 3D surface row in vanilla row units + 25` (TerrainPass) and WorldSize vanilla maxTilesX for `num`. Round 63 maps the 3D bounded vertical span linearly onto vanilla maxTilesY rows (Small 1200, Medium 1800, Large 2400; Infinite uses Medium 1800 core) via `WorldRowAtLocalY`/`LocalYAtWorldRow` instead of 1:1 voxel rows. |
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
| `Rain.MakeRain` per-tick spawn attempts and `NewRain` cap separation | `Rain.MakeRain`, `Rain.NewRain` | Ported | Rounds 51-60; drops activate per tick by `ceil(attempts)` into inactive slots and deactivate on ground/offscreen-bottom; `NewRain` cap gates only new spawns, existing drops keep falling when cap drops or MakeRain is disabled. |
| `Rain.GetRainFallVelocity` = `(windSpeedCurrent * 18, 14)` px/tick | `Rain.GetRainFallVelocity` | Ported | Round 48; mapped through `PlayerMovementRules.PxPerTickToWorldPerSec` (26.25 / 33.75*world/s). |
| `Rain.NewRain`: count = `maxRain * cloudAlpha`, gfx factor `(1+gfx)/2` when <0.9, `(1 - snowCoverage^2)`, `atmo^9`, `atmo < 0.4 => 0` | `Rain.NewRain`, `Main.UpdateAtmosphereTransparencyToSkyColor` | Mapped | Rounds 59-63: full vanilla `maxRain = 750` pool rendered through one MultiMesh + `Rain.png` atlas shader; exact operation order/truncation; continuous `atmo = clamp((tileRow-(65+10*num))/(worldSurface/5),0,1)` uses 3D local Y mapped onto vanilla maxTilesY rows and unified global `worldSurface = max sampled 3D surface row + 25` rows; cap changes only gate spawns so existing drops finish falling. Vertical mapping compresses the bounded 3D span onto vanilla maxTilesY (not exact 2D grid). |
| `Rain.Update` collision/wet -> water splash Dust | `Rain.Update`, `Collision.SolidCollision`, `Collision.WetCollision`, `Dust.dustWater` | Mapped | Rounds 56-67: gfxQuality `rand.Next(100) < gfxQuality*100` gate, water-style DustID (33/98..105/123/288), alpha 38, velocity `*0.1 + -rainVelocity*0.025 - 2`, scale 0.6, noGravity water Dust update, baked 8x8 `Dust.png` billboard frames. Round 64 moves logical drops to the vanilla screen plane (`+X right, +Y down`, `GetRainFallVelocity` px/tick, `Rain.MakeRain` ±600px X margins / 20..100px above top Y, offscreen `screenHeight + 100`). Round 67 introduces the shared `WeatherPlaneMapping`: the 2x2px `SolidCollision` rect is clipped exactly against each projected voxel cell's six local bounds (convex polygon clipping in screen space; no projected-corner AABB over-inclusion) and then queries the existing 3D solid helper. `WetCollision(position, 2, 2)` clips Vanilla's exact inner probe `rect(position.X, position.Y+1, 2, 1)` against each static FluidSystem volume AABB, exactly overlapped simulation-cell liquid bounds (partial level surface height), and the global lava half-space, then validates the interior intersection point with the existing 3D fluid query. Rain splash logical dust position is `hit - velocity + (2,6)` from `Dust.NewDust(pos-velocity,2,2)` (+4 jitter, X-2/Y+2); Round 65 keeps splash motion/scale in 2D screen pixels with billboard re-projection, and Aggregated dt samples <=0.5 voxel screen-plane substeps. Round 69 replaces the continuous screen-rect clipping with an explicit vanilla 16px tile-grid reconciliation: screen points map affinely to vanilla world pixels (local X mapped across maxTilesX columns, local Y through the compacted maxTilesY row scale, 16 px per tile), the 2x2px/2x1px rect enumerates exact overlapped tile indices with `Collision.SolidCollision` clamp/overlap semantics, and each 16x16 tile footprint is projected back onto the camera weather plane and clipped against 3D voxel cells for the existing solid/fluid backend. `Rain.MakeRain` now performs the vanilla tile index lookup/clamp and skips spawns on solid tiles or walls (Remix ignores solid/wall), plus the player velocity X shift and rising Y margin. Remaining mapping: the 16px tile grid is reconciled onto the camera-facing 3D weather plane rather than a literal flat 2D tile array, and static FluidSystem volumes have no tile levels so they keep exact world-AABB clipping while simulation cells use tile-mapped cells. |
| `Main.snowing`: Dust 76 white snow whenever `SnowTileCount > 0 && SurfaceAtmospherics`, exponent `4 - cloudAlpha*3`, `SnowTileMax = 6000`, `num4` cap + velocity branches | `Main.snowing` | Mapped | Rounds 49-62; density exponent, integer `num4`, gfx cap `num4*(gfxQuality*0.5+0.5)+num4*0.1`, dry/raining velocity branches, Dust.NewDust +4..9 px position jitter, scale/cloud multipliers, player falling Y spawn offset, Deerclops modifiers are ported. Round 62 removes the screen-aligned local-Z virtual tile grid: each screen spawn/check point is unprojected onto a camera-facing 3D weather plane 4 world units ahead of the active Camera3D and mapped to its actual world X/Y/Z voxel cell for active/wall checks. Round 67 replaces the 10x10 px projected-corner AABB with shared `WeatherPlaneMapping` exact screen-rect vs voxel-cell clipping while keeping 3D solid-model backend queries. |
| Per-drop scale `1 + rand(-20,21)*0.01` and waterStyle type byte | `Rain.NewRain`, `Main.CalculateWaterStyle`, `Main.DrawRain` | Mapped | Rounds 51-54; `CalculateWaterStyle` uses the current transitioned bgStyle (forest variants 10..12 included), active fountains, blood moon, biome/depth and desert mixed tile groups (2/5/13/14) to select waterStyle 0..13; `type = waterStyle*3 + rand(3)` selects all 42 vanilla `weather/Rain.png` 2x40 frames at `x = type*4`. Round 54 adds gfxQuality `(1+gfx)/2` Rain.NewRain cap factor when <0.9. Round 71 validates real placed fountain fixtures for all 10 `SceneMetrics.ActiveFountainColor` frame mappings, switched-off/out-of-range rejection, and deterministic vanilla x/y scan order (greatest X wins), including `CalculateWaterStyle` override. |

## SceneMetrics / SceneState / Blizzard / Sandstorm

| Vanilla behavior | Source | Status | Notes |
| --- | --- | --- | --- |
| `ZoneScanSize` 169x124 zone scan + Evil/Blood/Holy/Honey tile counts and overlap normalization | `SceneMetrics.AggregateTileCounts`, `WorldGen.oceanDepths` | Mapped | Rounds 37-67; Round 57 tallies exact vanilla TileID lists mapped through `BlockPalette.TileIdOf` and applies the vanilla `Holy/Evil/Blood` subtraction/clamp normalization (corrupt >=300, crimson >=300, hallow >=125). Round 65 ports `DesertSandTileCount = max(0, SandTileCount - OceanSandTileCount)`: sand in the mapped 3D ocean edge band above mapped `oceanLevel = (worldSurface + rockLayer)/2 + 40` is subtracted. Round 67 replaces the single local-Z copy with a 3D 169x124x3 slab scan: each 2D column samples the nearest non-empty Z slice (center Z first, then -Z, then +Z), keeping the vanilla tile-count thresholds while including blocks slightly in front/behind the player plane. Round 70 adds exact vanilla `AggregateTileCounts` tile lists for Jungle (60/61/62/74/225/226; Remix excludes 226), Mushroom (70/71/72/528), Graveyard (tombstone 85 minus half Sunflower 27) and Sunflower (27), plus tile-count overrides/mixed-background parity tests. `SceneZoneBeach` now requires both the ocean X band and the mapped `oceanDepths` row condition instead of X band alone; `SceneZoneJungle`, `SceneZoneGlowshroom`, `SceneZoneGraveyard` and `SceneZoneBeach` feed `GetPreferredBGStyleForPlayer` branch priority with the 3D visual-biome fallback retained for generated biomes. Round 71 adds `ShimmerTileCount` from 3D FluidSystem Shimmer volumes/simulation cells intersecting the 169x124 x +/-62 Z scan box (each fluid cell counts as one tile; explicit 3D liquid mapping), exact `DungeonTileCount` tile list (41/43/44/481/482/483) with dungeon-wall/depth `SceneZoneDungeon`, `SceneMetricsPlayerRow`/`UndergroundForShimmering` row range (`worldSurface+84 < row < maxTilesY-396`), and `SceneZoneShimmer = ShimmerTileCount>=300 && UndergroundForShimmering && !ZoneDungeon`. Remaining mapping: nearest-slice projection, 3D ocean/row mapping and 3D fluid-cell-to-tile Shimmer counting instead of an exact 2D tile plane (irreconcilable consequence of 3D voxel Z depth / 3D fluid volumes). |
| Snow/Desert thresholds 1500 / 300 skyblock | `SceneMetrics` | Ported | `SnowTileThreshold` / `DesertTileThreshold`, skyblock tests. |
| `BehindBackwall` = wall at tile | `SceneMetrics` | Mapped | Any background wall face adjacent to player voxel cell. |
| `ZoneRain` / `ZoneSandstorm` / `SurfaceAtmospherics` / ZoneSnow | `SceneMetrics`, `WorldGen.IsSurfaceForAtmospherics` | Ported | Rounds 48-55; `SurfaceAtmospherics` mapped to `DepthLayer.Surface` (sky and <=5 below surface); Round 55 `ZoneRain` is cleared only by `ZoneSandstorm` (desert storm zone). |
| `SceneState` blizzard visual strength `min(1, cloudAlpha*2) * outsideWeatherEffectIntensity` | `SceneState.Update` | Ported | `BlizzardOverlayStrength`, `UpdateStormNoiseFilter`. |
| `SceneState` Deerclops smoothed blizzard effect (MoveTowards 0.003333/tick, intensity/opacity lerp 50% toward half) | `SceneState.Update` | Ported | Round 50; `_deerclopsBlizzardSmoothedEffect` and `IsDeerclopsNearScreen` (live Deerclops boss). |
| `Main.GetPreferredBGStyleForPlayer` bgStyle mapping + forest variants 10..12 + desert variants 2/5/13/14 + beach honey/corrupt blood dominance | `Main.cs`, `SurfaceBackgroundID.cs`, `WorldGen.RandomizeTreeStyle` | Mapped | Rounds 54-57; full branch order/conditions: ZoneBeach (Hallow 6; Corrupt Blood<=Evil ? 1 : 8; Crimson 8; Honey<=400 ? 4 : 3), Glowshroom 9, Desert (corrupt 5 // crimson 14 // hallow 13 // 2 with zone thresholds/count comparisons), Hallow 6, Corrupt 1/8, Crimson 8, Jungle 3, Snow 7, then seed-derived WorldGen.treeX[] normalized boundaries for Small/Medium/Large forest styles 0/10/11/12. 3D world width maps to vanilla maxTilesX proportions. |
| `Main.DrawBG` bgDelay transition (`bgDelay < 0` recovery, non-forest limit 30, forest limit 60; same-treeBG same-call instant switch; reset -60 / 0) | `Main.DrawBG_HandleBackgroundTransition`, `WorldGen.GetCurrentBackgroundOfStyle` | Ported | Rounds 54-56; `UpdateBackgroundStyle` switches immediately when `GetCurrentBackgroundOfStyle` matches; initial four forest treeBG groups are distinct (3D seed hash) with test overrides. |
| `Sandstorm.ShowSandstormVisuals` requires `Happening && ZoneSandstorm && IsDesertVariant[bgStyle] && bgDelay < 50` | `Sandstorm.ShowSandstormVisuals` | Ported | Round 54; `ShowSandstormVisuals` gates SceneState sandstorm filters, Sky/Overlay fade and EmitDust; test hook forcing ZoneSandstorm sets bgStyle 2/delay 0. |
| `SceneState` Aurora (`ZoneSnow && night && !(UseStormEffects&&Blizzard) && GraveyardVisualIntensity<0.5`) | `SceneState.Update`, `AuroraSky.Update/DrawAuroraSky/ModifyTileColor`, `Main.SetBackColor`, `Main.ApplyColorOfTheSkiesToTiles` | Mapped | Rounds 55-68; `AuroraActive` state gate plus `AuroraSky` lifecycle: activate resets leaving, fade in `+0.3/s` to 1, deactivate fade out `-0.5/s` and clear active only when `< 0`; night-edge draw opacity `Remap(time,0,180,0,1)*Remap(time,num-180,num,1,0)` with day skip; MoonPhase switch controls ribbon count (3/2/no-draw QuarterAtLeft+HalfAtRight), saturation (0.5 on QuarterAtRight/ThreeQuartersAtRight) and opacity scale (0.5 on HalfAtLeft/ThreeQuartersAtRight); 141-pair vertex ribbon geometry, byte-quantized HSL colors, per-ribbon phase deltas and full-moon branch ported; vanilla `Extra_286`/`Extra_287` textures copied to `resources/images/weather/AuroraNoise.png`/`AuroraShape.png`. Round 66 renders ribbons into an offscreen transparent SubViewport and samples that texture in `terraria_sky_dome.gdshader` before sun/clouds/panorama, so the sky dome is naturally occluded by 3D terrain instead of drawing over the world. `AuroraSky.ModifyTileColor` is implemented: `ColorOfTheSkies` is lerped toward `_lastSkyColor` (alpha 255) by `opacity*0.08` except QuarterAtLeft; `ApplyColorOfTheSkiesToTiles` drives `tileColor` and a ratio tint on all block shaders (`tile_color_tint`) for the aurora delta. Round 68 replaces the synthetic full-moon screen sweep with the actual sky-dome `CelestialDirection` projected through the active `Camera3D` into the same 1920x1080 virtual ribbon coordinates (off-screen/behind-camera moon disables the mask), so the vanilla 29..60px full-moon ribbon clip follows the real rendered moon. Round 68 also ports `HorizonHelper.GetCelestialBodyColors` (sun `(255,246,204)`, moon `(230,235,255)*abs(4-phase)/4`), `AuroraSky.ModifyTileColor(..., 1f)` on that celestial color, and `NextHorizonRenderer.CloudsEnd` visibility strength `(max(sunset,sunrise)*celestialVisibility, night floor celestialVisibility*0.15) * (1-cloudBGAlpha)` into the sky-dome far/near cloud layers via `horizon_cloud_color`/`horizon_cloud_strength`. Round 76 parses the newly added `vanilla-source/decompiled/Terraria/Content/PixelShader.effect`/`.disasm` PRES block (shader 5 @ 0x23fc: `2*uTime + uShaderSpecificData.y`, outputs `(-0.01, 0.01, -0.02, 0.02)*phase`) and ports the exact Aurora pixel shader: 20x/6x `Extra_286` noise taps, `Extra_287` shape at `(progress, width_ratio)`, `pow(shape,1.2)`, `1-0.7*n_hi^3` / `1-n_lo^4`, width-ratio mixing, per-channel `saturate(v*spec.x)`, and per-ribbon `UseShaderSpecificData` via three ribbon layers/materials (vanilla applies the shader once per ribbon). Because vanilla `oC0.w=0` with an additive sky state, the Godot `blend_add` output emits RGB with alpha 1 to add the exact color. Round 69 adds the full `HorizonHelper.GetMoonColor` palette: `MoonColors[Main.moonType]` 0..8 deterministically derived from the world seed (vanilla worldgen `rand.Next(9)`), pumpkin moon `(255,225,180)`, snow/frost moon `(220,220,255)` and final DrunkWorld `(255,255,255)` overrides; `DayCycle.MoonType` also selects the sky-dome `Moon_0..8` texture via `TerrariaSkyBackdrop.SetMoonStyle`. Round 70 adds a non-weather SceneState Graveyard integration test (`VisualIntensity >= 0.5` suppresses Aurora; `< 0.5` permits it; filter progress `lerp(0,0.75,0.5)=0.375`), and originally added an approximate soft vertical ribbon edge profile (replaced by the Round 76 exact PixelShader pass). Round 72 adds vanilla `MiscShaderData` `u_color`/`u_secondary_color`/`u_opacity` uniforms and a reproducible rendered equivalence test (`tests/weather_shader_equivalence.gd`) asserting the on/off sky pixel delta leans cyan/blue. Round 73 extends that harness to assert Aurora temporal animation (u_time advance changes rendered ribbons); Round 74 isolates Aurora/Heat captures from water distortion via WaveQuality=0. |
| `SceneState` HeatDistortion (`UseHeatDistortion && (bottom 320 rows || surface desert !ZoneRain !ZoneSandstorm || sunScorchCounter>0)`) + intensity num8 | `SceneState.ApplyVisuals`, `Main.ApplyColorOfTheSkiesToTiles`, `ScreenEffectInitializer` | Mapped | Rounds 55-63; `HeatDistortionIntensity` ports sunScorch `clamp(counter/300)*4`, bottom band `min(1, rows/120)*2`, desert `outsideWeather*4*max(0,0.5-cloudAlpha)*avg(ColorOfTheSkies)`; `HeatDistortionActive = num8 > 0` (`Filter.IsHidden = num8 <= 0`) drives `IngameEffectOverlays` visibility and passes raw num8 (0..4) to the shader; bottom 320-row band, player row and desert surface gate (`WorldRowAtLocalY < GlobalWorldSurfaceRow`) use the vanilla maxTilesY mapping; tileColor maps to `ColorOfTheSkies`. Round 76 parses `vanilla-source/decompiled/Terraria/Content/ScreenShader.effect`/`.disasm` PRES block (shader 10 @ 0x3d70: `c0=1/uImageSize1`, `c1.x=uTime*0.04`, `c2.x=-uTime*0.04`, `c3=(uOpacity*uIntensity)/uScreenResolution`) and ports the exact FilterHeatDistortion pixel shader: world-anchored `noise_uv=(UV*uScreenResolution+uScreenPosition)/uImageSize1`, two half-scale noise taps at `y*0.5 +/- 0.04*uTime`, `offset=(n1-n0-0.5)*uOpacity*uIntensity/uScreenResolution`, then screen sample. `uScreenPosition` uses the shared 3D camera->vanilla pixel mapping (`ResolveVanillaScreenPositionForShader`, camera local*16 - half viewport - offScreenRange 192); `uImageSize1` is the 256x256 vanilla `Images/Misc/noise` (`StormNoise.png`, identical sha256). Rendered equivalence verifies off/on, temporal scrolling and intensity scaling. |
| `SceneState` WaterDistortion (`Main.WaveQuality > 0`, intensity formula) | `SceneState.Update`, `ScreenEffectInitializer` FilterWaterDistortion, `WaterShaderData.Update/StepLiquids/Apply` | Mapped | Rounds 74-78. Round 77 ports the exact `ScreenShader.effect` shader 9 @ 0x3088 + PRES @ 0x3280 (`c0=1/uImageSize1`, `c1.x=uProgress*0.04`, `c2.x=-uProgress*0.04`, `c3=1/uImageSize2`, `c5=uOpacity*32/uScreenResolution`, `c6=1/uImageSize3`) into `src/world/water_distortion_filter.gdshader`: world-anchored 0.1/0.2 noise taps, distortion-target term `(r-0.5)*(1-0.4*b)`, clamped offset, `(0.001+y*32*opacity/H)*500` smoothstep factor, distorted/original water-target mask, `uTargetPosition`/`uImageOffset`, and final `rgb += boost/3`. `WaterShaderData._progress` accumulates `dt*intensity*0.75 mod 86400`. Round 78 completes the 3D-mapped WaterShaderData pipeline: (1) **depth-occluded coverage**: `FluidSystem` proxy meshes on dedicated high layer `FluidCoverageLayerMask` (bit 17) encode normalized 16-bit linear view depth in R/G and vanilla `VISCOSITY_MASK` in B (0 water/shimmer, 200/255 lava, 240/255 honey) into a transparent proxy SubViewport; a second `WaterCoverageViewport` renders the full scene with the same camera so `hint_depth_texture` has opaque scene depth, then a fullscreen spatial post quad (`water_coverage_composite.gdshader`) samples the proxy (sRGB-decoded via `source_color`), reconstructs view depth from `INV_PROJECTION_MATRIX`, and rejects proxy depth farther than scene depth + 0.05. The final coverage target layout is R=visible coverage (0/1), G=0, B=viscosity, A=1, because spatial blending cannot write alpha 0 over opaque scene color; downstream `water_distortion_filter.gdshader` reads coverage from `water_tex.r` and `water_processor.gdshader` reads viscosity from `viscosity_tex.r`/`.b`. (2) **preserved world-scrolled feedback**: `WaterDistortionSourceViewport` samples the previous `WaterDistortionProcessedViewport` with a world-scroll delta `floor(-uScreenPosition*0.25) - previousOffset` (vanilla `StepLiquids` re-swap feedback; out-of-rect texels clear to `(0.5,0.5,0.5,1)` and the first active step/reset starts from `(0.5,0.5,0,1)`); new wave/ripple quads draw on top, then the exact PixelShader shader 22 5-tap `WaterProcessor` writes the quarter-res `uImage2` target. (3) **all entity wave/ripple sources**: `WaveQuality >= 2` emits wet player wave quads + circle ripples; `WaveQuality >= 3` emits wet NPC/enemy/boss group waves + circle ripples, wet projectile wave quads (`Projectile`-named active `Node3D` children with reflected `Velocity`) plus a one-shot liquid-entry circle ripple, and copies vanilla `Images/Misc/Ripples` to `resources/images/weather/WaterRipples.png` (`scripts/copy_weather_water_ripples.py`) to draw queued ripple sprites with square/circle atlas regions, wave color and rotation (queue cap 200); viscosity is written only when `WaveQuality >= 3` (`_useViscosityFilter`). (4) **Filter.Opacity fade**: opacity moves toward target at +/-1/s, retains the last intensity while fading out, and the overlay stays visible while `CombinedOpacity > 0` (combined active = heat && waterOn), hiding when opacity reaches 0. Rendered equivalence asserts off/on, temporal drift, non-empty coverage center R=1/B=0, terrain depth occlusion (underground volume produces R=0), preserved feedback persistence + camera-scroll offset, Ripples texture queue/draw, wet projectile wave/ripple sources, combined vs isolated frames, and fade-out behavior. Remaining explicit 3D mappings: coverage proxies are static fluid AABBs with opaque-only scene depth (transparent/alpha-tested geometry does not occlude), entity wave half-extents/velocity are projected from 3D world approximations rather than exact pixel body sizes, and projectile liquid-entry ripple is a one-shot circle approximation of vanilla wetCount ripples. |

| Combined Heat + Water screen composition | `SceneState` filters, `ScreenEffectInitializer`, `FilterManager.EndCapture` | Mapped | Round 77 composes the exact sequential vanilla order (WaterDistortion VeryHigh then HeatDistortion Low = `Water(t0 + heatOffset(t0))`) in one screen pass using `u_heat_enabled` and the shared exact Heat offset helper inside `water_distortion_filter.gdshader`; isolated Water uses `u_heat_enabled=0`, isolated Heat uses the exact shader 10 material, and the combined overlay drives `u_heat_enabled=1`, `u_heat_intensity/u_heat_opacity/u_heat_screen_position/u_heat_image_size1/u_time`. Round 78 keeps the combined pass active across the 1/s `Filter.Opacity` fade (`combinedActive = heatActive && waterOn`) and gates it with the same quarter-res feedback/coverage targets. Parity tests assert the exact shader terms, combined switch and fade; rendered equivalence asserts combined vs heat-only vs water-only on a real water volume and fade-out visibility. |

| `Main.gfxQuality` Auto FPS adaptation (`gfxRate += 0.005`, low FPS `-0.1`/reset 0.01) + `maxDustToDraw`/`dCount` density scaling | `Main.cs`, `Dust.Update` | Mapped | Round 55; Auto mode adapts per-second FPS (QA high/medium/low fixed 1/0.5/0), `maxDustToDraw` and dCount thresholds/scale decay/removal ported with 3D particle pool. |
| `SceneState` sandstorm filter opacity/intensity/overlay formulas | `SceneState.Update` | Ported | `UpdateStormNoiseFilter`, parity assertions for preshader constants. |
| `FilterSandstormForeground` / `FilterBlizzardForeground` / `FilterSandstormBackground` / `FilterBlizzardBackground` exact passes + PRES | `ScreenShader.fx` passes 13-16, `ScreenShader.disasm`, `SandstormShaderData`, `BlizzardShaderData`, `SimpleOverlay.Draw` | Ported | Round 79 ports the exact updated ScreenShader formulas: swirl minimax cos polynomial (`0.407436669`/`0.814873338`, `directionScale 0.01/0.06`), noise taps at `1.2*targetPosition`, `1.4*targetPosition` and `targetPosition` (PRES c2/c3/c9; targetPosition already includes `-offScreenRange 192`, not UV texel deltas), foreground `t2 = lerp(uIntensity, 1, avg(screen.rgb))` (replaces the stale `avg*(1-1.2/size.x)+intensity`), feather `0.4/0.6`, color boost `1.2`, exact `lerp(lerp(screen, t2*boosted, 0.4*t2*boosted.a*opacity), 0.4*(i.color*secondary), 4*min(dist,0.5)*opacity*intensity)` screen/vignette output, and SimpleOverlay Landscape background `imageSize` 256x256 / 768x192, `opacityScale 0.2/0.6`, `colorBoost 1.4/1.2`, sky-dome `lerp(i.color,1,0.05)` alpha blend. `tests/weather_storm_filter_equivalence.gd` renders off/on sandstorm + blizzard foreground, sandstorm panning target-position drift, and both sky background overlays (`r79_*` captures). |
| `outsideWeatherEffectIntensity` easing `0.005/tick` toward -0.1/1.1 | `SceneState.Update` | Ported | `AdvanceOutsideWeatherEffectIntensity`. |
| Blizzard active = `ZoneRain && ZoneSnow` | `SceneState.Update` | Ported | Rounds 48-55; `SurfaceAtmospherics` gate, ZoneSnow scan threshold, and Round 55 `ZoneRain` uses ZoneSandstorm clearing without suppressing blizzards during non-desert sandstorms. |
| Blizzard strong/inside audio loop volumes | `SceneState.Update` | Ported | `UpdateBlizzardAudio` (with `Volume(0.5)` strong loop). |
| `SceneState.UpdateShimmer` (`ShimmerMonolithState`, `ZoneShimmer`, underground player shimmer, `shimmerDarken`, 4-tick `_shimmerBrightenDelay`, alpha 0.025/0.05 per tick) | `SceneState.UpdateShimmer`, `SceneMetrics.ZoneShimmer`, `Main.shimmerAlpha` | Mapped | Round 71 ports the full alpha/darken/delay state machine and `ShimmerMonolithState` 1/2 conditional branch via `ShimmerMonolithStateOverrideForTest`; `ZoneShimmer` uses 3D Shimmer fluid counts and mapped row bounds. Round 72 wires real active `ShimmerMonolith` fixture detection (`monolith_active` metadata state) into `EffectiveShimmerMonolithState` and the `UpdateShimmer` gate, leaving only the placed-furniture wiring/toggle interaction unmodeled. |
| `SceneMetrics` monolith/scan-on-screen fields (`ActiveMonolithType`, `BloodMoonMonolith`, `ShimmerMonolithState`, `CRT/Retro/Noir/RadioThing`, `EchoMonolith`, `PartyMonolithCount`) | `SceneMetrics.ScanOnScreenTiles`, `SceneState.ManageSpecialBiomeVisuals` | Mapped | Rounds 72-73 scan real `PlacedHouseItem` monolith fixtures in the same 169x124x+/-1 local scan window with explicit `ActiveMonolithType` 0..4 (Vortex/Nebula/Stardust/Solar/Void), BloodMoon/CRT/Retro/Noir/RadioThing/Echo/Party flags, and ShimmerMonolith state 0/1. Round 73 implements real monolith active-state toggling on `PlacedHouseItem` (`MonolithActive`, `SetMonolithActive`, `SetLight`/`ApplyFixtureState`, `ToggleFixture`): monoliths join `switchable_furniture` so right-click and wiring pulses toggle them, persist/network via existing `LightOff` (`active = !LightOff`, no save-format change), and `SceneMetrics` reads `MonolithActive`. Round 73 also exposes SceneState monolith filter state gates (Vortex/Nebula/Stardust/Solar/MoonLord/BloodMoon/CRT/Retro/Noir/Echo) and the exact Vanilla `WaterDistortion` active gate (`Main.WaveQuality > 0`) and intensity formula with parity assertions. Round 74 models vanilla `SceneMetrics.CloseEnoughTo*Tower` (`WithinRangeOfNPC(517/422/507/493, 4000px)`) from live Celestial Pillar bosses (4000px = 125 world units via `PlayerMovementRules.PixelWorldSize`); any nearby pillar suppresses celestial monolith filters (Vortex/Nebula/Stardust/Solar/MoonLord), with a real SolarPillar near/far parity test. Remaining gap: non-weather monolith screen shader visuals are still not rendered (state flags and suppression gates are parity-tested); screen-space FilterWaterDistortion is implemented as a 3D-mapped exact shader 9 + WaterShaderData render-target pipeline (below). |
| `IsItStorming = _shouldUseStormMusic` independent of Blizzard | `Main.IsItStorming` | Ported | Round 48 fixed prior `!BlizzardActive` deviation. |
| `Sandstorm.WorldClear`, start/stop duration 28800..86400, hardmode 2x vs 3x start chance | `Sandstorm.UpdateTime` | Ported | `UpdateSandstorm`. |
| `Sandstorm` wind drain 15x, zero wind clears, 0.003/tick severity smoothing and sign snap | `Sandstorm.UpdateTime/UpdateSeverity` | Ported | `UpdateSandstorm`. |
| `Sandstorm.ChangeSeverityIntentions` triggered by `rand.Next(18000) == 0` per tick | `Sandstorm.UpdateTime` | Ported | Round 49; aggregated per-delta probability `1-(1-1/18000)^ticks` with deterministic test roll override. |
| `Sandstorm.EmitDust` wind/desert gates, `20*Severity` attempts, `rand.Next(num5/4)`, `num9` budget, palette weights, inner `maxValue2` repeat, InWorld/wall rejection | `Sandstorm.EmitDust` | Mapped | Rounds 53-62; per-tick attempt loop with `num4=2000/desertCount`, divisor `(int)num4/4`, `value`, `maxValue2`, `num9=num7*(gfx*0.5+0.5)+num7*0.1-currentDust`, fadeIn set from `num13*0.2`, and camera-projected actual world cell `InWorld(...,10)` / `tile.wall != 0` rejection (active tiles allowed). |
| `Dust 268` update velocity `*1.0050251`, scale `+0.01` / `-0.05`, movement-before-branch, fading/drag/collision/sine + generic fadeIn tail and dCount density scaling | `Dust.cs` | Mapped | Rounds 53-57; position integrates current velocity before type branches (collision/sine at moved position), `FadeIn` gate on collision/player velocity, `scale*=0.9 velocity*=0.25`, sine else; generic tail `fadeIn>0 -> scale+=0.03 and clear when scale>fadeIn`, otherwise `scale-=0.01`; dCount thresholds 0.5..0.9 add density decay and removal thresholds; way below screen removed, horizontally off-screen active dust retained like vanilla. Round 65 projects the 10x10 px box corners and uses strict voxel-cell rectangle overlap. |
| `Dust 76` scale `+0.009`, generic fadeIn tail `-0.01`, dCount density scaling, player falling drag (fadeIn-gated velocity lerp), movement-before-branch, rotation `+= velocity.X*0.5/tick`, bottom removal, solid collision damping | `Dust.cs` | Mapped | Rounds 49-57; type branch + generic tail + dCount decay, fadeIn==0 gate on falling-player velocity lerp with unconditional position shift, movement before collision check, rotated Dust.png draw transform, Round 65 strict 10x10 screen rect overlap onto actual world voxel cells, screen-bottom removal. |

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

1. `Main.snowing`/Dust 76/Sandstorm screen points are unprojected onto a camera-facing
   3D weather plane 4 world units ahead of the active Camera3D through shared
   `WeatherPlaneMapping` and mapped to actual world X/Y/Z voxel cells (no fixed local-Z
   slice); 10x10 px collision boxes use exact screen-rect vs voxel-cell clipping. Wall
   checks map any wall face on the cell. This is a 3D camera-plane mapping rather than
   vanilla 2D screen tile coordinates.
2. Rain `CalculateWaterStyle` now follows transitioned bgStyle (including forest 10..12 and
   desert mixed variants 2/5/13/14), placed active fountains, blood moon and depth; forest
   band boundaries now follow seed-derived `WorldGen.RandomizeTreeStyle` proportions for
   Small/Medium/Large mapped across the 3D world width. Round 59 uses the exact 750-drop
   `maxRain` pool in one MultiMesh draw call; spawn attempts, per-drop scale/type and
   continuous `atmo^9` follow vanilla numbers; existing drops finish falling when the
   NewRain cap lowers or MakeRain stops. Round 64 stores drops in screen-plane pixels and
   projects their MultiMesh rendering onto the camera weather plane; Round 67 replaces the
   projected AABB/3x2 sampling with shared `WeatherPlaneMapping` exact rect clipping;
   Round 69 routes the rects through explicit vanilla 16px tile indices and projects each
   16x16 tile footprint onto the camera weather plane before clipping against voxel cells
   and fluid volume/cell bounds (still a camera-plane reconciliation, not a literal flat
   2D tile array). Round 70 explicitly documents static 3D FluidSystem volumes as having
   no vanilla per-tile liquid array; they retain exact world-AABB clipping while
   simulation cells use the tile-mapped cell path. Round 71's ShimmerTileCount uses a
   deterministic 3D fluid-cell-in-scan-box mapping (169x124 X/Y, +/-62 Z) because
   voxel fluid volumes have no literal 2D shimmer tile lattice. This is now formally
   recorded as an irreconcilable mapping: vanilla WetCollision iterates a 2D tile array
   with per-tile 16x16 liquid rectangles (256 liquid units -> surface offset), whereas 3D
   static volumes are continuous AABBs without per-tile liquid levels; no faithful inverse
   tile lookup exists without inventing levels, so exact world-AABB clipping against the
   vanilla inner 2x1px probe (validated through the 3D fluid backend) is the chosen
   mapping, while level-bearing simulation cells use the explicit 16px tile-grid path.
3. Rain `atmo`, background lightning `atmo == 1`, bottom heat band and thunder cue
   clamp share global `worldSurface = max sampled 3D surface row + 25` (TerrainPass,
   row units) and WorldSize's vanilla maxTilesX for `num`. Round 63 maps the bounded 3D
   vertical span onto vanilla `maxTilesY` rows (Small 1200, Medium 1800, Large 2400;
   Infinite uses the Medium 1800 core) via `WorldRowAtLocalY`/`LocalYAtWorldRow`; Round 69
   also maps local X across vanilla `maxTilesX` and exposes world-pixel/16 tile indices;
   this compression is a 3D mapping rather than the exact flat 2D tile grid and is
   retained as an explicit irreconcilable 3D mapping; SceneMetrics nearest-slice Z
   sampling is likewise an explicit 3D mapping with no literal 2D tile plane.
4. `Sandstorm.EmitDust`/Dust 268/Dust 76 model fadeIn update tail, dCount/maxDustToDraw
   density scaling and gfxQuality (including Auto per-second FPS adaptation); visuals use
   the 3D overlay particle pool instead of vanilla 6000-slot dust array, and dust fadeIn
   has no separate draw alpha in vanilla Dust.GetAlpha (only update logic).
5. Aurora and HeatDistortion state gates follow SceneState. Aurora ports AuroraSky
   fade/night-edge/moon-phase ribbon counts/saturation/opacity scale, 141-pair ribbon
   geometry, byte-rounded HSL colors, vanilla Extra_286/287 textures, offscreen
   SubViewport ribbons composited inside the sky dome behind 3D terrain, and
   `AuroraSky.ModifyTileColor` (ColorOfTheSkies 0.08 tint plus ApplyColorOfTheSkiesToTiles
   block `tile_color_tint` ratio). Round 68 uses the camera-projected sky-dome celestial
   direction for the full-moon ribbon occlusion mask and applies the
   NextHorizonRenderer.CloudsEnd celestial color (modified by `AuroraSky.ModifyTileColor(..., 1f)`)
   with its vanilla visibility/cloudBG strength to the sky-dome horizon cloud layers.
   Round 69 ports `HorizonHelper.GetMoonColor` MoonType palettes/pumpkin/snow/drunk
   overrides and sky `Moon_0..8` style selection; Round 70 softens ribbon silhouette
   edges to approximate the compiled Aurora ray pass when only decompiled source was
   available. Round 76 replaces that approximation with the exact PixelShader.effect
   shader 5 + PRES port (20x/6x noise, shape^1.2, width mixing, specificData) and
   per-ribbon materials/layers.
   HeatDistortion uses the vanilla Misc/noise texture and raw num8; Round 76 replaces
   the scrolling noise-push approximation with the exact ScreenShader.effect shader 10
   + PRES port, including world-anchored `uScreenPosition` from the 3D camera mapping,
   `uImageSize1`, opposite half-scale time-scrolled noise taps and the exact offset
   divisor. SceneMetrics mixed biome/background behavior is covered by Round 70
   tests (exact Jungle/Mushroom/Graveyard/Sunflower lists, ZoneGlowshroom > ZoneDesert >
   ZoneHallow > evil > Jungle > Snow priority, oceanDepths ZoneBeach depth) and the
   non-weather SceneState Graveyard -> Aurora suppression/filter-progress path is
   tested. Round 71 adds SceneMetrics Shimmer/Dungeon counts, row-based
   `UndergroundForShimmering`/`ZoneShimmer`, the full `UpdateShimmer` darken/delay
   state machine, real fountain fixture scan tests, and visual-equivalence shader
   assertions (Aurora blend-add/noise/shape/edge profile; HeatDistortion noise +
   uniform/clamped UV sampling). Round 72 adds `tests/weather_shader_equivalence.gd`
   as a repeatable rendered pixel-difference test for Aurora off/on and HeatDistortion
   off/on, aligns MiscShaderData/ScreenShaderData color/opacity uniforms, and detects
   real placed monolith fixtures (Shimmer/Vortex/Nebula/Stardust/Solar/Void/BloodMoon/
   CRT/Retro/Noir/RadioThing/Party/Echo) in SceneMetrics with ShimmerMonolith feeding
   `UpdateShimmer`. Round 73 implements real monolith toggle interaction (`ToggleFixture`/
   wiring/right-click + LightOff persistence/network state), SceneState monolith filter
   state gates and WaterDistortion active/intensity formula parity tests, and extends
   the rendered equivalence harness with Aurora/Heat temporal animation and Heat
   intensity-scaling assertions. Round 74 closes tower-NPC suppression for celestial
   monolith filters and adds a real screen-space WaterDistortion overlay + rendered
   temporal equivalence captures. Round 75 composes simultaneous HeatDistortion +
   WaterDistortion offsets in one combined screen pass (rendered equivalence verifies
   combined vs isolated frames). Round 76 uses the newly added decompiled
   `PixelShader.effect`/`.disasm` and `ScreenShader.effect`/`.disasm` (including PRES
   bytecode) to make Aurora and FilterHeatDistortion exact ports with parity tests for
   preshader constants and per-ribbon `uShaderSpecificData`, and upgrades the rendered
   equivalence captures. Round 77 ports exact ScreenShader shader 9 + PRES plus
   PixelShader WaterProcessor shader 22 and WaterDistortionObject shader 21, and wires
   a 3D-mapped WaterShaderData pipeline: fluid coverage/viscosity proxy layer to a
   dedicated coverage SubViewport (`uImage3`), quarter-resolution distortion source +
   WaterProcessor target (`uImage2`), wave-ripple quads, viscosity mask when
   WaveQuality >= 3, and progress accumulation. Round 78 closes the remaining
   WaterShaderData gaps: depth-occluded coverage composite (proxy viewport with 16-bit
   view depth/viscosity + full-scene `hint_depth_texture` post quad; coverage in R,
   viscosity in B), preserved world-scrolled feedback/swap source target, vanilla
   `Ripples.png` ripples plus wet NPC/enemy/boss/projectile/player wave sources, and
   `Filter.Opacity` +/-1/s fade. Round 79 fixes the Sandstorm/Blizzard ScreenShader
   passes against the updated decompiled `ScreenShader.fx`/`.disasm`: the three noise
   taps now use `1.2*uTargetPosition`, `1.4*uTargetPosition` and `uTargetPosition`
   directly instead of UV-space `1.2/imageSize` offsets, and foreground `t2` uses
   `lerp(uIntensity, 1, avg(screen.rgb))` instead of the stale
   `1 - 1.2/imageSize.x` term; parity code assertions and a rendered storm equivalence
   harness (`tests/weather_storm_filter_equivalence.gd`) cover foreground/background
   off/on, panning drift and both storm modes. Actual non-weather monolith screen shader
   visuals remain unimplemented. The irreducible/explicit 3D mappings (static-fluid AABB
   without per-tile liquid arrays, camera-facing 16px tile reconciliation, nearest-Z
   SceneMetrics slab, maxTilesY vertical compression, opaque-depth-only coverage
   occlusion, projected 3D entity wave sizes/velocities, one-shot projectile entry
   ripple approximation) are formally listed for user acceptance rather than claimed
   as vanilla-exact.
6. Rain splashes use baked vanilla `Dust.png` water frames, gfxQuality/waterStyle/
   velocity/alpha/scale/lifecycle, the exact vanilla logical dust screen offset
   `hit - velocity + (2,6)`, and Round 65 keeps post-spawn position/velocity/scale/alpha
   updates in 2D screen pixels with billboard and scale re-projected onto the camera
   weather plane each frame. Solid/wet collision uses the mapped 2x2px / inner 2x1px
   screen rectangles (including partial simulation-cell liquid surface height).
   Round 69 routes solid/wet probe rectangles through explicit 16px tile-index
   enumeration and tile-footprint-to-voxel-cell clipping (static volumes keep exact
   world-AABB clipping). Remaining mapping: `Dust.dustWater()` uses the transitioned 3D
   waterStyle and the weather plane itself is a camera projection of the 2D world plane.

## Irreducible Limits / Acceptance Required

The following items cannot be made vanilla-exact with the currently provided assets and
3D world model; they are explicitly tracked for user asset drop-off / acceptance rather
than silently approximated:

1. **WaterDistortion 3D-mapped render-target pipeline**: shader 9 + PRES and
   WaterProcessor/WaterDistortionObject shader formulas are exact; Round 78 implements
   depth-occluded coverage (proxy depth/viscosity + full-scene depth composite),
   preserved world-scrolled feedback/swap, Ripples.png ripple sprites and wet
   player/NPC/enemy/boss/projectile wave sources, viscosity gate, progress and
   Filter.Opacity +/-1/s fade. Remaining explicit 3D mappings: (a) fluid coverage comes
   from dedicated static-AABB proxy meshes and compares only against opaque scene depth
   (transparent/alpha-tested geometry does not occlude), with coverage stored in target
   R instead of vanilla waterTarget alpha; (b) uImageOffset/uTargetPosition stay 0 and
   uImageSize3 is screen resolution because the coverage/distortion targets are
   screen-aligned in the 3D mapping (world scroll is carried by the feedback delta);
   (c) entity wave sizes/velocities are projected from 3D approximate half-extents, and
   the projectile liquid-entry ripple is a one-shot circle approximation of vanilla
   wetCount ripple queues. Aurora, FilterHeatDistortion and FilterWaterDistortion
   shader formulas all come from the decompiled PRES/effect disassembly.
2. **Static 3D fluid volumes**: continuous world-space AABBs have no vanilla 2D per-tile
   liquid array/16px liquid levels; exact world-AABB clipping against the vanilla inner
   2x1px probe is retained as the faithful 3D mapping while simulation cells use the
   explicit 16px tile grid.
3. **Camera-plane 16px tile reconciliation**: screen rects map to vanilla 16px tile
   indices and tile footprints project back to the 3D weather plane; this is not a literal
   flat 2D tile array.
4. **SceneMetrics / vertical rows**: 169x124x3 nearest-Z slab and bounded vertical span
   linear compression onto vanilla `maxTilesY` remain explicit 3D mappings.
5. **Non-weather monolith screen shaders**: monolith state/toggle/filter gates/tower
   suppression are parity-tested, but the actual screen-space monolith shader visuals
   (Vortex/Nebula/Stardust/Solar/MoonLord etc.) are not rendered.
