extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func test_world_style_runtime_assets_exist_without_vanilla_resource_dependency() -> void:
	var required_files := [
		"res://resources/images/world_style/sky_gradient.png",
		"res://resources/images/world_style/clouds_far.png",
		"res://resources/images/world_style/clouds_near.png",
		"res://resources/images/world_style/Sun.png",
		"res://resources/images/world_style/Moon_0.png",
		"res://resources/images/world_style/Tiles_5.png",
		"res://resources/images/world_style/Tiles_323.png",
		"res://resources/images/world_style/pano_forest.png",
		"res://resources/images/world_style/pano_corrupt.png",
		"res://resources/images/world_style/pano_crimson.png",
		"res://resources/images/world_style/pano_desert.png",
		"res://resources/images/world_style/pano_snow.png",
		"res://resources/images/world_style/pano_ocean.png",
		"res://resources/images/world_style/pano_jungle.png",
		"res://resources/images/world_style/pano_hallow.png",
		"res://resources/images/world_style/pano_underworld.png",
	]
	for path in required_files:
		assert_bool(ResourceLoader.exists(path)).override_failure_message(
			"Missing baked runtime world style asset: " + path).is_true()

func test_daycycle_linear_tonemap_sky_backdrop_and_vanilla_palette() -> void:
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var cycle = world.DayCycleNode
	var env: Environment = world.get_node("WorldEnvironment").environment

	# Vanilla Terraria preserves vivid pixel-art colors with Linear tonemapping (not ACES).
	assert_int(int(env.tonemap_mode)).is_equal(int(Environment.TONE_MAPPER_LINEAR))

	# Sky backdrop child is wired by DayCycle and tracks biome switches cleanly.
	assert_object(cycle.SkyBackdrop).is_not_null()
	cycle.TimeFrozen = true
	cycle.SetMinutes(720.0)
	var hor: Color = cycle.SkyHorizonColorForTest
	# Background_0.png midday horizon is vivid periwinkle blue (B clearly dominates R/G).
	assert_bool(hor.b > 0.85 and hor.b > hor.g and hor.g > hor.r).override_failure_message(
		"Midday sky horizon should match vanilla Background_0 blue, got %s" % str(hor)).is_true()

	for biome in ["Forest", "Corruption", "Desert", "Snow", "Ocean", "Jungle"]:
		cycle.ForceVisualBiomeForTest(biome)
		assert_str(str(cycle.ActiveVisualBiome)).is_equal(biome)
		assert_str(str(cycle.SkyBackdrop.ActiveBiome)).is_equal(biome)

	# Baseline post-process fog remains disabled for event_atmosphere parity.
	cycle.AdvancePostProcessForTest(1.0)
	assert_bool(bool(cycle.PostProcessFogActive)).is_false()

	# Lighting rebuild uploads both 3D light grid and biome foliage tint map.
	world.Lighting.RebuildNow()
	assert_bool(bool(world.Lighting.HasLightVolume)).is_true()

	await Helper.dispose_world(self, world)
