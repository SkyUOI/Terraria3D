extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const FALLING_IDS := ["Sand", "EbonsandBlock", "CrimsandBlock", "Pearlsand", "SiltBlock", "SlushBlock"]

# MINING-FALLING-SEED-CLEANUP-AND-SUFFOCATION worldgen integration:
# Generator.InitTerrain runs vanilla FinalSeedCleanup after LOD0 features/structures, so
# generated chunks contain no supported-missing falling block in interior rows.

func _spawn_world() -> Array:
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
	return [world, player]

func _gen(world: Node, origin: Vector3i) -> VoxelBuffer:
	var buf := VoxelBuffer.new()
	buf.create(16, 16, 16)
	world.Terrain.generator.generate_block(buf, origin, 0)
	return buf

func _clear_box(tool, origin: Vector3i, rx: int, ry0: int, ry1: int, rz: int) -> void:
	for x in range(-rx, rx + 1):
		for y in range(ry0, ry1 + 1):
			for z in range(-rz, rz + 1):
				tool.set_voxel(origin + Vector3i(x, y, z), 0)

func _place(world: Node, tool, cell: Vector3i, block_id: String) -> void:
	tool.set_voxel(cell, int(world.GetBlockModel(block_id)))

func _id_at(world: Node, tool, cell: Vector3i) -> String:
	if int(tool.get_voxel(cell)) == 0:
		return "Air"
	return str(world.GetVoxelBlockId(cell))

func test_generated_chunks_have_no_unsupported_falling_blocks() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var progress = world.get_node("WorldProgress")

	# Sample desert, snow underground, ocean beach and central underground chunks.
	var origins: Array[Vector3i] = [
		Vector3i(-80, 16, 80),
		Vector3i(-80, 48, 80),
		Vector3i(48, -64, -96),
		Vector3i(64, -32, -96),
		Vector3i(144, 16, -32),
		Vector3i(-16, -32, -16),
	]
	var falling_total := 0
	for origin in origins:
		var buf := _gen(world, origin)
		var size: Vector3i = buf.get_size()
		for z in size.z:
			for x in size.x:
				# y=0 bottom row is the documented chunk-boundary skip; scan all others.
				for y in range(1, size.y):
					var model: int = buf.get_voxel(x, y, z, 0)
					if model <= 0:
						continue
					var id: String = str(progress.GetBlockIdForModel(model))
					if not FALLING_IDS.has(id):
						continue
					falling_total += 1
					var below: int = buf.get_voxel(x, y - 1, z, 0)
					var below_id: String = "Air" if below <= 0 else str(progress.GetBlockIdForModel(below))
					assert_str(below_id).override_failure_message(
						"FinalSeedCleanup left unsupported %s at %s (below=%s)" % [id, str(origin + Vector3i(x, y, z)), below_id]
						).is_not_equal("Air")
	assert_int(falling_total).override_failure_message(
		"sample chunks should contain generated falling blocks to exercise cleanup").is_greater(0)

	# Vertical chunk seam: a falling block on the upper chunk's bottom row (y=0) must
	# cause the lower chunk's top row (its extra-row FinalSeedCleanup pass) to be solid
	# rather than left Air/unsupported.
	var seam_checked := 0
	for origin in origins:
		var upper := _gen(world, origin)
		var lower := _gen(world, origin + Vector3i(0, -16, 0))
		var size: Vector3i = upper.get_size()
		for z in size.z:
			for x in size.x:
				var bottom_model: int = upper.get_voxel(x, 0, z, 0)
				if bottom_model <= 0:
					continue
				var bottom_id: String = str(progress.GetBlockIdForModel(bottom_model))
				if not FALLING_IDS.has(bottom_id):
					continue
				seam_checked += 1
				var lower_top: int = lower.get_voxel(x, size.y - 1, z, 0)
				var lower_top_id: String = "Air" if lower_top <= 0 else str(progress.GetBlockIdForModel(lower_top))
				assert_str(lower_top_id).override_failure_message(
					"FinalSeedCleanup seam left Air under boundary %s at %s" % [bottom_id, str(origin + Vector3i(x, 0, z))]
					).is_not_equal("Air")

	await Helper.dispose_world(self, world)


func test_old_save_final_seed_cleanup_migration_preserves_player_edits() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := base + Vector3i(-8, 4, 5)
	_clear_box(tool, origin, 5, -1, 8, 2)

	var natural_cell := origin + Vector3i(0, 4, 0)
	var natural_below := natural_cell + Vector3i.DOWN
	_place(world, tool, natural_cell, "Sand")
	assert_str(_id_at(world, tool, natural_below)).is_equal("Air")

	var edit_cell := origin + Vector3i(3, 4, 0)
	var edit_below := edit_cell + Vector3i.DOWN
	_place(world, tool, edit_cell, "SlushBlock")
	world.RecordVoxelEditForTest(edit_cell, int(world.GetVoxelModel(edit_cell)))
	assert_str(_id_at(world, tool, edit_below)).is_equal("Air")

	var min_cell := origin + Vector3i(-1, -1, -1)
	var max_cell := origin + Vector3i(5, 5, 1)
	var converted := int(world.RunFinalSeedCleanupMigrationForTest(min_cell, max_cell, true))
	assert_int(converted).override_failure_message(
		"old-save migration should repair exactly the non-edited floating Sand").is_equal(1)
	assert_str(_id_at(world, tool, natural_cell)).is_equal("Sand")
	assert_str(_id_at(world, tool, natural_below)).override_failure_message(
		"migration should insert HardenedSand below old floating Sand").is_equal("HardenedSand")
	assert_str(_id_at(world, tool, edit_cell)).is_equal("SlushBlock")
	assert_str(_id_at(world, tool, edit_below)).override_failure_message(
		"migration must not convert/overwrite recorded player edits").is_equal("Air")
	assert_bool(world.FinalSeedCleanupMigratedForTest).is_true()

	world.SaveWorldStateForTest()
	var state_text := FileAccess.get_file_as_string("user://Worlds/Test/world_state.json")
	var state = JSON.parse_string(state_text)
	assert_bool(state is Dictionary).is_true()
	assert_bool(bool(state.get("FinalSeedCleanupMigrated", false))).override_failure_message(
		"world_state.json should persist FinalSeedCleanupMigrated").is_true()
	var target_model := int(world.GetBlockModel("HardenedSand"))
	var found_recorded := false
	for entry in state.get("VoxelEdits", []):
		if int(entry.get("X", 0)) == natural_below.x and int(entry.get("Y", 0)) == natural_below.y and \
				int(entry.get("Z", 0)) == natural_below.z and int(entry.get("ModelId", -1)) == target_model:
			found_recorded = true
			break
	assert_bool(found_recorded).override_failure_message(
		"migration should record converted target as a persisted voxel edit").is_true()

	tool = null
	await Helper.dispose_world(self, world)
