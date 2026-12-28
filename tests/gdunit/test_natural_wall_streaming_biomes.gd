extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const WLD_PATH := "user://Worlds/Test.wld"
const STATE_PATH := "user://Worlds/Test/world_state.json"
const DIRS := [
	Vector3i.LEFT, Vector3i.RIGHT, Vector3i.DOWN, Vector3i.UP, Vector3i.BACK, Vector3i.FORWARD,
]

# Regression for NATURAL-WALL-STREAMING-REMAINING-BIOMES:
# NaturalJungleWallStreamer covers the remaining vanilla unsafe natural wall types:
# Stone/Dirt/Ebonstone/Pearlstone/Snow/Grass/CorruptGrass/HallowedGrass/Ice/
# CrimsonGrass/Crimstone/Sandstone/HardenedSand/Marble/Granite/SpiderBlock.
# Non-placeable natural wall ids are exposed through WallCatalog.NaturalWallByItem and
# vanilla Wall_<id>.png sheets; Not the Bees conversion still runs afterwards.

func _write_world(not_the_bees: bool = false) -> void:
	var wld_path := ProjectSettings.globalize_path(WLD_PATH)
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var f := FileAccess.open(wld_path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": "Test",
		"Seed": 2026,
		"WorldSize": "Medium",
		"Difficulty": "Classic",
		"WorldEvil": "Corruption",
		"DrunkWorld": false,
		"GetGoodWorld": false,
		"RemixWorld": false,
		"NotTheBeesWorld": not_the_bees,
		"CreatedAt": "2026-01-01",
	}))
	f.close()

func _spawn_world(not_the_bees: bool = false) -> Array:
	var state_path := ProjectSettings.globalize_path(STATE_PATH)
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	_write_world(not_the_bees)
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
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _assert_six_faces(world: Node, cell: Vector3i, expected_wall: String, expected_texture: String) -> void:
	for dir in DIRS:
		var normal: Vector3i = dir
		assert_bool(world.Walls.HasWall(cell, normal)).override_failure_message(
			"Missing %s wall on %s face %s" % [expected_wall, str(cell), str(normal)]).is_true()
		if not world.Walls.HasWall(cell, normal):
			continue
		assert_str(str(world.Walls.GetWallId(cell, normal))).override_failure_message(
			"Wrong wall id on %s face %s" % [str(cell), str(normal)]).is_equal(expected_wall)
		assert_str(str(world.Walls.GetWallTexturePathForTest(cell, normal))).override_failure_message(
			"Wrong wall texture for %s" % expected_wall).ends_with(expected_texture)

func _cleanup_world_files() -> void:
	for path in [ProjectSettings.globalize_path(WLD_PATH), ProjectSettings.globalize_path(STATE_PATH)]:
		if FileAccess.file_exists(path):
			DirAccess.remove_absolute(path)

func test_remaining_biome_wall_mapping_uses_vanilla_unsafe_wall_ids() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var expectations := {
		"Stone": ["StoneWall", "Wall_1.png"],
		"Dirt": ["DirtWallUnsafe", "Wall_2.png"],
		"Ebonstone": ["EbonstoneWallUnsafe", "Wall_3.png"],
		"Pearlstone": ["PearlstoneWallUnsafe", "Wall_28.png"],
		"Snow": ["SnowWallUnsafe", "Wall_40.png"],
		"Grass": ["GrassWallUnsafe", "Wall_63.png"],
		"CorruptGrass": ["CorruptGrassWallUnsafe", "Wall_69.png"],
		"HallowedGrass": ["HallowedGrassWallUnsafe", "Wall_70.png"],
		"Ice": ["IceWallUnsafe", "Wall_71.png"],
		"PurpleIceBlock": ["IceWallUnsafe", "Wall_71.png"],
		"PinkIceBlock": ["IceWallUnsafe", "Wall_71.png"],
		"RedIceBlock": ["IceWallUnsafe", "Wall_71.png"],
		"CrimsonGrass": ["CrimsonGrassWallUnsafe", "Wall_81.png"],
		"Crimstone": ["CrimstoneWallUnsafe", "Wall_83.png"],
		"Sandstone": ["SandstoneWallUnsafe", "Wall_187.png"],
		"CorruptSandstone": ["SandstoneWallUnsafe", "Wall_187.png"],
		"CrimsonSandstone": ["SandstoneWallUnsafe", "Wall_187.png"],
		"HallowSandstone": ["SandstoneWallUnsafe", "Wall_187.png"],
		"HardenedSand": ["HardenedSandWallUnsafe", "Wall_216.png"],
		"CorruptHardenedSand": ["HardenedSandWallUnsafe", "Wall_216.png"],
		"CrimsonHardenedSand": ["HardenedSandWallUnsafe", "Wall_216.png"],
		"HallowHardenedSand": ["HardenedSandWallUnsafe", "Wall_216.png"],
		"Marble": ["MarbleWallUnsafe", "Wall_178.png"],
		"Granite": ["GraniteWallUnsafe", "Wall_180.png"],
		"SpiderBlock": ["SpiderWallUnsafe", "Wall_62.png"],
	}
	for block_id in expectations:
		var pair: Array = expectations[block_id]
		assert_str(str(world.NaturalJungleWallIdForBlockForTest(str(block_id), 30))).override_failure_message(
			"Wrong natural wall id for %s" % str(block_id)).is_equal(str(pair[0]))
	assert_str(str(world.NaturalJungleWallIdForBlockForTest("Wood", 30))).is_empty()
	assert_str(str(world.NaturalJungleWallIdForBlockForTest("Mud", 30))).is_equal("MudWallUnsafe")

	# Not the Bees wall conversion is applied after the base natural wall mapping.
	assert_str(str(world.NotTheBeesWallIdForTest("StoneWall"))).is_equal("HiveWall")
	assert_str(str(world.NotTheBeesWallIdForTest("DirtWallUnsafe"))).is_equal("DirtWallUnsafe")
	assert_str(str(world.NotTheBeesWallIdForTest("EbonstoneWallUnsafe"))).is_equal("EbonstoneWallUnsafe")
	assert_str(str(world.NotTheBeesWallIdForTest("SnowWallUnsafe"))).is_equal("HiveWall")
	assert_str(str(world.NotTheBeesWallIdForTest("SandstoneWallUnsafe"))).is_equal("SandstoneWallUnsafe")
	assert_str(str(world.NotTheBeesWallIdForTest("HardenedSandWallUnsafe"))).is_equal("HardenedSandWallUnsafe")
	assert_str(str(world.NotTheBeesWallIdForTest("MarbleWallUnsafe"))).is_equal("MarbleWallUnsafe")
	assert_str(str(world.NotTheBeesWallIdForTest("GraniteWallUnsafe"))).is_equal("GraniteWallUnsafe")

	await Helper.dispose_world(self, world)
	_cleanup_world_files()

func test_streamed_patch_places_all_remaining_biome_wall_sheets() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var cases := [
		["Stone", "StoneWall", "Wall_1.png"],
		["Dirt", "DirtWallUnsafe", "Wall_2.png"],
		["Ebonstone", "EbonstoneWallUnsafe", "Wall_3.png"],
		["Pearlstone", "PearlstoneWallUnsafe", "Wall_28.png"],
		["Snow", "SnowWallUnsafe", "Wall_40.png"],
		["Grass", "GrassWallUnsafe", "Wall_63.png"],
		["CorruptGrass", "CorruptGrassWallUnsafe", "Wall_69.png"],
		["HallowedGrass", "HallowedGrassWallUnsafe", "Wall_70.png"],
		["Ice", "IceWallUnsafe", "Wall_71.png"],
		["CrimsonGrass", "CrimsonGrassWallUnsafe", "Wall_81.png"],
		["Crimstone", "CrimstoneWallUnsafe", "Wall_83.png"],
		["Sandstone", "SandstoneWallUnsafe", "Wall_187.png"],
		["HardenedSand", "HardenedSandWallUnsafe", "Wall_216.png"],
		["Marble", "MarbleWallUnsafe", "Wall_178.png"],
		["Granite", "GraniteWallUnsafe", "Wall_180.png"],
		["SpiderBlock", "SpiderWallUnsafe", "Wall_62.png"],
	]
	var tool = world.Terrain.get_voxel_tool()
	tool.value = 0
	tool.do_box(Vector3i(1, 22, 1), Vector3i(14, 26, 14))
	var cells := {}
	for i in range(cases.size()):
		var col: int = i % 4
		var row: int = i / 4
		var cell := Vector3i(2 + col * 3, 24, 2 + row * 3)
		var block_id := str(cases[i][0])
		tool.value = int(world.GetBlockModel(block_id))
		tool.do_box(cell, cell)
		cells[block_id] = cell
	await get_tree().process_frame
	assert_bool(bool(world.IsNaturalJungleWallChunkSeededForTest(0, 1, 0))).is_false()
	var placed := int(world.SeedNaturalJungleWallChunkForTest(0, 1, 0))
	assert_int(placed).override_failure_message(
		"Expected at least 96 exposed remaining-biome wall faces, got %d" % placed).is_greater_equal(96)
	assert_bool(bool(world.IsNaturalJungleWallChunkSeededForTest(0, 1, 0))).is_true()
	for i in range(cases.size()):
		var block_id := str(cases[i][0])
		_assert_six_faces(world, cells[block_id], str(cases[i][1]), str(cases[i][2]))

	await Helper.dispose_world(self, world)
	_cleanup_world_files()

func test_not_the_bees_streaming_converts_new_biome_wall_ids() -> void:
	var holder: Array = await _spawn_world(true)
	var world: Node = holder[0]
	var cases := [
		["Stone", "HiveWall", "Wall_108.png"],
		["Grass", "JungleWallUnsafe", "Wall_64.png"],
		["Snow", "HiveWall", "Wall_108.png"],
		["Ebonstone", "EbonstoneWallUnsafe", "Wall_3.png"],
		["Sandstone", "SandstoneWallUnsafe", "Wall_187.png"],
		["Marble", "MarbleWallUnsafe", "Wall_178.png"],
	]
	var tool = world.Terrain.get_voxel_tool()
	tool.value = 0
	tool.do_box(Vector3i(1, 22, 1), Vector3i(14, 26, 14))
	var cells := {}
	for i in range(cases.size()):
		var cell := Vector3i(2 + i * 2, 24, 6)
		var block_id := str(cases[i][0])
		tool.value = int(world.GetBlockModel(block_id))
		tool.do_box(cell, cell)
		cells[block_id] = cell
	await get_tree().process_frame
	assert_bool(bool(world.IsNaturalJungleWallChunkSeededForTest(0, 1, 0))).is_false()
	var placed := int(world.SeedNaturalJungleWallChunkForTest(0, 1, 0))
	assert_int(placed).override_failure_message(
		"Expected at least 36 exposed Not the Bees biome wall faces, got %d" % placed).is_greater_equal(36)
	assert_bool(bool(world.IsNaturalJungleWallChunkSeededForTest(0, 1, 0))).is_true()
	for i in range(cases.size()):
		var block_id := str(cases[i][0])
		_assert_six_faces(world, cells[block_id], str(cases[i][1]), str(cases[i][2]))

	await Helper.dispose_world(self, world)
	_cleanup_world_files()
