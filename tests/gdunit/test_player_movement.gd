extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const MOVE_ACTIONS := ["move_left", "move_right", "move_forward", "move_back", "jump", "reverse_gravity"]

# PLAYER-MOBILITY-VANILLA-PARITY integration coverage:
# - vanilla run speed 3 px/tick (5.625 m/s), acceleration 0.08 px/tick^2 (9 m/s^2),
#   deceleration 0.2 px/tick^2 (22.5 m/s^2); no instant acceleration.
# - held jump 5.01 px/tick x 15 ticks reaches ~6.13 blocks; tap jump ~1.8 blocks;
#   Cloud in a Bottle double jump; terminal fall 10.01 px/tick (18.77 m/s).
# - Featherfall slowFall caps (maxFall/3 and /10 while holding Up) and vanilla debuff math.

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
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _release_actions() -> void:
	for action in MOVE_ACTIONS:
		Input.action_release(action)

func _feet_offset_local(player: CharacterBody3D) -> float:
	return float(player.FeetOffsetY) / 0.5

func _prepare_arena(world: Node, player: CharacterBody3D) -> Vector3:
	# Flat test floor + tall clear shaft above the spawn so movement/jump/fall are isolated.
	var terrain: VoxelTerrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var base := Vector3i(terrain.to_local(player.global_position).floor())
	var feet_cell_y := int(floor(terrain.to_local(player.global_position).y - _feet_offset_local(player)))
	var floor_y := feet_cell_y - 1
	for x in range(base.x - 3, base.x + 18):
		for z in range(base.z - 2, base.z + 3):
			for y in range(feet_cell_y, feet_cell_y + 36):
				tool.set_voxel(Vector3i(x, y, z), 0)
			tool.set_voxel(Vector3i(x, floor_y, z), int(world.GetBlockModel("Stone")))
	return Vector3(base.x + 0.5, feet_cell_y + _feet_offset_local(player) + 0.05, base.z + 0.5)

func _place_standing(world: Node, player: CharacterBody3D, stand_local: Vector3) -> void:
	player.global_position = world.Terrain.to_global(stand_local)
	player.velocity = Vector3.ZERO
	var stable := 0
	for _i in range(30):
		await get_tree().physics_frame
		if player.is_on_floor() and absf(float(player.velocity.y)) < 0.05:
			stable += 1
			if stable >= 3:
				return
		else:
			stable = 0
	assert_bool(player.is_on_floor()).override_failure_message(
		"Player failed to settle on the test arena floor").is_true()

func _horizontal_speed(player: CharacterBody3D) -> float:
	return Vector3(player.velocity.x, 0.0, player.velocity.z).length()

func test_run_speed_acceleration_and_deceleration() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var stand_local: Vector3 = _prepare_arena(world, player)
	await _place_standing(world, player, stand_local)
	_release_actions()
	player.ClearEquippedGear()
	player.RemoveBuff("Swiftness")
	player.RemoveBuff("Slow")
	player.RemoveBuff("Chilled")
	player.RemoveBuff("Frozen")
	await get_tree().process_frame

	# Base movement speed is vanilla 3 px/tick = 5.625 m/s, reached via 0.08 px/tick^2
	# (9 m/s^2) acceleration rather than an instant set.
	Input.action_press("move_right")
	await get_tree().physics_frame
	await get_tree().physics_frame
	var early_speed := _horizontal_speed(player)
	# Early ticks must be far below the 5.625 m/s cap (no instant velocity snap).
	assert_bool(early_speed > 0.05 and early_speed < 0.8).override_failure_message(
		"Early movement ticks should accelerate from vanilla 0.08 px/tick^2 (~0.15 m/s per tick), got %.3f" % early_speed).is_true()
	for _i in range(43):
		await get_tree().physics_frame
	var top_speed := _horizontal_speed(player)
	assert_bool(absf(top_speed - 5.625) < 0.35).override_failure_message(
		"Base run speed should approach vanilla 3 px/tick = 5.625 m/s, got %.3f" % top_speed).is_true()
	Input.action_release("move_right")
	await get_tree().physics_frame
	await get_tree().physics_frame
	var released_speed := _horizontal_speed(player)
	assert_bool(released_speed > 2.0 and released_speed < top_speed - 0.4).override_failure_message(
		"Releasing movement should decelerate by vanilla runSlowdown (~0.375 m/s per tick), got %.3f from %.3f" % [
			released_speed, top_speed]).is_true()

	# Positive buffs multiply into maxRunSpeed and runAcceleration; Slow/Chilled use vanilla
	# strongest-move-speed-debuff rather than stacking additively with positive bonuses.
	await _place_standing(world, player, stand_local)
	await get_tree().process_frame
	player.ApplyBuff("Swiftness", 30.0)
	player.ApplyBuff("Slow", 30.0)
	await get_tree().process_frame
	assert_bool(absf(float(player.EffectiveSpeed) - 3.0 * 1.25 * 0.5) < 0.01).override_failure_message(
		"Swiftness + Slow should be 3 * 1.25 * 0.5 = 1.875, got %.3f" % float(player.EffectiveSpeed)).is_true()
	player.RemoveBuff("Slow")
	player.ApplyBuff("Chilled", 30.0)
	await get_tree().process_frame
	assert_bool(absf(float(player.EffectiveSpeed) - 3.0 * 1.25 * 0.75) < 0.01).override_failure_message(
		"Swiftness + Chilled should be 3 * 1.25 * 0.75 = 2.8125, got %.3f" % float(player.EffectiveSpeed)).is_true()
	Input.action_press("move_right")
	for _i in range(70):
		await get_tree().physics_frame
	var slowed_top := _horizontal_speed(player)
	Input.action_release("move_right")
	assert_bool(absf(slowed_top - 2.8125 * 1.875) < 0.4).override_failure_message(
		"Actual run velocity should match EffectiveSpeed * 1.875 = %.3f, got %.3f" % [
			2.8125 * 1.875, slowed_top]).is_true()
	_release_actions()
	player.RemoveBuff("Swiftness")
	player.RemoveBuff("Chilled")
	await get_tree().process_frame
	await Helper.dispose_world(self, world)

func test_jump_hold_tap_double_and_terminal_fall() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var stand_local: Vector3 = _prepare_arena(world, player)
	await _place_standing(world, player, stand_local)
	_release_actions()

	# Held jump: vanilla 5.01 px/tick for 15 held ticks + gravity peaks ~6.13 tiles (3.065 m).
	# Holding jump through landing must not auto-rebound.
	var ground_y := float(player.global_position.y)
	Input.action_press("jump")
	var hold_peak := ground_y
	var landed_y := -9999.0
	for _i in range(110):
		await get_tree().physics_frame
		hold_peak = maxf(hold_peak, float(player.global_position.y))
		if _i == 100:
			landed_y = float(player.global_position.y)
	Input.action_release("jump")
	var hold_rise := hold_peak - ground_y
	assert_bool(absf(hold_rise - 3.0647) < 0.3).override_failure_message(
		"Held jump should reach vanilla ~6.13 tiles (3.065 m), got %.3f m" % hold_rise).is_true()
	assert_bool(absf(landed_y - ground_y) < 0.15 and player.is_on_floor()).override_failure_message(
		"Holding jump through landing must not auto-rebound (y %.3f vs ground %.3f)" % [
			landed_y, ground_y]).is_true()

	# Tap jump: releasing after one tick gives the short vanilla jump (~1.8 tiles = 0.904 m).
	await _place_standing(world, player, stand_local)
	ground_y = float(player.global_position.y)
	Input.action_press("jump")
	await get_tree().physics_frame
	await get_tree().physics_frame
	Input.action_release("jump")
	var tap_peak := ground_y
	for _i in range(70):
		await get_tree().physics_frame
		tap_peak = maxf(tap_peak, float(player.global_position.y))
		if player.is_on_floor() and _i > 10:
			break
	var tap_rise := tap_peak - ground_y
	assert_bool(absf(tap_rise - 0.90375) < 0.2).override_failure_message(
		"Tap jump should reach vanilla ~1.81 tiles (0.904 m), got %.3f m" % tap_rise).is_true()
	assert_bool(hold_rise > tap_rise + 1.5).override_failure_message(
		"Holding jump must be significantly higher than tapping (%.3f vs %.3f)" % [hold_rise, tap_rise]).is_true()

	# Cloud in a Bottle double jump: jump 0.75 * jumpHeight ticks at current jumpSpeed.
	player.GiveItem("CloudInABottle", 1)
	assert_bool(player.EquipAccessory("CloudInABottle")).is_true()
	await _place_standing(world, player, stand_local)
	ground_y = float(player.global_position.y)
	Input.action_press("jump")
	var double_peak := ground_y
	for _i in range(18):
		await get_tree().physics_frame
		double_peak = maxf(double_peak, float(player.global_position.y))
	Input.action_release("jump")
	await get_tree().physics_frame
	Input.action_press("jump")
	for _i in range(70):
		await get_tree().physics_frame
		double_peak = maxf(double_peak, float(player.global_position.y))
	Input.action_release("jump")
	var double_rise := double_peak - ground_y
	assert_bool(double_rise > hold_rise + 0.5).override_failure_message(
		"Cloud in a Bottle mid-air jump should exceed a single held jump (%.3f vs %.3f)" % [
			double_rise, hold_rise]).is_true()
	for _i in range(90):
		await get_tree().physics_frame
		if player.is_on_floor():
			break
	player.ClearEquippedGear()
	await get_tree().process_frame

	# Terminal fall speed: vanilla maxFallSpeed 10.01 px/tick = 18.76875 m/s.
	await _place_standing(world, player, stand_local)
	player.velocity = Vector3.ZERO
	player.global_position = world.Terrain.to_global(stand_local + Vector3(0.0, 25.0, 0.0))
	var max_fall := 0.0
	for _i in range(55):
		await get_tree().physics_frame
		max_fall = maxf(max_fall, -float(player.velocity.y))
	assert_bool(absf(max_fall - 18.76875) < 0.35).override_failure_message(
		"Terminal fall speed should clamp at vanilla 10.01 px/tick = 18.769 m/s, got %.3f" % max_fall).is_true()
	_release_actions()
	await Helper.dispose_world(self, world)

func test_featherfall_caps_and_status_speed_math() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var stand_local: Vector3 = _prepare_arena(world, player)
	await _place_standing(world, player, stand_local)
	_release_actions()
	player.ClearEquippedGear()
	await get_tree().process_frame

	# Vanilla slowFall caps: maxFallSpeed/3 (6.256 m/s) normally, /10 (1.877 m/s) while
	# holding Up (move_forward); gravity is divided by 3 or 10 respectively.
	assert_bool(absf(float(player.FeatherfallVelocityCap(false)) + 6.25625) < 0.001).is_true()
	assert_bool(absf(float(player.FeatherfallVelocityCap(true)) + 1.876875) < 0.001).is_true()
	player.ApplyBuff("Featherfall", 120.0)
	player.global_position = world.Terrain.to_global(stand_local + Vector3(0.0, 24.0, 0.0))
	player.velocity = Vector3.ZERO
	var normal_cap := 0.0
	for _i in range(70):
		await get_tree().physics_frame
		normal_cap = maxf(normal_cap, -float(player.velocity.y))
	assert_bool(absf(normal_cap - 6.25625) < 0.35).override_failure_message(
		"Featherfall terminal fall should cap at maxFallSpeed/3 = 6.256 m/s, got %.3f" % normal_cap).is_true()

	Input.action_press("move_forward")
	player.velocity = Vector3.ZERO
	player.global_position = world.Terrain.to_global(stand_local + Vector3(0.0, 20.0, 0.0))
	var glide_cap := 0.0
	for _i in range(70):
		await get_tree().physics_frame
		glide_cap = maxf(glide_cap, -float(player.velocity.y))
	Input.action_release("move_forward")
	assert_bool(absf(glide_cap - 1.876875) < 0.3).override_failure_message(
		"Featherfall holding Up should cap at maxFallSpeed/10 = 1.877 m/s, got %.3f" % glide_cap).is_true()
	player.RemoveBuff("Featherfall")

	# Frozen/Stoned are vanilla CCed states; Chilled is 0.75; Brand guard shield is 1/3.
	player.ApplyBuff("Chilled", 30.0)
	await get_tree().process_frame
	assert_bool(absf(float(player.EffectiveSpeed) - 2.25) < 0.01).is_true()
	player.ApplyBuff("Frozen", 1.0)
	await get_tree().process_frame
	assert_bool(absf(float(player.EffectiveSpeed)) < 0.001).is_true()
	assert_bool(bool(player.IsIncapacitated)).is_true()
	player.RemoveBuff("Frozen")
	player.RemoveBuff("Chilled")
	await get_tree().process_frame
	assert_bool(not bool(player.IsIncapacitated)).is_true()
	_release_actions()
	await Helper.dispose_world(self, world)
