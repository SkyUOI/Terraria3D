extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const WLD_PATH := "user://Worlds/Test.wld"
const STATE_PATH := "user://Worlds/Test/world_state.json"

# Regression for NOT-THE-BEES-REMNANT-FLUIDS-AND-FINISHGEN:
# - Remix+NotBees fluids: central 20% + outer 1/7 strips (oceans) stay Water,
#   central-strip non-central SkyLake1 becomes Honey, SkyLake2 stays Water.
# - FinishNotTheBees: For the Worthy + Not the Bees converts HellstoneBrick (76)
#   to CrispyHoneyBlock (230) everywhere including Underworld ruined houses;
#   JungleGrass near Ebonstone/Crimson becomes Corrupt/Crimson grass; exposed Mud
#   spreads JungleGrass above or MushroomGrass below the lavaLine depth mapping.

func _write_world(get_good: bool, remix: bool, not_the_bees: bool) -> void:
	var wld_path := ProjectSettings.globalize_path(WLD_PATH)
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var f := FileAccess.open(wld_path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": "Test",
		"Seed": 2026,
		"WorldSize": "Infinite",
		"Difficulty": "Classic",
		"WorldEvil": "Corruption",
		"DrunkWorld": false,
		"GetGoodWorld": get_good,
		"RemixWorld": remix,
		"NotTheBeesWorld": not_the_bees,
		"CreatedAt": "2026-01-01",
	}))
	f.close()

func _spawn_world(get_good: bool, remix: bool, not_the_bees: bool) -> Array:
	var state_path := ProjectSettings.globalize_path(STATE_PATH)
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	_write_world(get_good, remix, not_the_bees)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _scan_counts(world: Node, origin: Vector3i, size: Vector3i) -> Dictionary:
	var buf := VoxelBuffer.new()
	buf.create(size.x, size.y, size.z)
	world.Terrain.generator.generate_block(buf, origin, 0)
	var progress = world.get_node("WorldProgress")
	var counts := {}
	for z in size.z:
		for x in size.x:
			for y in size.y:
				var m := int(buf.get_voxel(x, y, z, 0))
				if m == 0:
					continue
				var id := str(progress.GetBlockIdForModel(m))
				counts[id] = int(counts.get(id, 0)) + 1
	return counts

func _cleanup_world_files() -> void:
	for path in [ProjectSettings.globalize_path(WLD_PATH), ProjectSettings.globalize_path(STATE_PATH)]:
		if FileAccess.file_exists(path):
			DirAccess.remove_absolute(path)

func test_remix_not_bees_central_fluid_conversion_and_strip_preservation() -> void:
	var holder: Array = await _spawn_world(true, true, true)
	var world: Node = holder[0]
	var fluids = world.FluidSystem
	assert_int(int(fluids.FluidVolumeType("SkyLake"))).override_failure_message(
		"Remix+NotBees central-strip non-central SkyLake1 must convert to Honey (3)").is_equal(3)
	assert_int(int(fluids.FluidVolumeType("SkyLake2"))).override_failure_message(
		"Remix+NotBees central SkyLake2 must stay Water (1)").is_equal(1)
	assert_int(int(fluids.FluidVolumeType("WestOcean"))).override_failure_message(
		"Remix+NotBees outer 1/7 strip WestOcean must stay Water (1)").is_equal(1)
	assert_int(int(fluids.FluidVolumeType("EastOcean"))).is_equal(1)
	assert_int(int(fluids.FluidVolumeType("ForestPond"))).is_equal(1)
	assert_int(int(fluids.FluidVolumeType("JungleHiveHoney"))).is_equal(3)
	assert_int(int(fluids.FluidVolumeType("UnderworldLava"))).is_equal(2)
	await Helper.dispose_world(self, world)
	_cleanup_world_files()

func test_for_the_worthy_hellstone_brick_finish_and_evil_grass_near_chasms() -> void:
	var holder: Array = await _spawn_world(true, false, true)
	var world: Node = holder[0]
	var progress = world.get_node("WorldProgress")
	var ds_sign: int = int(progress.PlanDungeonSide)
	var dungeon_ocean := "EastOcean" if ds_sign >= 0 else "WestOcean"
	var opposite_ocean := "WestOcean" if ds_sign >= 0 else "EastOcean"
	var fluids = world.FluidSystem
	assert_int(int(fluids.FluidVolumeType(opposite_ocean))).is_equal(3)
	assert_int(int(fluids.FluidVolumeType(dungeon_ocean))).is_equal(1)
	assert_int(int(fluids.FluidVolumeType("SkyLake"))).is_equal(3)
	assert_int(int(fluids.FluidVolumeType("SkyLake2"))).is_equal(1)

	# Vanilla FinishNotTheBees: TileID 76 HellstoneBrick -> 230 CrispyHoneyBlock for FTW.
	var hf: Vector2i = progress.HellFortSite
	var floor_y := int(world.HellFortFloorY)
	var fort_counts := _scan_counts(world, Vector3i(hf.x - 7, floor_y + 4, hf.y - 7), Vector3i(15, 9, 15))
	assert_int(int(fort_counts.get("CrispyHoneyBlock", 0))).override_failure_message(
		"FTW+NotBees HellstoneBrick must convert to CrispyHoneyBlock, got %s" % str(fort_counts)).is_greater(20)
	assert_int(int(fort_counts.get("HellstoneBrick", 0))).override_failure_message(
		"FTW+NotBees must remove HellstoneBrick in Underworld houses").is_equal(0)

	# FinishNotTheBees evil jungle grass within 20 tiles of Corruption/Crimson chasms.
	var corr_site: Vector2i = progress.CorruptionSite
	var corrupt_top := int(world.CorruptionSurfaceY)
	var corrupt_counts := _scan_counts(world, Vector3i(corr_site.x - 10, corrupt_top - 8, corr_site.y - 10), Vector3i(22, 12, 21))
	assert_int(int(corrupt_counts.get("CorruptJungleGrass", 0))).override_failure_message(
		"JungleGrass near Corruption chasm must become CorruptJungleGrass, got %s" % str(corrupt_counts)).is_greater(0)
	var crim_site: Vector2i = progress.CrimsonSite
	var crimson_top := int(world.CrimsonSurfaceY)
	var crimson_counts := _scan_counts(world, Vector3i(crim_site.x - 10, crimson_top - 8, crim_site.y - 10), Vector3i(22, 12, 21))
	assert_int(int(crimson_counts.get("CrimsonJungleGrass", 0))).override_failure_message(
		"JungleGrass near Crimson chasm must become CrimsonJungleGrass, got %s" % str(crimson_counts)).is_greater(0)

	# Spawn-area surface stays JungleGrass/Mud (not evil), exposed cave mud grows grass.
	var surf := int(progress.GetSurfaceHeightAt(-20, 30))
	var spawn_surface := _scan_counts(world, Vector3i(-30, surf - 12, 20), Vector3i(21, 15, 21))
	assert_int(int(spawn_surface.get("JungleGrass", 0))).is_greater(10)
	assert_int(int(spawn_surface.get("CorruptGrass", 0))).is_equal(0)
	assert_int(int(spawn_surface.get("CrimsonGrass", 0))).is_equal(0)
	assert_int(int(spawn_surface.get("CorruptJungleGrass", 0))).is_equal(0)
	assert_int(int(spawn_surface.get("CrimsonJungleGrass", 0))).is_equal(0)

	await Helper.dispose_world(self, world)
	_cleanup_world_files()

func test_normal_not_the_bees_keeps_hellstone_brick() -> void:
	var holder: Array = await _spawn_world(false, false, true)
	var world: Node = holder[0]
	var progress = world.get_node("WorldProgress")
	var hf: Vector2i = progress.HellFortSite
	var floor_y := int(world.HellFortFloorY)
	var fort_counts := _scan_counts(world, Vector3i(hf.x - 7, floor_y + 4, hf.y - 7), Vector3i(15, 9, 15))
	assert_int(int(fort_counts.get("HellstoneBrick", 0))).override_failure_message(
		"Non-FTW Not the Bees must keep HellstoneBrick, got %s" % str(fort_counts)).is_greater(0)
	assert_int(int(fort_counts.get("CrispyHoneyBlock", 0))).is_equal(0)
	await Helper.dispose_world(self, world)
	_cleanup_world_files()
