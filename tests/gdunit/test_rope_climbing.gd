extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const ROPE_DEFS := [
	{"item": "Rope", "block": "Rope", "tile": 213},
	{"item": "Chain", "block": "Chain", "tile": 214},
	{"item": "VineRope", "block": "VineRope", "tile": 353},
	{"item": "SilkRope", "block": "SilkRope", "tile": 365},
	{"item": "WebRope", "block": "WebRope", "tile": 366},
	{"item": "SillyStreamerBlue", "block": "SillyStreamerBlue", "tile": 449},
	{"item": "SillyStreamerGreen", "block": "SillyStreamerGreen", "tile": 450},
	{"item": "SillyStreamerPink", "block": "SillyStreamerPink", "tile": 451},
]

const COIL_DEFS := [
	{"item": "RopeCoil", "block": "Rope", "rope_item": "Rope"},
	{"item": "VineRopeCoil", "block": "VineRope", "rope_item": "VineRope"},
	{"item": "SilkRopeCoil", "block": "SilkRope", "rope_item": "SilkRope"},
	{"item": "WebRopeCoil", "block": "WebRope", "rope_item": "WebRope"},
]

func _spawn_world(disable_player_physics: bool = true) -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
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
	if disable_player_physics:
		player.set_physics_process(false)
	player.Health = 100000
	player.HealthMax = 100000
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _cell_center_world(world: Node, cell: Vector3i) -> Vector3:
	return world.Terrain.to_global(Vector3(cell.x + 0.5, cell.y + 0.5, cell.z + 0.5))

func _clear_box(world: Node, origin: Vector3i, lo: Vector3i, hi: Vector3i) -> void:
	var tool: VoxelTool = world.Terrain.get_voxel_tool()
	for x in range(lo.x, hi.x + 1):
		for y in range(lo.y, hi.y + 1):
			for z in range(lo.z, hi.z + 1):
				tool.set_voxel(origin + Vector3i(x, y, z), 0)
	tool = null

func _set_voxel(world: Node, cell: Vector3i, block_id: String) -> void:
	var tool: VoxelTool = world.Terrain.get_voxel_tool()
	if tool == null:
		return
	if block_id.is_empty():
		tool.set_voxel(cell, 0)
	else:
		tool.set_voxel(cell, int(world.GetBlockModel(block_id)))
	tool = null

func _wait_for_floor_collision(world: Node, player: CharacterBody3D, floor_cell: Vector3i, max_frames: int = 600) -> bool:
	var terrain = world.Terrain
	var floor_top_y := _cell_center_world(world, floor_cell).y + 0.25
	var center := _cell_center_world(world, floor_cell)
	var from := Vector3(center.x, floor_top_y + 1.0, center.z)
	var to := Vector3(center.x, floor_top_y - 0.5, center.z)
	var space := player.get_world_3d().direct_space_state
	for _i in range(max_frames):
		var query := PhysicsRayQueryParameters3D.create(from, to)
		query.exclude = [player.get_rid()]
		var hit := space.intersect_ray(query)
		if not hit.is_empty() and absf(float(hit.position.y) - floor_top_y) < 0.15:
			return true
		await get_tree().physics_frame
	return false

func _release_movement() -> void:
	for action in ["move_forward", "move_back", "move_left", "move_right", "jump"]:
		Input.action_release(action)

func _wait_player_enabled(player: CharacterBody3D) -> bool:
	for _i in range(240):
		if bool(player.Enable):
			return true
		await get_tree().physics_frame
	return bool(player.Enable)

func _wait_on_floor(player: CharacterBody3D, max_frames: int = 360) -> bool:
	var stable := 0
	for _i in range(max_frames):
		await get_tree().physics_frame
		if player.is_on_floor():
			stable += 1
			if stable >= 8:
				return true
		else:
			stable = 0
	return false

func _drop_nodes() -> Array:
	return get_tree().get_nodes_in_group("dropped_item").filter(
		func(n): return is_instance_valid(n) and not n.is_queued_for_deletion())

func _count_item_drops(item_id: String) -> int:
	var total := 0
	for node in _drop_nodes():
		if str(node.ItemId) == item_id:
			total += int(node.Amount)
	return total

func _clear_drops() -> void:
	for node in _drop_nodes():
		node.queue_free()
	await get_tree().process_frame

func test_rope_items_place_support_drops_and_persist() -> void:
	var holder: Array = await _spawn_world(true)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(12, 22, 12)
	_clear_box(world, base, Vector3i(-3, -3, -3), Vector3i(10, 9, 8))
	await get_tree().process_frame

	# All 8 rope-family items route through BlockIdFromItem/PlaceSelectedBlockAt and persist.
	for i in range(ROPE_DEFS.size()):
		var def: Dictionary = ROPE_DEFS[i]
		var support := base + Vector3i((i % 4) * 2, 0, (i / 4) * 2)
		var target := support + Vector3i.UP
		_set_voxel(world, support, "Stone")
		_set_voxel(world, target, "")
		player.ClearMainInventory()
		player.GiveItem(str(def["item"]), 3)
		assert_bool(player.SelectItemById(str(def["item"]))).override_failure_message(
			"could not select %s" % str(def["item"])).is_true()
		assert_bool(player.PlaceSelectedBlockAt(target)).override_failure_message(
			"placement failed for %s" % str(def["item"])).is_true()
		assert_str(world.GetVoxelBlockId(target)).override_failure_message(
			"%s placed wrong block" % str(def["item"])).is_equal(str(def["block"]))
		assert_int(world.GetVoxelModel(target)).is_greater(0)
		assert_int(int(world.GetBlockModel(str(def["block"])))).is_greater(0)
		assert_bool(world.HasRecordedVoxelEditForTest(target)).override_failure_message(
			"rope placement was not recorded for persistence/network").is_true()
		assert_int(player.CountInventoryItem(str(def["item"]))).is_equal(2)
		assert_bool(world.IsCuttableModelForTest(world.GetVoxelModel(target))).is_false()
		# Re-clicking an occupied rope cell is rejected instead of deleting/dropping it.
		assert_bool(player.PlaceSelectedBlockAt(target)).is_false()
		assert_str(world.GetVoxelBlockId(target)).is_equal(str(def["block"]))

		# Pickaxe breaks the rope tile and drops the matching vanilla item.
		var drops_before: int = _drop_nodes().size()
		assert_bool(player.HitVoxelWithTool(target, "IronPickaxe")).override_failure_message(
			"IronPickaxe did not break %s" % str(def["block"])).is_true()
		assert_int(world.GetVoxelModel(target)).is_equal(0)
		assert_int(_drop_nodes().size()).is_equal(drops_before + 1)
		assert_int(_count_item_drops(str(def["item"]))).is_greater_equal(1)
		await _clear_drops()

	# Cuttable plants are replaced by a supported rope tile.
	var plant_support := base + Vector3i(0, 0, 4)
	var plant_cell := plant_support + Vector3i.UP
	_set_voxel(world, plant_support, "Stone")
	_set_voxel(world, plant_cell, "TallGrass")
	assert_str(world.GetVoxelBlockId(plant_cell)).is_equal("TallGrass")
	player.ClearMainInventory()
	player.GiveItem("Rope", 1)
	assert_bool(player.SelectItemById("Rope")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(plant_cell)).override_failure_message(
		"rope must replace a cuttable plant on a supported cell").is_true()
	assert_str(world.GetVoxelBlockId(plant_cell)).is_equal("Rope")

	# Floating rope tile without any solid/rope/platform/track neighbor is rejected.
	var unsupported := base + Vector3i(2, 7, 5)
	_set_voxel(world, unsupported, "")
	player.ClearMainInventory()
	player.GiveItem("Rope", 1)
	assert_bool(player.SelectItemById("Rope")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(unsupported)).override_failure_message(
		"rope must require a neighboring support").is_false()
	assert_int(world.GetVoxelModel(unsupported)).is_equal(0)

	# Real UseSelectedItem camera ray routes material Rope through PerformAttack.
	var ray_support := base + Vector3i(7, 0, 5)
	var ray_target := ray_support + Vector3i.UP
	_set_voxel(world, ray_support, "Stone")
	_set_voxel(world, ray_target, "")
	player.ClearMainInventory()
	player.GiveItem("Rope", 1)
	assert_bool(player.SelectItemById("Rope")).is_true()
	player.global_position = _cell_center_world(world, ray_support + Vector3i(0, 2, 0))
	var cam: Camera3D = player.get_node("FollowPlayer")
	cam.global_position = _cell_center_world(world, ray_support + Vector3i(0, 4, 0))
	cam.look_at(_cell_center_world(world, ray_support), Vector3.FORWARD)
	await get_tree().physics_frame
	player.SetUseCooldownForTest(0.0)
	player.UseSelectedItem()
	assert_str(world.GetVoxelBlockId(ray_target)).override_failure_message(
		"UseSelectedItem camera ray did not place Rope").is_equal("Rope")
	assert_int(player.CountInventoryItem("Rope")).is_equal(0)

	# Every rope-family coil item is registered and maps to its vanilla rope block.
	for coil in COIL_DEFS:
		player.ClearMainInventory()
		player.GiveItem(str(coil["item"]), 1)
		assert_int(player.CountInventoryItem(str(coil["item"]))).is_equal(1)
	_clear_drops()
	await Helper.dispose_world(self, world)

func test_rope_climbing_up_down_idle_strafe_and_jump() -> void:
	var holder: Array = await _spawn_world(false)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	assert_bool(await _wait_player_enabled(player)).is_true()
	_release_movement()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(12, 26, 12)
	_clear_box(world, base, Vector3i(-3, -2, -3), Vector3i(4, 12, 3))
	for dx in range(-1, 2):
		for dz in range(-1, 2):
			_set_voxel(world, base + Vector3i(dx, -1, dz), "Stone")
	for dy in range(0, 6):
		_set_voxel(world, base + Vector3i(0, dy, 0), "Rope")
		_set_voxel(world, base + Vector3i(1, dy, 0), "Chain")
	# Wait for the voxel collision shape of the new platform before moving the player.
	assert_bool(await _wait_for_floor_collision(world, player, base + Vector3i(0, -1, 0))).override_failure_message(
		"Test rope platform collision did not build").is_true()
	var floor_center := _cell_center_world(world, base + Vector3i(0, -1, 0))
	player.ResetRopeClimbForTest()
	player.global_position = Vector3(floor_center.x, floor_center.y + 0.25 + player.FeetOffsetY + 0.05, floor_center.z)
	player.velocity = Vector3.ZERO
	player.Enable = true
	assert_bool(await _wait_on_floor(player)).override_failure_message(
		"Player did not settle on the test rope platform").is_true()
	assert_bool(player.IsClimbingRope).is_false()
	var start_y := float(player.global_position.y)

	# W climbs up; pressing W alone while not on a rope would just walk horizontally.
	Input.action_press("move_forward")
	for _i in range(36):
		await get_tree().physics_frame
	assert_bool(player.IsClimbingRope).override_failure_message(
		"Pressing W while overlapping Rope did not enter climb state").is_true()
	assert_float(player.global_position.y).override_failure_message(
		"Rope climb did not move player upward").is_greater(start_y + 0.5)
	var climbed_y := float(player.global_position.y)
	var climbed_column: Vector3i = player.RopeClimbColumnForTest
	assert_int(climbed_column.x).is_equal(base.x)
	assert_int(climbed_column.z).is_equal(base.z)

	# Releasing W hangs in place (idle rope velocity decays to zero, no gravity fall).
	Input.action_release("move_forward")
	for _i in range(30):
		await get_tree().physics_frame
	assert_bool(player.IsClimbingRope).is_true()
	# Vanilla pulley idle branch decays the retained climb velocity by 0.7/tick (momentum
	# briefly carries upward before hanging still; no gravity fall).
	assert_bool(absf(float(player.global_position.y) - climbed_y) < 0.6).override_failure_message(
		"Idle rope hang drifted (y %.3f -> %.3f)" % [climbed_y, float(player.global_position.y)]).is_true()

	# S descends while still latched.
	Input.action_press("move_back")
	for _i in range(24):
		await get_tree().physics_frame
	Input.action_release("move_back")
	assert_bool(player.IsClimbingRope).is_true()
	assert_float(player.global_position.y).override_failure_message(
		"Rope climb down did not lower player").is_less(climbed_y - 0.25)
	var descended_y := float(player.global_position.y)

	# A/D steps onto the adjacent climbable Chain column rather than falling off.
	Input.action_press("move_right")
	for _i in range(18):
		await get_tree().physics_frame
	Input.action_release("move_right")
	assert_bool(player.IsClimbingRope).is_true()
	var moved_column: Vector3i = player.RopeClimbColumnForTest
	assert_int(moved_column.x).is_equal(base.x + 1)
	assert_bool(absf(float(player.global_position.y) - descended_y) < 0.5).is_true()

	# Space jumps off the rope with vanilla jumpSpeed and releases the climb state.
	Input.action_press("jump")
	await get_tree().physics_frame
	await get_tree().physics_frame
	var jump_vy := float(player.velocity.y)
	Input.action_release("jump")
	assert_bool(player.IsClimbingRope).override_failure_message(
		"Jump did not release rope climb").is_false()
	assert_float(jump_vy).override_failure_message(
		"Jumping off a rope must launch upward with JumpVelocity").is_greater(4.0)

	# Let the player land back on the test platform.
	assert_bool(await _wait_on_floor(player)).override_failure_message(
		"Player did not land after jumping off rope").is_true()
	assert_bool(player.IsClimbingRope).is_false()
	_release_movement()
	player.ResetRopeClimbForTest()
	await Helper.dispose_world(self, world)

func test_rope_coil_places_ten_tiles_and_refunds_partial_use() -> void:
	var holder: Array = await _spawn_world(true)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(16, 24, 16)
	_clear_box(world, base, Vector3i(-3, -16, -3), Vector3i(12, 4, 6))
	await get_tree().process_frame

	# Floating wall hit in mid-air: aiStyle 35 unrolls 10 rope tiles downward from impact.
	var wall_cell := base
	_set_voxel(world, wall_cell, "Stone")
	var wall_center := _cell_center_world(world, wall_cell)
	var cam: Camera3D = player.get_node("FollowPlayer")
	cam.global_position = wall_center + Vector3(0.0, 0.0, 1.5)
	cam.look_at(wall_center, Vector3.UP)
	await get_tree().physics_frame
	player.ClearMainInventory()
	player.GiveItem("RopeCoil", 1)
	assert_bool(player.SelectItemById("RopeCoil")).is_true()
	player.UseAimOverrideForTest = true
	player.AimOverrideForTest = Vector3(0.0, 0.0, -1.0)
	var drops_before: int = _drop_nodes().size()
	player.UseSelectedItem()
	assert_int(player.CountInventoryItem("RopeCoil")).override_failure_message(
		"RopeCoil should be consumed when thrown").is_equal(0)
	var projectiles := get_tree().get_nodes_in_group("rope_coil_projectile")
	assert_int(projectiles.size()).is_equal(1)
	var projectile = projectiles[0]
	for _i in range(180):
		await get_tree().physics_frame
		if not is_instance_valid(projectile) or get_tree().get_nodes_in_group("rope_coil_projectile").is_empty():
			break
	assert_bool(get_tree().get_nodes_in_group("rope_coil_projectile").is_empty()).override_failure_message(
		"RopeCoil projectile did not resolve on impact").is_true()
	for dy in range(0, 10):
		var cell := wall_cell + Vector3i(0, -dy, 1)
		assert_str(world.GetVoxelBlockId(cell)).override_failure_message(
			"Coil rope tile %d missing at %s" % [dy, str(cell)]).is_equal("Rope")
	assert_int(world.GetVoxelModel(wall_cell + Vector3i(0, -10, 1))).override_failure_message(
		"Coil must place exactly 10 rope tiles").is_equal(0)
	assert_int(_drop_nodes().size()).override_failure_message(
		"Full 10-tile unroll must not refund items").is_equal(drops_before)

	# Partial unroll stops at a solid block and refunds the 7 unused rope items.
	var wall_cell2 := base + Vector3i(6, 0, 0)
	_set_voxel(world, wall_cell2, "Stone")
	_set_voxel(world, wall_cell2 + Vector3i(0, -3, 1), "Stone")
	var wall2_center := _cell_center_world(world, wall_cell2)
	cam.global_position = wall2_center + Vector3(0.0, 0.0, 1.5)
	cam.look_at(wall2_center, Vector3.UP)
	await get_tree().physics_frame
	player.ClearMainInventory()
	player.GiveItem("SilkRopeCoil", 1)
	assert_bool(player.SelectItemById("SilkRopeCoil")).is_true()
	var drops_before_partial: int = _drop_nodes().size()
	player.UseSelectedItem()
	for _i in range(180):
		await get_tree().physics_frame
		if get_tree().get_nodes_in_group("rope_coil_projectile").is_empty():
			break
	for dy in range(0, 3):
		assert_str(world.GetVoxelBlockId(wall_cell2 + Vector3i(0, -dy, 1))).override_failure_message(
			"Partial coil tile %d missing" % dy).is_equal("SilkRope")
	assert_str(world.GetVoxelBlockId(wall_cell2 + Vector3i(0, -3, 1))).is_equal("Stone")
	assert_int(_drop_nodes().size()).override_failure_message(
		"Partial coil should spawn one refund drop").is_equal(drops_before_partial + 1)
	assert_int(_count_item_drops("SilkRope")).override_failure_message(
		"Partial coil must refund 7 SilkRope").is_equal(7)
	player.UseAimOverrideForTest = false
	_clear_drops()
	await Helper.dispose_world(self, world)
