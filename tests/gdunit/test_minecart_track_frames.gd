extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-MINECART-TRACK-FRAMES:
# Vanilla 36-frame Minecart.FrameTrack placement/removal/hammer cycling encoded in
# appended voxel model IDs (X and Z axes), persisted through VoxelEdits and mirrored
# by the generic voxel-edit network channel.

func _state_path() -> String:
	return ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")

func _reset_state() -> void:
	var path := _state_path()
	if FileAccess.file_exists(path):
		DirAccess.remove_absolute(path)

func _spawn_world(clear_state: bool = true) -> Array:
	if clear_state:
		_reset_state()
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

func _select(player: CharacterBody3D, item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()

func _place_track(player: CharacterBody3D, cell: Vector3i, item_id: String) -> bool:
	_select(player, item_id)
	return bool(player.PlaceSelectedBlockAt(cell))

func _clear_area(tool, origin: Vector3i, rx: int, ry0: int, ry1: int, rz: int) -> void:
	for x in range(origin.x - rx, origin.x + rx + 1):
		for y in range(origin.y + ry0, origin.y + ry1 + 1):
			for z in range(origin.z - rz, origin.z + rz + 1):
				tool.set_voxel(Vector3i(x, y, z), 0)

func _frame(world: Node, player: CharacterBody3D, cell: Vector3i) -> int:
	return int(player.SpecialEquip.TrackFrameAtForTest(cell))

func _along_z(world: Node, player: CharacterBody3D, cell: Vector3i) -> bool:
	return bool(player.SpecialEquip.TrackAlongZAtForTest(cell))

func test_36_frame_placement_hammer_cycles_and_persistence() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(-12, 20, 6)
	for _i in range(240):
		if tool.is_area_editable(AABB(Vector3(base.x - 16, base.y - 5, base.z - 8), Vector3(32, 12, 16))):
			break
		await get_tree().physics_frame
	_clear_area(tool, base, 16, -5, 8, 8)

	# Four-cell X-axis line: end(left)->straight->straight->end(right) = 2,1,1,3.
	var x_cells: Array = []
	for i in range(4):
		x_cells.append(base + Vector3i(i, 0, 0))
		assert_bool(_place_track(player, x_cells[i], "MinecartTrack")).override_failure_message(
			"Could not place X track %d" % i).is_true()
	var expected := [2, 1, 1, 3]
	for i in range(4):
		var cell: Vector3i = x_cells[i]
		assert_int(_frame(world, player, cell)).override_failure_message(
			"X track frame at index %d" % i).is_equal(int(expected[i]))
		assert_bool(_along_z(world, player, cell)).is_false()
		assert_str(str(world.GetVoxelBlockId(cell))).is_equal("MinecartTrack")
		var expected_model: int = int(player.SpecialEquip.TrackFrameModelForTest(
			"MinecartTrack", false, int(expected[i])))
		assert_int(int(world.GetVoxelModel(cell))).is_equal(expected_model)

	# Real hammer cycles: end frame 3 -> 15 -> 25 -> 3; opposite end 2 -> 14 -> 24 -> 2.
	_select(player, "WoodenHammer")
	var hammer_version_before: int = int(world.MossSystem.BlockChangeVersion)
	for expected_frame in [15, 25, 3]:
		assert_bool(player.HammerVoxelAt(x_cells[3])).is_true()
		assert_int(_frame(world, player, x_cells[3])).is_equal(int(expected_frame))
	assert_int(int(world.MossSystem.BlockChangeVersion)).override_failure_message(
		"Track hammer frame changes should notify MossSystem block changes").is_greater(
		hammer_version_before)
	for expected_frame in [14, 24, 2]:
		assert_bool(player.HammerVoxelAt(x_cells[0])).is_true()
		assert_int(_frame(world, player, x_cells[0])).is_equal(int(expected_frame))
	# Straight middle frame1 has no alternate candidate: action handled, frame unchanged.
	assert_bool(player.HammerVoxelAt(x_cells[1])).is_true()
	assert_int(_frame(world, player, x_cells[1])).is_equal(1)

	# Four-cell Z-axis line (rotated axis): same vanilla frames 2,1,1,3 with alongZ=true.
	var z_cells: Array = []
	for j in range(4):
		z_cells.append(base + Vector3i(9, 0, j))
		assert_bool(_place_track(player, z_cells[j], "MinecartTrack")).is_true()
	for j in range(4):
		var cell: Vector3i = z_cells[j]
		assert_int(_frame(world, player, cell)).is_equal(int(expected[j]))
		assert_bool(_along_z(world, player, cell)).is_true()
	_select(player, "WoodenHammer")
	for expected_frame in [15, 25, 3]:
		assert_bool(player.HammerVoxelAt(z_cells[3])).is_true()
		assert_int(_frame(world, player, z_cells[3])).is_equal(int(expected_frame))
		assert_bool(_along_z(world, player, z_cells[3])).is_true()

	# Pressure track straight between two normal tracks uses frame 21.
	var p_cells := [base + Vector3i(0, 2, 0), base + Vector3i(1, 2, 0), base + Vector3i(2, 2, 0)]
	assert_bool(_place_track(player, p_cells[0], "MinecartTrack")).is_true()
	assert_bool(_place_track(player, p_cells[2], "MinecartTrack")).is_true()
	assert_bool(_place_track(player, p_cells[1], "PressureTrack")).is_true()
	assert_str(str(world.GetVoxelBlockId(p_cells[1]))).is_equal("PressureTrack")
	assert_int(_frame(world, player, p_cells[1])).override_failure_message(
		"Pressure straight track should use frame21").is_equal(21)
	assert_int(_frame(world, player, p_cells[0])).is_equal(2)
	assert_int(_frame(world, player, p_cells[2])).is_equal(3)
	_select(player, "WoodenHammer")
	assert_bool(player.HammerVoxelAt(p_cells[1])).is_true()
	assert_int(_frame(world, player, p_cells[1])).is_equal(21)

	# Booster straight toggles frame30 (right) <-> frame31 (left) on hammer pound.
	var b_cells := [base + Vector3i(5, 2, 0), base + Vector3i(6, 2, 0), base + Vector3i(7, 2, 0)]
	assert_bool(_place_track(player, b_cells[0], "MinecartTrack")).is_true()
	assert_bool(_place_track(player, b_cells[2], "MinecartTrack")).is_true()
	assert_bool(_place_track(player, b_cells[1], "BoosterTrack")).is_true()
	assert_str(str(world.GetVoxelBlockId(b_cells[1]))).is_equal("BoosterTrack")
	assert_int(_frame(world, player, b_cells[1])).is_equal(30)
	_select(player, "WoodenHammer")
	assert_bool(player.HammerVoxelAt(b_cells[1])).is_true()
	assert_int(_frame(world, player, b_cells[1])).is_equal(31)
	assert_bool(player.HammerVoxelAt(b_cells[1])).is_true()
	assert_int(_frame(world, player, b_cells[1])).is_equal(30)

	# Persistence: frame state is the saved voxel model ID (no new save fields required).
	world.SaveAllState()
	await get_tree().process_frame
	var state_path := _state_path()
	var parsed = JSON.parse_string(FileAccess.get_file_as_string(state_path))
	var saved_models := {}
	if parsed is Dictionary:
		for edit in parsed.get("VoxelEdits", []):
			if edit is Dictionary:
				saved_models[Vector3i(int(edit.get("X", 0)), int(edit.get("Y", 0)), int(edit.get("Z", 0)))] = int(edit.get("ModelId", -1))
	for cell in [x_cells[0], x_cells[1], x_cells[2], x_cells[3], z_cells[1], z_cells[3], b_cells[1]]:
		assert_int(int(saved_models.get(cell, -1))).override_failure_message(
			"Saved VoxelEdits missing track frame model at %s" % str(cell)).is_equal(
				int(world.GetVoxelModel(cell)))

	await Helper.dispose_world(self, world)

	# Reload restores exact 36-frame models/axes for every track.
	var reloaded: Array = await _spawn_world(false)
	var world2: Node = reloaded[0]
	var player2: CharacterBody3D = reloaded[1]
	for i in range(4):
		assert_int(_frame(world2, player2, x_cells[i])).is_equal(int(expected[i]))
		assert_bool(_along_z(world2, player2, x_cells[i])).is_false()
	for j in range(4):
		assert_int(_frame(world2, player2, z_cells[j])).is_equal(int(expected[j]))
		assert_bool(_along_z(world2, player2, z_cells[j])).is_true()
	assert_int(_frame(world2, player2, z_cells[3])).is_equal(3)
	assert_int(_frame(world2, player2, p_cells[1])).is_equal(21)
	assert_str(str(world2.GetVoxelBlockId(p_cells[1]))).is_equal("PressureTrack")
	assert_int(_frame(world2, player2, b_cells[1])).is_equal(30)
	assert_str(str(world2.GetVoxelBlockId(b_cells[1]))).is_equal("BoosterTrack")
	await Helper.dispose_world(self, world2)
	_reset_state()

func test_legacy_mask_conversion_removal_reframing_corner_and_drop() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(-12, 20, 6)
	for _i in range(240):
		if tool.is_area_editable(AABB(Vector3(base.x - 12, base.y - 5, base.z - 8), Vector3(24, 12, 16))):
			break
		await get_tree().physics_frame
	_clear_area(tool, base, 12, -5, 8, 8)

	# Legacy mask/base model converts to the new 36-frame model when a neighbor is placed.
	var legacy := base + Vector3i(0, 0, 0)
	tool.set_voxel(legacy, int(world.GetBlockModel("MinecartTrack")))
	assert_int(_frame(world, player, legacy)).is_equal(-1)
	assert_bool(_place_track(player, legacy + Vector3i.RIGHT, "MinecartTrack")).is_true()
	assert_int(_frame(world, player, legacy)).is_equal(2)
	assert_int(_frame(world, player, legacy + Vector3i.RIGHT)).is_equal(3)
	assert_bool(_place_track(player, legacy + Vector3i.RIGHT * 2, "MinecartTrack")).is_true()
	assert_int(_frame(world, player, legacy)).is_equal(2)
	assert_int(_frame(world, player, legacy + Vector3i.RIGHT)).is_equal(1)
	assert_int(_frame(world, player, legacy + Vector3i.RIGHT * 2)).is_equal(3)

	# Removing the middle track re-frames both neighbors to isolated frame0 and drops its item.
	var drops_before := int(player.CountInventoryItem("MinecartTrack"))
	_select(player, "IronPickaxe")
	var mid: Vector3i = legacy + Vector3i.RIGHT
	for _i in range(4):
		if int(world.GetVoxelModel(mid)) == 0:
			break
		player.HitVoxelWithTool(mid, "IronPickaxe")
	assert_int(int(world.GetVoxelModel(mid))).is_equal(0)
	assert_int(_frame(world, player, legacy)).is_equal(0)
	assert_int(_frame(world, player, legacy + Vector3i.RIGHT * 2)).is_equal(0)
	player.CollectAllWorldDropsForTest()
	assert_int(int(player.CountInventoryItem("MinecartTrack"))).override_failure_message(
		"Broken track should drop one MinecartTrack").is_equal(drops_before + 1)

	# 3D corner (neighbors on X and Z) maps to legacy connectivity mask; hammer does not rotate it.
	var corner := base + Vector3i(0, 4, 4)
	assert_bool(_place_track(player, corner, "MinecartTrack")).is_true()
	assert_bool(_place_track(player, corner + Vector3i.RIGHT, "MinecartTrack")).is_true()
	assert_bool(_place_track(player, corner + Vector3i.BACK, "MinecartTrack")).is_true()
	assert_str(str(world.GetVoxelBlockId(corner))).is_equal("MinecartTrack")
	assert_int(_frame(world, player, corner)).is_equal(-1)
	assert_bool(_along_z(world, player, corner)).is_false()
	_select(player, "WoodenHammer")
	assert_bool(player.HammerVoxelAt(corner)).is_false()
	assert_str(str(world.GetVoxelBlockId(corner))).is_equal("MinecartTrack")
	await Helper.dispose_world(self, world)
	_reset_state()

func test_remote_voxel_apply_keeps_track_frames_in_sync() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(-8, 20, 6)
	for _i in range(240):
		if tool.is_area_editable(AABB(Vector3(base.x - 8, base.y - 4, base.z - 6), Vector3(16, 10, 12))):
			break
		await get_tree().physics_frame
	_clear_area(tool, base, 8, -4, 6, 6)

	# Two connected tracks placed locally: frames 2 (left end) and 3 (right end).
	var left := base
	var right := base + Vector3i.RIGHT
	assert_bool(_place_track(player, left, "MinecartTrack")).is_true()
	assert_bool(_place_track(player, right, "MinecartTrack")).is_true()
	assert_int(_frame(world, player, left)).is_equal(2)
	assert_int(_frame(world, player, right)).is_equal(3)

	# Remote hammer of the right end arrives as an edited model ID through the generic
	# voxel-edit network channel: frame 3 -> 15 (mask 2). Neighbor stays unchanged.
	var remote_hammered: int = int(player.SpecialEquip.TrackFrameModelForTest(
		"MinecartTrack", false, 15))
	world.Network.ClientApplyVoxelEdit(right, remote_hammered)
	assert_int(int(world.GetVoxelModel(right))).is_equal(remote_hammered)
	assert_int(_frame(world, player, right)).is_equal(15)
	assert_int(_frame(world, player, left)).is_equal(2)

	# Remote placement of a third track re-frames both the new cell and its neighbor.
	var third := base + Vector3i.RIGHT * 2
	var remote_straight: int = int(player.SpecialEquip.TrackFrameModelForTest(
		"MinecartTrack", false, 1))
	world.Network.ClientApplyVoxelEdit(third, remote_straight)
	assert_int(_frame(world, player, third)).is_equal(3)
	assert_int(_frame(world, player, right)).is_equal(1)

	# Remote removal re-frames remaining neighbors back to isolated frame 0.
	world.Network.ClientApplyVoxelEdit(right, 0)
	assert_int(int(world.GetVoxelModel(right))).is_equal(0)
	assert_int(_frame(world, player, left)).is_equal(0)
	assert_int(_frame(world, player, third)).is_equal(0)

	# Z-axis frame model IDs decode with axis preserved after network apply.
	var z_cell := base + Vector3i(0, 0, 4)
	var z_neighbor := z_cell + Vector3i.BACK
	assert_bool(_place_track(player, z_neighbor, "MinecartTrack")).is_true()
	var z_model: int = int(player.SpecialEquip.TrackFrameModelForTest("MinecartTrack", true, 14))
	world.Network.ClientApplyVoxelEdit(z_cell, z_model)
	assert_int(int(world.GetVoxelModel(z_cell))).is_equal(z_model)
	assert_int(_frame(world, player, z_cell)).is_equal(14)
	assert_bool(_along_z(world, player, z_cell)).is_true()
	assert_int(_frame(world, player, z_neighbor)).is_equal(3)
	assert_bool(_along_z(world, player, z_neighbor)).is_true()
	await Helper.dispose_world(self, world)
	_reset_state()
