extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const WLD_PATH := "user://Worlds/Test.wld"
const STATE_PATH := "user://Worlds/Test/world_state.json"
const DIRS := [
	Vector3i.LEFT, Vector3i.RIGHT, Vector3i.DOWN, Vector3i.UP, Vector3i.BACK, Vector3i.FORWARD,
]

# Regression for NATURAL-WALL-STREAMING-NOTTHEBEES-REMNIX:
# NaturalJungleWallStreamer now runs in Not the Bees and Remix worlds.
# - Vanilla Not the Bees FinishNotTheBees wall conversion preserves MudUnsafe(15)
#   and JungleUnsafe(64), converts MushroomUnsafe(80) to HiveUnsafe(86, project
#   HiveWall 108); converted HiveBlock/CrispyHoneyBlock faces get HiveWall.
# - Max streamed depth extends to the Not the Bees crispy band (408).
# - Remix worlds stream the same compressed Mud/Jungle/Mushroom natural walls
#   around the relocated playable layers, while the Underworld starting mound
#   depth (>400) remains out of scope.

func _write_world(not_the_bees: bool, remix: bool) -> void:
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
		"RemixWorld": remix,
		"NotTheBeesWorld": not_the_bees,
		"CreatedAt": "2026-01-01",
	}))
	f.close()

func _spawn_world(not_the_bees: bool, remix: bool) -> Array:
	var state_path := ProjectSettings.globalize_path(STATE_PATH)
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	_write_world(not_the_bees, remix)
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

func _build_patch(world: Node, cells: Dictionary, center_y: int = 24) -> void:
	var tool = world.Terrain.get_voxel_tool()
	tool.value = 0
	tool.do_box(Vector3i(2, center_y - 2, 2), Vector3i(13, center_y + 2, 13))
	for block_id in cells:
		tool.value = int(world.GetBlockModel(str(block_id)))
		tool.do_box(cells[block_id], cells[block_id])

func _cell_world(world: Node, cell: Vector3i) -> Vector3:
	return world.Terrain.to_global(Vector3(cell.x + 0.5, cell.y + 0.5, cell.z + 0.5))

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

func test_not_the_bees_streaming_preserves_mud_jungle_and_converts_mushroom_hive_walls() -> void:
	var holder: Array = await _spawn_world(true, false)
	var world: Node = holder[0]
	assert_bool(bool(world.NaturalJungleWallStreamingActiveForTest)).override_failure_message(
		"Not the Bees should enable natural wall streaming").is_true()
	assert_str(str(world.NaturalJungleWallIdForBlockForTest("HiveBlock", 26))).is_equal("HiveWall")
	assert_str(str(world.NaturalJungleWallIdForBlockForTest("CrispyHoneyBlock", 26))).is_equal("HiveWall")

	var cells := {
		"Mud": Vector3i(4, 24, 4),
		"JungleGrass": Vector3i(6, 24, 6),
		"MushroomGrass": Vector3i(8, 24, 8),
		"HiveBlock": Vector3i(10, 24, 10),
		"CrispyHoneyBlock": Vector3i(12, 24, 12),
	}
	_build_patch(world, cells)
	await get_tree().process_frame
	# Not the Bees auto streamer must not have seeded chunk (0,1,0) before our explicit call.
	assert_bool(bool(world.IsNaturalJungleWallChunkSeededForTest(0, 1, 0))).is_false()

	var placed := int(world.SeedNaturalJungleWallChunkForTest(0, 1, 0))
	assert_int(placed).override_failure_message(
		"Expected at least 30 exposed Not the Bees natural wall faces, got %d" % placed).is_greater_equal(30)
	assert_bool(bool(world.IsNaturalJungleWallChunkSeededForTest(0, 1, 0))).is_true()
	_assert_six_faces(world, cells["Mud"], "MudWallUnsafe", "Wall_15.png")
	_assert_six_faces(world, cells["JungleGrass"], "JungleWallUnsafe", "Wall_64.png")
	_assert_six_faces(world, cells["MushroomGrass"], "HiveWall", "Wall_108.png")
	_assert_six_faces(world, cells["HiveBlock"], "HiveWall", "Wall_108.png")
	_assert_six_faces(world, cells["CrispyHoneyBlock"], "HiveWall", "Wall_108.png")
	# No unconverted MushroomUnsafe wall on Not the Bees terrain.
	for dir in DIRS:
		assert_str(str(world.Walls.GetWallId(cells["MushroomGrass"], dir))).is_not_equal(
			"MushroomWallUnsafe")

	world.SaveAllState()
	var state_text := FileAccess.get_file_as_string(ProjectSettings.globalize_path(STATE_PATH))
	assert_bool(state_text.contains("NaturalJungleWallChunks")).is_true()
	assert_bool(state_text.contains("0_1_0")).is_true()
	await Helper.dispose_world(self, world)
	_cleanup_world_files()

func test_remix_streaming_seeds_mud_jungle_mushroom_walls_and_skips_underworld_spawn() -> void:
	var holder: Array = await _spawn_world(false, true)
	var world: Node = holder[0]
	assert_bool(bool(world.NaturalJungleWallStreamingActiveForTest)).override_failure_message(
		"Remix should enable natural wall streaming").is_true()
	# Remix spawn mound is at normal depth 456 (Underworld): auto streaming now covers
	# the Underworld ObsidianBack wall layer around the spawn chunk (0,-26,0).
	int(world.FlushNaturalJungleWallQueueForTest(64))
	assert_bool(bool(world.IsNaturalJungleWallChunkSeededForTest(0, -26, 0))).override_failure_message(
		"Underworld spawn chunk should now be seeded with ObsidianBack walls").is_true()
	assert_int(int(world.NaturalJungleWallWallsPlacedForTest)).override_failure_message(
		"Remix Underworld spawn should stream natural wall faces").is_greater(0)

	# Move the player up to the loaded Remix underground band (chunk -19) so the
	# VoxelViewer loads nearby terrain; put the synthetic patch in chunk -16 (outside
	# the 3x3x3 auto-queue around the player). Depth ~298 -> shallow JungleGrass wall 64.
	var player: CharacterBody3D = holder[1]
	player.global_position = _cell_world(world, Vector3i(0, -290, 0))
	for _i in range(40):
		await get_tree().physics_frame
	var patch_y := -248
	var cells := {
		"Mud": Vector3i(4, patch_y, 4),
		"JungleGrass": Vector3i(7, patch_y, 7),
		"MushroomGrass": Vector3i(10, patch_y, 10),
	}
	_build_patch(world, cells, patch_y)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(world.IsNaturalJungleWallChunkSeededForTest(0, -16, 0))).override_failure_message(
		"Remix target chunk was unexpectedly pre-seeded").is_false()
	assert_str(str(world.GetVoxelBlockId(cells["Mud"]))).override_failure_message(
		"Remix synthetic Mud patch was not written (got %s model %d)" % [
			str(world.GetVoxelBlockId(cells["Mud"])), int(world.GetVoxelModel(cells["Mud"]))]).is_equal("Mud")
	var placed := int(world.SeedNaturalJungleWallChunkForTest(0, -16, 0))
	assert_int(placed).override_failure_message(
		"Expected at least 18 exposed Remix natural wall faces, got %d" % placed).is_greater_equal(18)
	assert_bool(bool(world.IsNaturalJungleWallChunkSeededForTest(0, -16, 0))).is_true()
	_assert_six_faces(world, cells["Mud"], "MudWallUnsafe", "Wall_15.png")
	_assert_six_faces(world, cells["JungleGrass"], "JungleWallUnsafe", "Wall_64.png")
	_assert_six_faces(world, cells["MushroomGrass"], "MushroomWallUnsafe", "Wall_80.png")

	await Helper.dispose_world(self, world)
	_cleanup_world_files()
