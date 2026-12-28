extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const WLD_PATH := "user://Worlds/Test.wld"
const STATE_PATH := "user://Worlds/Test/world_state.json"
const DIRS := [
	Vector3i.LEFT, Vector3i.RIGHT, Vector3i.DOWN, Vector3i.UP, Vector3i.BACK, Vector3i.FORWARD,
]
const CAVE_WALLS := [
	"CaveWallUnsafe", "Cave2WallUnsafe", "Cave3WallUnsafe", "Cave4WallUnsafe",
	"Cave5WallUnsafe", "Cave6WallUnsafe", "Cave7WallUnsafe", "CaveOldWallUnsafe",
	"CaveOld2WallUnsafe", "Cave8WallUnsafe",
]
const CAVE_TEXTURES := {
	"CaveWallUnsafe": "Wall_54.png",
	"Cave2WallUnsafe": "Wall_55.png",
	"Cave3WallUnsafe": "Wall_56.png",
	"Cave4WallUnsafe": "Wall_57.png",
	"Cave5WallUnsafe": "Wall_58.png",
	"Cave6WallUnsafe": "Wall_59.png",
	"Cave7WallUnsafe": "Wall_61.png",
	"CaveOldWallUnsafe": "Wall_170.png",
	"CaveOld2WallUnsafe": "Wall_171.png",
	"Cave8WallUnsafe": "Wall_185.png",
}

# Regression for NATURAL-WALL-STREAMING-CAVE-UNDERWORLD:
# - Cavern Stone faces use deterministic coarse-patch CaveWall/moss variants
#   (WallID 54..59,61,170/171,185) mixed with base StoneWall (1).
# - Underworld (depth >= 400) Stone and AshBlock/AshGrass/HellstoneOre/Obsidian
#   faces use ObsidianBackUnsafe (79, Wall_79.png).
# - Non-Not-the-Bees max stream depth covers the Underworld band (<= 606);
#   Not the Bees remains capped at crispy band 408.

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

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path(STATE_PATH)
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

func test_cave_and_underworld_wall_mapping_is_deterministic() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	assert_str(str(world.NaturalJungleWallIdForBlockForTest("AshBlock", 420))).is_equal("ObsidianBackWallUnsafe")
	assert_str(str(world.NaturalJungleWallIdForBlockForTest("AshGrass", 420))).is_equal("ObsidianBackWallUnsafe")
	assert_str(str(world.NaturalJungleWallIdForBlockForTest("HellstoneOre", 420))).is_equal("ObsidianBackWallUnsafe")
	assert_str(str(world.NaturalJungleWallIdForBlockForTest("Obsidian", 420))).is_equal("ObsidianBackWallUnsafe")
	assert_str(str(world.NaturalJungleWallIdForBlockForTest("Stone", 26))).is_equal("StoneWall")

	var seen := {}
	var saw_cave_variant := false
	for i in range(256):
		var cell := Vector3i(i * 7, -100, i * 5)
		var wall_id := str(world.NaturalJungleWallIdForCellForTest("Stone", 150, cell.x, cell.y, cell.z))
		seen[wall_id] = true
		if CAVE_WALLS.has(wall_id):
			saw_cave_variant = true
		assert_bool(wall_id == "StoneWall" or CAVE_WALLS.has(wall_id)).override_failure_message(
			"Unexpected cavern Stone wall id %s" % wall_id).is_true()
		# Deterministic for the same cell.
		assert_str(str(world.NaturalJungleWallIdForCellForTest(
			"Stone", 150, cell.x, cell.y, cell.z))).is_equal(wall_id)
	assert_bool(saw_cave_variant).override_failure_message(
		"Cavern Stone cells must produce cave/moss wall variants").is_true()
	assert_bool(seen.has("StoneWall")).override_failure_message(
		"Cavern Stone cells must still mix base StoneWall").is_true()

	# Depth >= 400 is Underworld: Stone always uses ObsidianBackUnsafe.
	for i in range(16):
		assert_str(str(world.NaturalJungleWallIdForCellForTest(
			"Stone", 400 + i, i * 9, -400 - i * 3, i * 7))).is_equal("ObsidianBackWallUnsafe")
	# Depth < 100 always base StoneWall.
	assert_str(str(world.NaturalJungleWallIdForCellForTest("Stone", 99, 3, -49, 4))).is_equal("StoneWall")

	await Helper.dispose_world(self, world)
	_cleanup_world_files()

func test_synthetic_cavern_stone_streams_cave_variant_sheet() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	# Find a Cavern cell whose coarse patch selects one of the CaveWall variants.
	var target := Vector3i.ZERO
	var expected_wall := ""
	for cy in range(-10, -3):
		for cx in range(0, 4):
			var y := cy * 16 + 8
			var depth := 150
			var candidate := Vector3i(cx * 16 + 7, y, 7)
			var id := str(world.NaturalJungleWallIdForCellForTest(
				"Stone", depth, candidate.x, candidate.y, candidate.z))
			if CAVE_WALLS.has(id):
				target = candidate
				expected_wall = id
				break
		if not expected_wall.is_empty():
			break
	assert_bool(not expected_wall.is_empty()).override_failure_message(
		"Could not find a deterministic CaveWall variant cell").is_true()
	if expected_wall.is_empty():
		await Helper.dispose_world(self, world)
		return
	var chunk := Vector3i(
		NaturalChunkFloor(target.x), NaturalChunkFloor(target.y), NaturalChunkFloor(target.z))
	# Move player three chunks above the target chunk: chunk loads in VoxelViewer but
	# remains outside the 3x3x3 auto-queue (+/-1 chunk) so we can patch it explicitly.
	player.global_position = _cell_world(world, Vector3i(target.x, target.y + 48, target.z))
	for _i in range(40):
		await get_tree().physics_frame
	var ox := chunk.x * 16
	var oz := chunk.z * 16
	var tool = world.Terrain.get_voxel_tool()
	tool.value = 0
	tool.do_box(Vector3i(ox + 2, target.y - 2, oz + 2), Vector3i(ox + 13, target.y + 2, oz + 13))
	tool.value = int(world.GetBlockModel("Stone"))
	tool.do_box(target, target)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(world.IsNaturalJungleWallChunkSeededForTest(chunk.x, chunk.y, chunk.z))
		).override_failure_message("Cavern target chunk was unexpectedly pre-seeded").is_false()
	var placed := int(world.SeedNaturalJungleWallChunkForTest(chunk.x, chunk.y, chunk.z))
	assert_int(placed).override_failure_message(
		"Expected at least 6 exposed cavern Stone wall faces, got %d" % placed).is_greater_equal(6)
	_assert_six_faces(world, target, expected_wall, str(CAVE_TEXTURES[expected_wall]))

	await Helper.dispose_world(self, world)
	_cleanup_world_files()

func NaturalChunkFloor(value: int) -> int:
	return int(floor(float(value) / 16.0))

func test_synthetic_underworld_streams_obsidian_back_wall_sheet() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	# Target chunk (0,-26,0) y -416..-401 (normal depth ~450..465 Underworld).
	var chunk_y := -26
	var patch_y := chunk_y * 16 + 8
	var target_chunk_player_y := patch_y + 48 # chunk -23, three chunks above.
	player.global_position = _cell_world(world, Vector3i(7, target_chunk_player_y, 7))
	for _i in range(40):
		await get_tree().physics_frame
	var cells := {
		"AshBlock": Vector3i(2, patch_y, 4),
		"AshGrass": Vector3i(5, patch_y, 4),
		"HellstoneOre": Vector3i(8, patch_y, 4),
		"Obsidian": Vector3i(11, patch_y, 4),
		"Stone": Vector3i(2, patch_y, 9),
	}
	var tool = world.Terrain.get_voxel_tool()
	tool.value = 0
	tool.do_box(Vector3i(1, patch_y - 2, 1), Vector3i(14, patch_y + 2, 14))
	for block_id in cells:
		tool.value = int(world.GetBlockModel(str(block_id)))
		tool.do_box(cells[block_id], cells[block_id])
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(world.IsNaturalJungleWallChunkSeededForTest(0, chunk_y, 0))).override_failure_message(
		"Underworld target chunk was unexpectedly pre-seeded").is_false()
	var placed := int(world.SeedNaturalJungleWallChunkForTest(0, chunk_y, 0))
	assert_int(placed).override_failure_message(
		"Expected at least 30 exposed Underworld wall faces, got %d" % placed).is_greater_equal(30)
	assert_bool(bool(world.IsNaturalJungleWallChunkSeededForTest(0, chunk_y, 0))).is_true()
	for block_id in cells:
		_assert_six_faces(world, cells[block_id], "ObsidianBackWallUnsafe", "Wall_79.png")

	await Helper.dispose_world(self, world)
	_cleanup_world_files()
