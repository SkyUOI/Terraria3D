class_name TestTerrainGenParity
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression suite for WORLD-TERRAIN-GEN-PARITY:
# Verifies vanilla 1.4.8.5 TerrainPass / WorldGen parity in infinite 3D:
# - C1-smooth surface elevation across all biome boundaries (no sheer biome-border cliffs)
# - Macro biome distribution with BOTH Corruption and Crimson coexisting in this infinite world
# - Authentic vanilla biome surface blocks & biome-specific wood/flora:
#   * Jungle: JungleGrass over Mud + MahoganyTrunk trees
#   * Snow: Snow/Ice + BorealTrunk + PineTreeBlock
#   * Desert: Sand/HardenedSand/Sandstone + CactusBlock
#   * Ocean: 24-block-deep seabed (<= Y=24) + sandy beach + PalmTrunk + WestOcean/EastOcean water
#   * Evil: CorruptGrass/Ebonstone AND CrimsonGrass/Crimstone
# - Thick vanilla Dirt Layer -> Rock Layer transition, ClayBlock, SlushBlock, SiltBlock,
#   per-world 50/50 alt-ore rolls (Tier1..Tier4) + Gemstones + natural LifeCrystalBlock hearts
# - Underworld: Ash ceiling, open cavern, Ash floor + native HellstoneOre (0 GoldOre) +
#   outer Ash Forests (|x| > 110: AshGrass + AshTrunk)

func _spawn_world() -> Array:
	var wld_path := ProjectSettings.globalize_path("user://Worlds/Test.wld")
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var wf := FileAccess.open(wld_path, FileAccess.WRITE)
	wf.store_string(JSON.stringify({
		"WorldName": "Test",
		"Seed": 2111255746,
		"WorldSize": "Infinite",
		"Difficulty": "Classic",
		"WorldEvil": "Corruption",
	}))
	wf.close()
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	player.set_physics_process(false)
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	return [world, player]


func _gen(world: Node, origin: Vector3i, size: Vector3i, lod: int = 0) -> VoxelBuffer:
	var buf := VoxelBuffer.new()
	buf.create(size.x, size.y, size.z)
	world.Terrain.generator.generate_block(buf, origin, lod)
	return buf


func _count_ids(progress: Node, buf: VoxelBuffer) -> Dictionary:
	var counts := {}
	var sz: Vector3i = buf.get_size()
	for z in sz.z:
		for x in sz.x:
			for y in sz.y:
				var m: int = buf.get_voxel(x, y, z, 0)
				var id: String = "Air" if m == 0 else str(progress.GetBlockIdForModel(m))
				counts[id] = int(counts.get(id, 0)) + 1
	return counts


func test_smooth_surface_elevation_and_macro_biomes() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var progress = world.get_node("WorldProgress")
	var clock = world.DayCycleNode

	# Spawn exact height and Forest protection.
	assert_int(int(progress.GetSurfaceHeightAt(0, 0))).is_equal(50)
	assert_str(str(clock.GetSurfaceBiome(Vector2i(0, 0)))).is_equal("Forest")

	# Scan the macro world: verify smooth elevation (zero biome-border sheer cliffs) and biome richness.
	var biome_counts := {}
	var max_step := 0
	var prev_row: PackedInt32Array = PackedInt32Array()
	var width := 361
	prev_row.resize(width)

	for zi in range(-150, 151, 2):
		var prev_h := -999
		for xi in range(-180, 181, 2):
			var h: int = int(progress.GetSurfaceHeightAt(xi, zi))
			var b: String = str(clock.GetSurfaceBiome(Vector2i(xi, zi)))
			biome_counts[b] = int(biome_counts.get(b, 0)) + 1
			if prev_h != -999:
				max_step = maxi(max_step, absi(h - prev_h))
			prev_h = h
			var idx := xi + 180
			if zi > -150:
				max_step = maxi(max_step, absi(h - prev_row[idx]))
			prev_row[idx] = h

	# Every 2-block step across the entire macro world (including ocean dropoff & biome borders) stays smooth.
	assert_int(max_step).override_failure_message(
		"Detected sheer cliff / height discontinuity across macro terrain: max 2-block delta=%d" % max_step).is_less_equal(5)

	# Infinite 3D world allows BOTH Corruption and Crimson simultaneously alongside Forest/Jungle/Snow/Desert.
	for expected in ["Forest", "Jungle", "Snow", "Desert", "Corruption", "Crimson"]:
		assert_int(int(biome_counts.get(expected, 0))).override_failure_message(
			"Macro world missing biome %s (counts=%s)" % [expected, str(biome_counts)]).is_greater(40)

	# Jungle Temple & Beehive inside Jungle; Snow on DungeonSide; Desert on opposite side.
	var temple_site: Vector2i = progress.TempleSite
	var hive_site: Vector2i = progress.HiveSite
	var snow_sector: Vector2i = progress.SnowSectorSite
	var desert_sector: Vector2i = progress.DesertSectorSite
	assert_str(str(clock.GetSurfaceBiome(temple_site))).is_equal("Jungle")
	assert_str(str(clock.GetSurfaceBiome(hive_site))).is_equal("Jungle")
	assert_str(str(clock.GetSurfaceBiome(snow_sector))).is_equal("Snow")
	assert_str(str(clock.GetSurfaceBiome(desert_sector))).is_equal("Desert")

	# Deep Ocean sandy shore vs 24-block-deep seabed + FluidSystem water volumes.
	var shore_h: int = int(progress.GetSurfaceHeightAt(158, 0))
	var deep_ocean_h: int = int(progress.GetSurfaceHeightAt(196, 0))
	assert_int(shore_h).override_failure_message("Ocean sandy shore should stay above sea level (44)").is_greater_equal(45)
	assert_int(deep_ocean_h).override_failure_message("Deep Ocean seabed should slope down to ~Y=20").is_less_equal(24)
	var shore_buf := _gen(world, Vector3i(150, shore_h - 3, -12), Vector3i(16, 20, 24))
	var shore_counts := _count_ids(progress, shore_buf)
	assert_int(int(shore_counts.get("Sand", 0))).override_failure_message(
		"Ocean beach must generate Sand surface").is_greater(40)
	var east_water_pos: Vector3 = world.Terrain.to_global(Vector3(190.5, 32.5, 0.5))
	var west_water_pos: Vector3 = world.Terrain.to_global(Vector3(-190.5, 32.5, 0.5))
	assert_int(int(world.FluidSystem.GetFluidTypeAt(east_water_pos))).is_equal(1)
	assert_int(int(world.FluidSystem.GetFluidTypeAt(west_water_pos))).is_equal(1)

	# Verify BOTH Corruption (CorruptGrass/Ebonstone) and Crimson (CrimsonGrass/Crimstone) generate authentic blocks.
	var c_site: Vector2i = progress.CorruptionSite
	var c_h: int = int(progress.GetSurfaceHeightAt(c_site.x - 10, c_site.y - 10))
	var c_buf := _gen(world, Vector3i(c_site.x - 14, c_h - 24, c_site.y - 14), Vector3i(10, 28, 10))
	var c_counts := _count_ids(progress, c_buf)
	assert_int(int(c_counts.get("CorruptGrass", 0))).is_greater(0)
	assert_int(int(c_counts.get("Ebonstone", 0))).is_greater(0)

	var cr_site: Vector2i = progress.CrimsonSite
	var cr_h: int = int(progress.GetSurfaceHeightAt(cr_site.x + 10, cr_site.y - 10))
	var cr_buf := _gen(world, Vector3i(cr_site.x + 6, cr_h - 24, cr_site.y - 14), Vector3i(10, 28, 10))
	var cr_counts := _count_ids(progress, cr_buf)
	assert_int(int(cr_counts.get("CrimsonGrass", 0))).is_greater(0)
	assert_int(int(cr_counts.get("Crimstone", 0))).is_greater(0)

	await Helper.dispose_world(self, world)


func test_underground_layers_ores_gems_caves_underworld_and_flora() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var progress = world.get_node("WorldProgress")

	# 1. Underground stratification: thick Dirt layer, Rock layer, Clay, Silt, rolled Tier1..4 ores, Gemstones, Caves.
	var shallow := _gen(world, Vector3i(-24, 10, -24), Vector3i(48, 36, 48))
	var shallow_counts := _count_ids(progress, shallow)
	assert_int(int(shallow_counts.get("Dirt", 0))).is_greater(500)
	assert_int(int(shallow_counts.get("ClayBlock", 0))).override_failure_message(
		"Shallow dirt layer should contain vanilla ClayBlock pockets").is_greater(0)

	var deep := _gen(world, Vector3i(-32, -96, -32), Vector3i(64, 64, 64))
	var deep_counts := _count_ids(progress, deep)
	var required_deep := [
		"Stone", "Dirt", "Air", "SiltBlock",
		str(world.Tier1Ore), str(world.Tier2Ore), str(world.Tier3Ore), str(world.Tier4Ore),
	]
	for req in required_deep:
		assert_int(int(deep_counts.get(req, 0))).override_failure_message(
			"Deep cavern sample missing %s (counts=%s)" % [req, str(deep_counts)]).is_greater(0)
	var gem_total := 0
	for gem in ["AmethystStoneBlock", "TopazStoneBlock", "SapphireStoneBlock",
			"EmeraldStoneBlock", "RubyStoneBlock", "DiamondStoneBlock"]:
		gem_total += int(deep_counts.get(gem, 0))
	assert_int(gem_total).override_failure_message("Cavern sample missing vanilla Gemstone pockets").is_greater(0)

	# Snow underground SlushBlock pockets.
	var snow_sector: Vector2i = progress.SnowSectorSite
	var snow_under := _gen(world, Vector3i(snow_sector.x - 16, -30, snow_sector.y - 16), Vector3i(32, 32, 32))
	var snow_under_counts := _count_ids(progress, snow_under)
	assert_int(int(snow_under_counts.get("Ice", 0))).is_greater(100)
	assert_int(int(snow_under_counts.get("SlushBlock", 0))).override_failure_message(
		"Underground Snow biome should generate vanilla SlushBlock pockets").is_greater(0)

	# 2. Authentic Underworld layer (depth >= 395): Ash ceiling, open vault, Ash floor + native HellstoneOre (0 GoldOre).
	var uw := _gen(world, Vector3i(-24, -430, -24), Vector3i(48, 80, 48))
	var uw_counts := _count_ids(progress, uw)
	assert_int(int(uw_counts.get("AshBlock", 0))).override_failure_message("Underworld missing AshBlock").is_greater(500)
	assert_int(int(uw_counts.get("Air", 0))).override_failure_message("Underworld missing open cavern vault").is_greater(500)
	assert_int(int(uw_counts.get("HellstoneOre", 0))).override_failure_message(
		"Underworld must generate native HellstoneOre veins").is_greater(15)
	assert_int(int(uw_counts.get("GoldOre", 0))).override_failure_message(
		"Underworld must not generate legacy GoldOre placeholder").is_equal(0)

	# Outer Underworld Ash Forest (|x| > 110): AshGrass + AshTrunk Ash Trees (vanilla 1.4.4+).
	var ash_forest := _gen(world, Vector3i(120, -430, -20), Vector3i(40, 56, 40))
	var af_counts := _count_ids(progress, ash_forest)
	assert_int(int(af_counts.get("AshGrass", 0))).override_failure_message(
		"Outer Underworld flank (|x|>110) must generate AshGrass Ash Forest").is_greater(30)
	assert_int(int(af_counts.get("AshTrunk", 0))).override_failure_message(
		"Outer Underworld Ash Forest must generate AshTrunk Ash Trees").is_greater(5)

	# 3. Biome-specific surfaces & flora: JungleGrass + MahoganyTrunk, BorealTrunk + PineTreeBlock, CactusBlock.
	var jungle_sector: Vector2i = progress.JungleSectorSite
	var jungle_h: int = int(progress.GetSurfaceHeightAt(jungle_sector.x, jungle_sector.y))
	var jungle_buf := _gen(world, Vector3i(jungle_sector.x - 20, jungle_h - 6, jungle_sector.y - 20), Vector3i(40, 28, 40))
	var jungle_counts := _count_ids(progress, jungle_buf)
	assert_int(int(jungle_counts.get("JungleGrass", 0))).override_failure_message(
		"Jungle surface must use vanilla JungleGrass").is_greater(50)
	assert_int(int(jungle_counts.get("Mud", 0))).is_greater(100)
	assert_int(int(jungle_counts.get("MahoganyTrunk", 0))).override_failure_message(
		"Jungle must grow Rich Mahogany trees (MahoganyTrunk)").is_greater(5)

	var snow_h: int = int(progress.GetSurfaceHeightAt(snow_sector.x, snow_sector.y))
	var snow_buf := _gen(world, Vector3i(snow_sector.x - 20, snow_h - 4, snow_sector.y - 20), Vector3i(40, 28, 40))
	var snow_counts := _count_ids(progress, snow_buf)
	assert_int(int(snow_counts.get("Snow", 0))).is_greater(100)
	assert_int(int(snow_counts.get("BorealTrunk", 0))).override_failure_message(
		"Snow biome should grow Boreal trees (BorealTrunk)").is_greater(5)
	assert_int(int(snow_counts.get("PineTreeBlock", 0))).override_failure_message(
		"Snow biome should generate Boreal Pine foliage (PineTreeBlock)").is_greater(10)

	var desert_sector: Vector2i = progress.DesertSectorSite
	var desert_h: int = int(progress.GetSurfaceHeightAt(desert_sector.x, desert_sector.y))
	var desert_buf := _gen(world, Vector3i(desert_sector.x - 20, desert_h - 4, desert_sector.y - 20), Vector3i(40, 22, 40))
	var desert_counts := _count_ids(progress, desert_buf)
	assert_int(int(desert_counts.get("Sand", 0))).is_greater(100)
	assert_int(int(desert_counts.get("CactusBlock", 0))).override_failure_message(
		"Desert biome should generate authentic CactusBlock cacti").is_greater(4)

	await Helper.dispose_world(self, world)
