extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const ACTIONS := ["jump", "move_left", "move_right", "move_forward", "move_back"]

# Vanilla 1.4.6.2 climbing/wall-slide accessories:
# - spikedBoots: ClimbingClaws/ShoeSpikes +1 each, TigerClimbingGear/FrogWebbing/FrogGear +2,
#   MasterNinjaGear = 2.
# - spikedBoots 1: slow slide 0.5 px/tick (4 holding down) when falling > 0.5 px/tick.
# - spikedBoots 2: gravity-cancel cling (neutral) or 4 px/tick fast drop holding down.
# - Wall jump: full jumpHeight + 3 px/tick horizontal push away, refreshes double jumps.
# - FrogWebbing/FrogGear also autoJump, +1.6 jumpSpeed, +10 extraFall; FrogGear accFlipper.

const FLAG_CASES := [
	{"ids": ["ClimbingClaws"], "spiked": 1, "auto": false, "boost": 0.0, "fall": 0, "flipper": false},
	{"ids": ["ShoeSpikes"], "spiked": 1, "auto": false, "boost": 0.0, "fall": 0, "flipper": false},
	{"ids": ["ClimbingClaws", "ShoeSpikes"], "spiked": 2, "auto": false, "boost": 0.0, "fall": 0, "flipper": false},
	{"ids": ["TigerClimbingGear"], "spiked": 2, "auto": false, "boost": 0.0, "fall": 0, "flipper": false},
	{"ids": ["FrogWebbing"], "spiked": 2, "auto": true, "boost": 1.6, "fall": 10, "flipper": false},
	{"ids": ["FrogGear"], "spiked": 2, "auto": true, "boost": 1.6, "fall": 10, "flipper": true},
	{"ids": ["MasterNinjaGear"], "spiked": 2, "auto": false, "boost": 0.0, "fall": 0, "flipper": false},
]

func _spawn_world(disable_physics: bool = true) -> Array:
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
			npc.visible = false
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.set_process(false)
	if disable_physics:
		player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	player.Health = 100000
	player.HealthMax = 100000
	player.Godmode = false
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.ResetWallSlideStateForTest()
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _release_actions() -> void:
	for action in ACTIONS:
		Input.action_release(str(action))

func _equip(player: CharacterBody3D, ids: Array) -> void:
	player.ClearEquippedGear()
	player.ClearAllBuffsForTest()
	player.ClearMainInventory()
	for item_id in ids:
		player.GiveItem(str(item_id), 1)
		assert_bool(player.EquipAccessory(str(item_id))).override_failure_message(
			"EquipAccessory failed for " + str(item_id)).is_true()
		player.ClearMainInventory()

func _close(actual: float, expected: float, message: String, epsilon: float = 0.02) -> void:
	assert_bool(absf(actual - expected) <= epsilon).override_failure_message(
		"%s: expected %.4f, got %.4f" % [message, expected, actual]).is_true()

func test_spiked_boots_flags_and_frog_auto_jump_stats() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	for case in FLAG_CASES:
		var ids: Array = case["ids"]
		_equip(player, ids)
		assert_int(int(player.SpikedBootsCount)).override_failure_message(
			str(ids) + " spikedBoots").is_equal(int(case["spiked"]))
		assert_bool(bool(player.ClimbingAutoJumpActive)).override_failure_message(
			str(ids) + " autoJump").is_equal(bool(case["auto"]))
		assert_float(float(player.ClimbingJumpSpeedBoostPx)).override_failure_message(
			str(ids) + " jumpSpeedBoost").is_equal_approx(float(case["boost"]), 0.001)
		assert_int(int(player.ClimbingExtraFallBlocks)).override_failure_message(
			str(ids) + " extraFall").is_equal(int(case["fall"]))
		assert_bool(bool(player.HasFlipperSwim)).override_failure_message(
			str(ids) + " accFlipper").is_equal(bool(case["flipper"]))

	_equip(player, [])
	assert_int(int(player.SpikedBootsCount)).is_equal(0)
	assert_bool(bool(player.ClimbingAutoJumpActive)).is_false()

	await Helper.dispose_world(self, world)

func _build_wall_arena(world: Node, player: CharacterBody3D) -> Vector3:
	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var local: Vector3 = terrain.to_local(player.global_position)
	var base := Vector3i(local.floor())
	var half_height_cells := float(player.FeetOffsetY) / 0.5
	var feet_cell_y := int(floor(local.y - half_height_cells))
	var floor_y := feet_cell_y - 1
	var wall_x := base.x + 2
	for x in range(base.x - 2, base.x + 9):
		for z in range(base.z - 3, base.z + 4):
			for y in range(feet_cell_y, feet_cell_y + 32):
				tool.set_voxel(Vector3i(x, y, z), 0)
			tool.set_voxel(Vector3i(x, floor_y, z), int(world.GetBlockModel("Stone")))
	# Wall column on +X side spanning lower body/head height.
	for z in range(base.z - 2, base.z + 3):
		for y in range(feet_cell_y, feet_cell_y + 28):
			tool.set_voxel(Vector3i(wall_x, y, z), int(world.GetBlockModel("Stone")))
	tool = null
	var stand_local := Vector3(
		wall_x - 0.9 - 0.05,
		floor_y + 1 + half_height_cells + 0.01,
		base.z + 0.5)
	player.global_position = terrain.to_global(stand_local)
	player.velocity = Vector3.ZERO
	player.ResetWallSlideStateForTest()
	return terrain.to_global(stand_local)

func _arena_spawn() -> Array:
	var holder: Array = await _spawn_world(false)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	_release_actions()
	var stand_world := _build_wall_arena(world, player)
	for _i in range(30):
		await get_tree().physics_frame
		if player.is_on_floor() and absf(float(player.velocity.y)) < 0.05:
			break
	assert_bool(player.is_on_floor()).is_true()
	# Voxel edits queue collision remeshing asynchronously; wait until the +X wall
	# collision shape is actually queryable before testing wall-slide physics.
	var wall_ready := false
	for _i in range(180):
		var space: PhysicsDirectSpaceState3D = player.get_world_3d().direct_space_state
		var query := PhysicsRayQueryParameters3D.create(
			player.global_position, player.global_position + Vector3(1.2, 0.0, 0.0))
		query.exclude = [player.get_rid()]
		var hit := space.intersect_ray(query)
		if not hit.is_empty() and float(hit["position"].x - player.global_position.x) < 0.8:
			wall_ready = true
			break
		await get_tree().physics_frame
	assert_bool(wall_ready).override_failure_message("Timed out waiting for voxel wall collision.").is_true()
	return [world, player, stand_world]

func _wait_for_slide(player: CharacterBody3D, max_frames: int = 120) -> bool:
	for _i in range(max_frames):
		await get_tree().physics_frame
		if bool(player.WallSlidingActive):
			return true
	return false

func test_spiked_boots_one_slow_slide_and_wall_jump() -> void:
	var holder: Array = await _arena_spawn()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	_equip(player, ["ClimbingClaws"])
	assert_int(int(player.SpikedBootsCount)).is_equal(1)
	await get_tree().physics_frame

	Input.action_press("move_right")
	Input.action_press("jump")
	for _i in range(3):
		await get_tree().physics_frame
	Input.action_release("jump")
	var sliding := await _wait_for_slide(player, 150)
	assert_bool(sliding).override_failure_message(
		"ClimbingClaws should enter wall slide while falling against wall").is_true()
	# spikedBoots 1: 0.5 px/tick down set before gravity (0.4 px/tick) -> ~0.9 px/tick = -1.6875 m/s.
	assert_float(float(player.velocity.y)).override_failure_message(
		"spikedBoots 1 slow slide vertical velocity").is_between(-2.4, -0.5)
	var y_before := float(player.global_position.y)
	for _i in range(8):
		await get_tree().physics_frame
		assert_bool(bool(player.WallSlidingActive)).is_true()
	var y_after := float(player.global_position.y)
	var dropped := y_before - y_after
	assert_bool(dropped > 0.08 and dropped < 0.55).override_failure_message(
		"Slow wall slide 8 frames should drop ~0.22m, got %.3f" % dropped).is_true()

	# Wall jump: jump while sliding sets full jumpSpeed up and pushes -X at 3 px/tick (5.625 m/s).
	Input.action_press("jump")
	for _i in range(2):
		await get_tree().physics_frame
	Input.action_release("jump")
	Input.action_release("move_right")
	assert_bool(float(player.velocity.x) < -1.0).override_failure_message(
		"Wall jump should push away from +X wall, vx=%.3f" % float(player.velocity.x)).is_true()
	assert_bool(float(player.velocity.y) > 3.0).override_failure_message(
		"Wall jump should launch upward, vy=%.3f" % float(player.velocity.y)).is_true()
	assert_bool(bool(player.WallSlidingActive)).is_false()
	_release_actions()
	await Helper.dispose_world(self, world)

func test_spiked_boots_two_cling_and_fast_drop() -> void:
	var holder: Array = await _arena_spawn()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	_equip(player, ["TigerClimbingGear"])
	assert_int(int(player.SpikedBootsCount)).is_equal(2)
	await get_tree().physics_frame

	Input.action_press("move_right")
	Input.action_press("jump")
	for _i in range(3):
		await get_tree().physics_frame
	Input.action_release("jump")
	var sliding := await _wait_for_slide(player, 150)
	assert_bool(sliding).override_failure_message(
		"TigerClimbingGear should cling while falling against wall").is_true()
	_close(float(player.velocity.y), 0.0, "spikedBoots 2 neutral cling cancels gravity", 0.6)
	var y_before := float(player.global_position.y)
	for _i in range(20):
		await get_tree().physics_frame
		if bool(player.WallSlidingActive):
			_close(float(player.velocity.y), 0.0, "cling stays gravity-cancelled", 0.6)
	var y_after := float(player.global_position.y)
	assert_bool(absf(y_after - y_before) < 0.25).override_failure_message(
		"Cling should hover near same height, moved %.3f" % (y_after - y_before)).is_true()

	# Holding move_back (controlDown) fast-drops at 4 px/tick (~-7.5 m/s before gravity).
	Input.action_press("move_back")
	for _i in range(4):
		await get_tree().physics_frame
	assert_bool(bool(player.WallSlidingActive)).override_failure_message(
		"Holding down should keep wall slide active").is_true()
	assert_bool(float(player.velocity.y) < -5.0).override_failure_message(
		"spikedBoots 2 fast drop vertical velocity should be < -5, got %.3f" % float(player.velocity.y)).is_true()
	_release_actions()
	await Helper.dispose_world(self, world)

func test_frog_webbing_and_frog_gear_auto_jump_physics() -> void:
	var holder: Array = await _arena_spawn()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	_release_actions()
	# Baseline held jump peak with no accessories.
	var base_ground := float(player.global_position.y)
	Input.action_press("jump")
	var base_peak := base_ground
	for _i in range(48):
		await get_tree().physics_frame
		base_peak = maxf(base_peak, float(player.global_position.y))
	Input.action_release("jump")
	for _i in range(90):
		await get_tree().physics_frame
		if player.is_on_floor():
			break
	var base_rise := base_peak - base_ground

	for item_id in ["FrogWebbing", "FrogGear"]:
		_equip(player, [str(item_id)])
		player.global_position.y = base_ground + 0.05
		player.velocity = Vector3.ZERO
		await get_tree().physics_frame
		for _i in range(20):
			await get_tree().physics_frame
			if player.is_on_floor():
				break
		var ground_y := float(player.global_position.y)
		Input.action_press("jump")
		var peak := ground_y
		var takeoffs := 0
		var prev_vy := 0.0
		for _i in range(150):
			await get_tree().physics_frame
			var vy := float(player.velocity.y)
			if vy > 8.0 and prev_vy < 2.0:
				takeoffs += 1
			peak = maxf(peak, float(player.global_position.y))
			prev_vy = vy
		Input.action_release("jump")
		assert_bool(peak - ground_y > base_rise + 1.0).override_failure_message(
			"%s jumpBoost peak %.3f should exceed base %.3f +1m" % [
				str(item_id), peak - ground_y, base_rise]).is_true()
		assert_int(takeoffs).override_failure_message(
			"%s autoJump should rebound while holding jump (takeoffs=%d)" % [
				str(item_id), takeoffs]).is_greater_equal(2)
		for _i in range(90):
			await get_tree().physics_frame
			if player.is_on_floor():
				break
	_release_actions()
	await Helper.dispose_world(self, world)
