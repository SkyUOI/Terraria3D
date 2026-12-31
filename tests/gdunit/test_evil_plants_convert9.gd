extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const STATE_PATH := "user://Worlds/Test/world_state.json"

const EVIL_PLANTS := [
	{"id": "CorruptPlants", "tile": 24, "grass": "CorruptGrass"},
	{"id": "CorruptThorns", "tile": 32, "grass": "CorruptGrass"},
	{"id": "CorruptVines", "tile": 636, "grass": "CorruptGrass"},
	{"id": "CrimsonPlants", "tile": 201, "grass": "CrimsonGrass"},
	{"id": "CrimsonThorns", "tile": 352, "grass": "CrimsonGrass"},
	{"id": "CrimsonVines", "tile": 205, "grass": "CrimsonGrass"},
]

func _write_world() -> void:
	var wld_path := ProjectSettings.globalize_path("user://Worlds/Test.wld")
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var f := FileAccess.open(wld_path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": "Test",
		"Seed": 2111255746,
		"WorldSize": "Medium",
		"Difficulty": "Classic",
		"WorldEvil": "Corruption",
		"DrunkWorld": true,
		"GetGoodWorld": false,
		"RemixWorld": false,
		"CreatedAt": "2026-01-01",
	}))
	f.close()

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path(STATE_PATH)
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	# Both Corruption and Crimson exist together only in Drunk worlds (vanilla bounded
	# worlds otherwise generate the single selected evil biome).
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
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.MossSystem.SimulationEnabled = false
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _base(world: Node, player: CharacterBody3D) -> Vector3i:
	return Vector3i(world.Terrain.to_local(player.global_position).floor())

func _gen(world: Node, origin: Vector3i, size: Vector3i) -> VoxelBuffer:
	var buf := VoxelBuffer.new()
	buf.create(size.x, size.y, size.z)
	world.Terrain.generator.generate_block(buf, origin, 0)
	return buf

func _count_model(buf: VoxelBuffer, model: int) -> int:
	var count := 0
	var sz: Vector3i = buf.get_size()
	for z in sz.z:
		for x in sz.x:
			for y in sz.y:
				if int(buf.get_voxel(x, y, z, 0)) == model:
					count += 1
	return count

func _id_at(world: Node, tool, cell: Vector3i) -> String:
	if int(tool.get_voxel(cell)) == 0:
		return "Air"
	return str(world.GetVoxelBlockId(cell))

func test_evil_flora_registration_support_cut_and_convert9_kills() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ms = world.MossSystem
	var tool = world.Terrain.get_voxel_tool()
	var origin := _base(world, player) + Vector3i(-10, 14, 8)
	for x in range(origin.x - 5, origin.x + 8):
		for y in range(origin.y - 2, origin.y + 4):
			for z in range(origin.z - 4, origin.z + 5):
				tool.set_voxel(Vector3i(x, y, z), 0)

	# Registration, TileID mapping, cutout model and Convert type-9 kill coverage.
	for i in range(EVIL_PLANTS.size()):
		var entry: Dictionary = EVIL_PLANTS[i]
		var block_id: String = str(entry["id"])
		var cell := origin + Vector3i((i % 3) * 2, i / 3 * 2, 0)
		var model := int(world.GetBlockModel(block_id))
		assert_int(model).override_failure_message("Missing evil flora model " + block_id).is_greater(0)
		assert_int(int(ms.TileIdForBlockForTest(block_id))).override_failure_message(
			"Wrong TileID for " + block_id).is_equal(int(entry["tile"]))
		assert_str(str(ms.BlockIdForModelForTest(model))).is_equal(block_id)
		assert_str(str(world.GetBlockDropItemId(block_id))).is_equal("")
		tool.set_voxel(cell, model)
		var before := int(ms.TotalChlorophyteCleanups)
		assert_bool(ms.ApplyChlorophyteCleanupForTest(cell)).override_failure_message(
			"Convert type 9 must kill " + block_id).is_true()
		assert_str(_id_at(world, tool, cell)).override_failure_message(
			"Convert type 9 left " + block_id + " alive").is_equal("Air")
		assert_int(int(ms.TotalChlorophyteCleanups)).is_equal(before + 1)

	# Support validation + cascade: evil plants require matching evil grass below.
	var corrupt_cell := origin + Vector3i(0, 1, 3)
	var corrupt_grass := origin + Vector3i(0, 0, 3)
	world.SetVoxelForTest(corrupt_grass, "CorruptGrass")
	world.SetVoxelForTest(corrupt_cell, "CorruptPlants")
	assert_str(_id_at(world, tool, corrupt_cell)).is_equal("CorruptPlants")
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	player.SelectHotbarSlot(0)
	assert_bool(player.HitVoxelWithTool(corrupt_grass, "Picksaw")).is_false()
	assert_str(_id_at(world, tool, corrupt_grass)).is_equal("Dirt")
	assert_str(_id_at(world, tool, corrupt_cell)).override_failure_message(
		"Pick-transformed evil grass must cascade-remove its evil plant").is_equal("Air")

	# Cutout cut behavior: pickaxe cuts evil flora with no item drop.
	var cut_cell := origin + Vector3i(4, 1, 3)
	world.SetVoxelForTest(origin + Vector3i(4, 0, 3), "CrimsonGrass")
	world.SetVoxelForTest(cut_cell, "CrimsonPlants")
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	player.SelectHotbarSlot(0)
	assert_bool(player.HitVoxelWithTool(cut_cell, "Picksaw")).is_true()
	assert_str(_id_at(world, tool, cut_cell)).is_equal("Air")
	assert_int(int(player.CountInventoryItem("CrimsonPlants"))).is_equal(0)

	# Worldgen: exposed Corruption/Crimson grass gets natural evil flora cutouts.
	var progress = world.get_node("WorldProgress")
	var c_site: Vector2i = progress.CorruptionSite
	var c_h: int = int(progress.GetSurfaceHeightAt(c_site.x - 10, c_site.y - 10))
	var c_buf := _gen(world, Vector3i(c_site.x - 14, c_h - 10, c_site.y - 14), Vector3i(28, 26, 28))
	var corrupt_plants := _count_model(c_buf, int(world.GetBlockModel("CorruptPlants")))
	var corrupt_total := corrupt_plants + _count_model(c_buf, int(world.GetBlockModel("CorruptThorns"))) + _count_model(c_buf, int(world.GetBlockModel("CorruptVines")))
	assert_int(corrupt_total).override_failure_message(
		"Corruption surface must generate natural evil flora (plants=%d)" % corrupt_plants).is_greater(0)
	var cr_site: Vector2i = progress.CrimsonSite
	var cr_h: int = int(progress.GetSurfaceHeightAt(cr_site.x + 10, cr_site.y - 10))
	var cr_buf := _gen(world, Vector3i(cr_site.x - 14, cr_h - 10, cr_site.y - 14), Vector3i(28, 26, 28))
	var crimson_total := _count_model(cr_buf, int(world.GetBlockModel("CrimsonPlants"))) + _count_model(cr_buf, int(world.GetBlockModel("CrimsonThorns"))) + _count_model(cr_buf, int(world.GetBlockModel("CrimsonVines")))
	assert_int(crimson_total).override_failure_message(
		"Crimson surface must generate natural evil flora").is_greater(0)

	await Helper.dispose_world(self, world)
