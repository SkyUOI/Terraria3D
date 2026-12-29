extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const STATE_PATH := "user://Worlds/Test/world_state.json"
const DIRS := [
	Vector3i.LEFT, Vector3i.RIGHT, Vector3i.DOWN, Vector3i.UP, Vector3i.BACK, Vector3i.FORWARD,
]
const CAVE_VARIANTS := [
	"CaveWallUnsafe", "Cave2WallUnsafe", "Cave3WallUnsafe", "Cave4WallUnsafe",
	"Cave5WallUnsafe", "Cave6WallUnsafe", "Cave7WallUnsafe", "CaveOldWallUnsafe",
	"CaveOld2WallUnsafe", "Cave8WallUnsafe",
]

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path(STATE_PATH)
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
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
	player.set_physics_process(false)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.MossSystem.SimulationEnabled = false
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _assert_six_faces(world: Node, cell: Vector3i, expected_wall: String, expected_texture: String) -> void:
	for dir in DIRS:
		assert_bool(world.Walls.HasWall(cell, dir)).override_failure_message(
			"Missing %s wall on %s face %s" % [expected_wall, str(cell), str(dir)]).is_true()
		if not world.Walls.HasWall(cell, dir):
			continue
		assert_str(str(world.Walls.GetWallId(cell, dir))).override_failure_message(
			"Wrong wall id on %s face %s" % [str(cell), str(dir)]).is_equal(expected_wall)
		assert_str(str(world.Walls.GetWallTexturePathForTest(cell, dir))).override_failure_message(
			"Wrong wall texture for %s" % expected_wall).ends_with(expected_texture)

func test_natural_moss_wall_mapping_and_chunk_streaming() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]

	# Vanilla setMoss: primary color 0..4 -> CaveUnsafe..Cave5Unsafe (WallID 54..58).
	var expected_blocks := {
		"GreenMoss": ["CaveWallUnsafe", "Wall_54.png"],
		"BrownMossBrick": ["Cave2WallUnsafe", "Wall_55.png"],
		"RedMoss": ["Cave3WallUnsafe", "Wall_56.png"],
		"BlueMossBrick": ["Cave4WallUnsafe", "Wall_57.png"],
		"PurpleMoss": ["Cave5WallUnsafe", "Wall_58.png"],
	}
	for block_id in expected_blocks:
		var mapping: Array = expected_blocks[block_id]
		assert_str(str(world.NaturalJungleWallIdForBlockForTest(str(block_id), 150))).override_failure_message(
			"Moss wall mapping for %s" % str(block_id)).is_equal(str(mapping[0]))
		assert_str(str(world.NaturalJungleWallIdForCellForTest(str(block_id), 150, 12, -80, 7))).is_equal(
			str(mapping[0]))

	# Neon/Lava moss keeps a deterministic cave wall backdrop.
	assert_bool(str(world.NaturalJungleWallIdForCellForTest("KryptonMoss", 160, 41, -92, 17)) in CAVE_VARIANTS).is_true()
	assert_bool(str(world.NaturalJungleWallIdForCellForTest("ArgonMossBrick", 160, 41, -92, 17)) in CAVE_VARIANTS).is_true()
	assert_str(str(world.NaturalJungleWallIdForBlockForTest("Wood", 150))).is_empty()

	# Place synthetic natural moss blocks in an isolated chunk and seed its wall layer.
	var chunk := Vector3i(2, 0, 2)
	var origin := chunk * 16
	var tool = world.Terrain.get_voxel_tool()
	tool.value = 0
	tool.do_box(origin + Vector3i(2, 2, 2), origin + Vector3i(13, 13, 13))
	var cells := {}
	var cursor := origin + Vector3i(4, 7, 4)
	for block_id in ["GreenMoss", "BrownMossBrick", "RedMoss", "BlueMossBrick", "PurpleMoss"]:
		tool.value = int(world.GetBlockModel(str(block_id)))
		tool.do_box(cursor, cursor)
		cells[cursor] = block_id
		cursor += Vector3i(2, 0, 0)
	await get_tree().process_frame
	assert_bool(world.IsNaturalJungleWallChunkSeededForTest(chunk.x, chunk.y, chunk.z)).is_false()
	var placed := int(world.SeedNaturalJungleWallChunkForTest(chunk.x, chunk.y, chunk.z))
	assert_int(placed).override_failure_message(
		"Expected at least 30 exposed moss wall faces, got %d" % placed).is_greater_equal(30)
	assert_bool(world.IsNaturalJungleWallChunkSeededForTest(chunk.x, chunk.y, chunk.z)).is_true()
	for cell in cells:
		var mapping: Array = expected_blocks[str(cells[cell])]
		_assert_six_faces(world, cell, str(mapping[0]), str(mapping[1]))

	await Helper.dispose_world(self, world)
