extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const WLD_PATH := "user://Worlds/Test.wld"
const STATE_PATH := "user://Worlds/Test/world_state.json"
const DIRS := [
	Vector3i.LEFT, Vector3i.RIGHT, Vector3i.DOWN, Vector3i.UP, Vector3i.BACK, Vector3i.FORWARD,
]

# Regression for NATURAL-JUNGLE-MUD-WALL-STREAMING:
# Vanilla WorldGen natural jungle/mud areas have background wall layers:
# - Mud faces -> MudUnsafe(15) (Wall_15.png);
# - shallow JungleGrass faces -> JungleUnsafe(64) (Wall_64.png); deep faces switch to
#   MudUnsafe(15) near/below the deep lava band (vanilla lavaLine - 50);
# - Glowing Mushroom faces -> MushroomUnsafe(80) (Wall_80.png).
# NaturalJungleWallStreamer queues 16^3 chunks around the player, places air-facing wall
# panels once, persists seeded chunk keys so hammered removals stay removed on reload, and
# only runs for normal/Drunk/GetGood worlds (Remix/Not the Bees keep dedicated passes).

func _write_world() -> void:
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
		"NotTheBeesWorld": false,
		"CreatedAt": "2026-01-01",
	}))
	f.close()

func _spawn_world(clear_state: bool = true) -> Array:
	var state_path := ProjectSettings.globalize_path(STATE_PATH)
	if clear_state:
		if FileAccess.file_exists(state_path):
			DirAccess.remove_absolute(state_path)
		_write_world()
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

func _cell_world(world: Node, cell: Vector3i) -> Vector3:
	return world.Terrain.to_global(Vector3(cell.x + 0.5, cell.y + 0.5, cell.z + 0.5))

func _build_underground_patch(world: Node) -> Dictionary:
	# Carve an air pocket inside chunk (0,1,0) (y 16..31, depth 19..34 at spawn) and
	# place three natural blocks with all six faces exposed.
	var min_cell := Vector3i(2, 22, 2)
	var max_cell := Vector3i(12, 26, 12)
	var tool = world.Terrain.get_voxel_tool()
	tool.value = 0
	tool.do_box(min_cell, max_cell)
	var cells := {
		"Mud": Vector3i(4, 24, 4),
		"JungleGrass": Vector3i(7, 24, 7),
		"MushroomGrass": Vector3i(10, 24, 10),
	}
	for block_id in cells:
		tool.value = int(world.GetBlockModel(str(block_id)))
		tool.do_box(cells[block_id], cells[block_id])
	return cells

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

func test_natural_jungle_mud_wall_mapping_and_persistence() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	assert_bool(bool(world.NaturalJungleWallStreamingActiveForTest)).override_failure_message(
		"Normal world should enable natural jungle wall streaming").is_true()

	# Static mapping check for the deep threshold (MudUnsafe 15 at/under depth 310).
	assert_str(str(world.NaturalJungleWallIdForBlockForTest("Mud", 26))).is_equal("MudWallUnsafe")
	assert_str(str(world.NaturalJungleWallIdForBlockForTest("JungleGrass", 309))).is_equal("JungleWallUnsafe")
	assert_str(str(world.NaturalJungleWallIdForBlockForTest("JungleGrass", 310))).is_equal("MudWallUnsafe")
	assert_str(str(world.NaturalJungleWallIdForBlockForTest("MushroomGrass", 26))).is_equal("MushroomWallUnsafe")
	assert_str(str(world.NaturalJungleWallIdForBlockForTest("GlowingMushroomBlock", 26))).is_equal("MushroomWallUnsafe")
	# Remaining natural biomes now stream too (NATURAL-WALL-STREAMING-REMAINING-BIOMES);
	# non-terrain blocks such as Wood remain unmapped.
	assert_str(str(world.NaturalJungleWallIdForBlockForTest("Stone", 26))).is_equal("StoneWall")
	assert_str(str(world.NaturalJungleWallIdForBlockForTest("Wood", 26))).is_empty()

	var cells := _build_underground_patch(world)
	await get_tree().process_frame
	assert_bool(bool(world.IsNaturalJungleWallChunkSeededForTest(0, 1, 0))).override_failure_message(
		"Chunk should not be seeded before streaming").is_false()

	var placed := int(world.SeedNaturalJungleWallChunkForTest(0, 1, 0))
	assert_int(placed).override_failure_message(
		"Expected at least 18 exposed natural wall faces, got %d" % placed).is_greater_equal(18)
	assert_bool(bool(world.IsNaturalJungleWallChunkSeededForTest(0, 1, 0))).is_true()
	_assert_six_faces(world, cells["Mud"], "MudWallUnsafe", "Wall_15.png")
	_assert_six_faces(world, cells["JungleGrass"], "JungleWallUnsafe", "Wall_64.png")
	_assert_six_faces(world, cells["MushroomGrass"], "MushroomWallUnsafe", "Wall_80.png")

	# Already seeded chunk is not processed again and removed walls are not re-placed on reload.
	assert_int(int(world.SeedNaturalJungleWallChunkForTest(0, 1, 0))).is_equal(0)
	var mud_cell: Vector3i = cells["Mud"]
	var removed_normal := Vector3i.BACK
	var kept_normal := Vector3i.RIGHT
	assert_bool(world.Walls.RemoveWall(mud_cell, removed_normal)).is_true()
	world.SaveAllState()
	var state_text := FileAccess.get_file_as_string(ProjectSettings.globalize_path(STATE_PATH))
	assert_bool(state_text.contains("NaturalJungleWallChunks")).override_failure_message(
		"world_state.json must persist seeded natural wall chunks").is_true()
	await Helper.dispose_world(self, world)

	var reloaded: Array = await _spawn_world(false)
	var world2: Node = reloaded[0]
	assert_bool(bool(world2.IsNaturalJungleWallChunkSeededForTest(0, 1, 0))).override_failure_message(
		"Seeded chunk key must load from world state").is_true()
	assert_bool(world2.Walls.HasWall(mud_cell, removed_normal)).override_failure_message(
		"Removed natural wall must not respawn after reload").is_false()
	assert_bool(world2.Walls.HasWall(mud_cell, kept_normal)).override_failure_message(
		"Remaining natural walls should load with the save").is_true()
	# Flushing the automatic queue around spawn must not reseed the persisted chunk.
	int(world2.FlushNaturalJungleWallQueueForTest(64))
	assert_bool(world2.Walls.HasWall(mud_cell, removed_normal)).is_false()

	await Helper.dispose_world(self, world2)
	_cleanup_world_files()

func test_streamer_queues_and_seeds_chunks_around_player() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cells := _build_underground_patch(world)
	await get_tree().process_frame

	# Move the player into the synthetic underground chunk so Main._Process queues it.
	player.global_position = _cell_world(world, Vector3i(6, 24, 6))
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(world.IsNaturalJungleWallChunkSeededForTest(0, 1, 0))).is_false()
	var queued := int(world.NaturalJungleWallPendingChunksForTest)
	assert_int(queued).override_failure_message(
		"Player chunk move should queue nearby underground chunks").is_greater(0)
	var placed := int(world.FlushNaturalJungleWallQueueForTest(64))
	assert_int(placed).override_failure_message(
		"Flushing queued chunks should place natural wall faces").is_greater_equal(18)
	assert_bool(bool(world.IsNaturalJungleWallChunkSeededForTest(0, 1, 0))).override_failure_message(
		"Player chunk should be marked seeded").is_true()
	assert_int(int(world.NaturalJungleWallPendingChunksForTest)).is_equal(0)
	assert_int(int(world.NaturalJungleWallChunksSeededForTest)).override_failure_message(
		"Streamer should report seeded chunks").is_greater(0)
	_assert_six_faces(world, cells["Mud"], "MudWallUnsafe", "Wall_15.png")
	_assert_six_faces(world, cells["JungleGrass"], "JungleWallUnsafe", "Wall_64.png")
	_assert_six_faces(world, cells["MushroomGrass"], "MushroomWallUnsafe", "Wall_80.png")

	await Helper.dispose_world(self, world)
	_cleanup_world_files()
