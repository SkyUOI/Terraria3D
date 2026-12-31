extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const ACTIONS := ["jump", "move_left", "move_right", "move_forward", "move_back"]
const PX_TO_WORLD := 0.03125 * 60.0 # 1.875 world/s per px/tick

# Vanilla 1.4.6.2 Tabi (977), Black Belt (963) and Master Ninja Gear (984):
# - Tabi/MasterNinjaGear dashType 1: double-tap left/right within 15 ticks starts 16.9 px/tick
#   dash (half speed if wall ahead), decays 0.992 above 12 px/tick, 0.96 above max run,
#   20-tick cooldown afterward.
# - BlackBelt/MasterNinjaGear: 1/10 dodge prevents damage and sets 80-tick immunity
#   (120 with longInvince). MasterNinjaGear also has spikedBoots=2 (previous batch).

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
	player.Health = 1000
	player.HealthMax = 1000
	player.Godmode = false
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.ResetNinjaGearStateForTest()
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

func _build_wall_arena(world: Node, player: CharacterBody3D) -> void:
	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var local: Vector3 = terrain.to_local(player.global_position)
	var base := Vector3i(local.floor())
	var half_height_cells := float(player.FeetOffsetY) / 0.5
	var feet_cell_y := int(floor(local.y - half_height_cells))
	var floor_y := feet_cell_y - 1
	var wall_x := base.x + 2
	for x in range(base.x - 4, base.x + 9):
		for z in range(base.z - 3, base.z + 4):
			for y in range(feet_cell_y, feet_cell_y + 24):
				tool.set_voxel(Vector3i(x, y, z), 0)
			tool.set_voxel(Vector3i(x, floor_y, z), int(world.GetBlockModel("Stone")))
	for z in range(base.z - 2, base.z + 3):
		for y in range(feet_cell_y, feet_cell_y + 20):
			tool.set_voxel(Vector3i(wall_x, y, z), int(world.GetBlockModel("Stone")))
	tool = null
	player.global_position = terrain.to_global(Vector3(
		wall_x - 0.9 - 0.05, floor_y + 1 + half_height_cells + 0.01, base.z + 0.5))
	player.velocity = Vector3.ZERO
	player.ResetNinjaGearStateForTest()

func test_ninja_gear_flags_and_black_belt_dodge() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	_equip(player, ["Tabi"])
	assert_int(int(player.NinjaDashType)).is_equal(1)
	assert_bool(bool(player.HasBlackBeltDodge)).is_false()
	assert_int(int(player.SpikedBootsCount)).is_equal(0)

	_equip(player, ["BlackBelt"])
	assert_int(int(player.NinjaDashType)).is_equal(0)
	assert_bool(bool(player.HasBlackBeltDodge)).is_true()
	assert_int(int(player.SpikedBootsCount)).is_equal(0)

	_equip(player, ["MasterNinjaGear"])
	assert_int(int(player.NinjaDashType)).is_equal(1)
	assert_bool(bool(player.HasBlackBeltDodge)).is_true()
	assert_int(int(player.SpikedBootsCount)).is_equal(2)

	# Black Belt 1/10 dodge: success prevents damage and grants 80 ticks immunity.
	_equip(player, ["BlackBelt"])
	player.ResetNinjaGearStateForTest()
	player.ResetDamageInvincibilityForTest()
	player.Health = 1000
	player.BlackBeltDodgeRollOverrideForTest = 0
	player.TakeDamage(50, Vector3.ZERO, 0.0, 0)
	assert_int(int(player.Health)).override_failure_message(
		"BlackBelt dodge must prevent all damage").is_equal(1000)
	assert_int(int(player.BlackBeltDodgesForTest)).is_equal(1)
	assert_float(float(player.BlackBeltLastDodgeImmunitySeconds)).is_equal_approx(80.0 / 60.0, 0.001)
	assert_float(float(player.InvincibilityTimeRemaining)).is_between(1.2, 1.34)

	# Failed roll takes damage normally and does not increment dodge count.
	player.ResetDamageInvincibilityForTest()
	player.Health = 1000
	player.BlackBeltDodgeRollOverrideForTest = 1
	player.TakeDamage(50, Vector3.ZERO, 0.0, 0)
	assert_int(int(player.Health)).is_less(1000)
	assert_int(int(player.BlackBeltDodgesForTest)).is_equal(1)

	# longInvince (Cross Necklace) raises NinjaDodge immunity from 80 to 120 ticks.
	_equip(player, ["BlackBelt", "CrossNecklace"])
	player.ResetNinjaGearStateForTest()
	player.ResetDamageInvincibilityForTest()
	player.Health = 1000
	player.BlackBeltDodgeRollOverrideForTest = 0
	player.TakeDamage(50, Vector3.ZERO, 0.0, 0)
	assert_int(int(player.Health)).is_equal(1000)
	assert_float(float(player.BlackBeltLastDodgeImmunitySeconds)).is_equal_approx(2.0, 0.001)

	# Master Ninja Gear includes the same BlackBelt dodge.
	_equip(player, ["MasterNinjaGear"])
	player.ResetNinjaGearStateForTest()
	player.ResetDamageInvincibilityForTest()
	player.Health = 1000
	player.BlackBeltDodgeRollOverrideForTest = 0
	player.TakeDamage(50, Vector3.ZERO, 0.0, 0)
	assert_int(int(player.Health)).is_equal(1000)
	assert_int(int(player.BlackBeltDodgesForTest)).is_equal(1)

	# Without BlackBelt/MasterNinjaGear even roll 0 does not dodge.
	_equip(player, ["Tabi"])
	player.ResetNinjaGearStateForTest()
	player.ResetDamageInvincibilityForTest()
	player.Health = 1000
	player.BlackBeltDodgeRollOverrideForTest = 0
	player.TakeDamage(50, Vector3.ZERO, 0.0, 0)
	assert_int(int(player.Health)).is_less(1000)
	assert_int(int(player.BlackBeltDodgesForTest)).is_equal(0)

	await Helper.dispose_world(self, world)

func _arena_spawn() -> Array:
	var holder: Array = await _spawn_world(false)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	_release_actions()
	_build_wall_arena(world, player)
	for _i in range(30):
		await get_tree().physics_frame
		if player.is_on_floor() and absf(float(player.velocity.y)) < 0.05:
			break
	assert_bool(player.is_on_floor()).is_true()
	return [world, player]

func test_tabi_dash_timings_decay_cooldown_and_wall_half_speed() -> void:
	var holder: Array = await _arena_spawn()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	_equip(player, ["Tabi"])
	player.ResetNinjaGearStateForTest()

	# Double tap right (toward +X wall): first tap arms, second starts dash at half 16.9 speed.
	var v: Vector3 = Vector3.ZERO
	v = player.StepNinjaDashForTest(v, false, true, false)
	assert_bool(bool(player.NinjaDashing)).is_false()
	v = player.StepNinjaDashForTest(v, false, true, false)
	assert_bool(bool(player.NinjaDashing)).override_failure_message(
		"Double tap within 15 ticks should start Tabi dash").is_true()
	_close(v.x, 16.9 * 0.5 * PX_TO_WORLD, "Tabi dash wall-ahead half speed", 0.02)
	assert_int(int(player.DashDelayTicksForTest)).is_equal(-1)

	# Reset and double-tap left (away from +X wall): full 16.9 px/tick dash.
	player.ResetNinjaGearStateForTest()
	v = Vector3.ZERO
	v = player.StepNinjaDashForTest(v, true, false, false)
	assert_bool(bool(player.NinjaDashing)).is_false()
	v = player.StepNinjaDashForTest(v, true, false, false)
	_close(v.x, -16.9 * PX_TO_WORLD, "Tabi full dash speed 16.9 px/tick", 0.02)
	# First decay tick above 12 px/tick uses 0.992.
	v = player.StepNinjaDashForTest(v, false, false, false)
	_close(v.x, -16.9 * 0.992 * PX_TO_WORLD, "Tabi dash high-speed 0.992 decay", 0.02)

	# Run until dash ends: decay to max run speed (3 px/tick), then 20-tick cooldown.
	var steps := 0
	while bool(player.NinjaDashing) and steps < 200:
		v = player.StepNinjaDashForTest(v, false, false, false)
		steps += 1
	assert_bool(bool(player.NinjaDashing)).is_false()
	assert_int(int(player.DashDelayTicksForTest)).override_failure_message(
		"Tabi dash ends with 20-tick cooldown").is_equal(20)
	_close(v.x, -3.0 * PX_TO_WORLD, "Tabi dash ends at max run speed", 0.05)
	assert_int(steps).override_failure_message(
		"Tabi dash decay duration should be ~70-90 ticks, got %d" % steps).is_between(50, 110)

	# Cooldown: double-tap is ignored until dashDelay reaches 0.
	v = player.StepNinjaDashForTest(v, false, true, false)
	v = player.StepNinjaDashForTest(v, false, true, false)
	assert_bool(bool(player.NinjaDashing)).is_false()
	for _i in range(19):
		v = player.StepNinjaDashForTest(v, false, false, false)
	assert_int(int(player.DashDelayTicksForTest)).is_equal(0)
	v = Vector3.ZERO
	v = player.StepNinjaDashForTest(v, false, true, false)
	v = player.StepNinjaDashForTest(v, false, true, false)
	assert_bool(bool(player.NinjaDashing)).override_failure_message(
		"Double tap should dash again after cooldown").is_true()

	# Master Ninja Gear provides the same dashType 1.
	_equip(player, ["MasterNinjaGear"])
	player.ResetNinjaGearStateForTest()
	v = Vector3.ZERO
	v = player.StepNinjaDashForTest(v, true, false, false)
	v = player.StepNinjaDashForTest(v, true, false, false)
	assert_bool(bool(player.NinjaDashing)).is_true()
	assert_float(float(v.x)).is_less(-15.0)

	await Helper.dispose_world(self, world)

func test_tabi_actual_physics_double_tap_dash() -> void:
	var holder: Array = await _arena_spawn()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	_equip(player, ["Tabi"])
	player.ResetNinjaGearStateForTest()
	await get_tree().physics_frame

	# Double-tap move_left away from the +X wall. Vanilla DoCommonDashHandle triggers
	# on the second release edge, with a signed 15-tick window from the first release.
	Input.action_press("move_left")
	for _i in range(2):
		await get_tree().physics_frame
	Input.action_release("move_left")
	for _i in range(2):
		await get_tree().physics_frame
	assert_bool(bool(player.NinjaDashing)).is_false()
	Input.action_press("move_left")
	for _i in range(2):
		await get_tree().physics_frame
	Input.action_release("move_left")
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_bool(bool(player.NinjaDashing)).override_failure_message(
		"Second release within 15 ticks should start Tabi dash, vx=%.3f dashing=%s" % [
			float(player.velocity.x), str(player.NinjaDashing)]).is_true()
	assert_bool(float(player.velocity.x) < -10.0).override_failure_message(
		"Tabi dash physics velocity.x should be < -10, got %.3f" % float(player.velocity.x)).is_true()
	_release_actions()
	# Let dash finish and verify cooldown/dash state clears.
	for _i in range(180):
		await get_tree().physics_frame
		if not bool(player.NinjaDashing) and int(player.DashDelayTicksForTest) == 0:
			break
	assert_bool(bool(player.NinjaDashing)).is_false()
	_release_actions()
	await Helper.dispose_world(self, world)
