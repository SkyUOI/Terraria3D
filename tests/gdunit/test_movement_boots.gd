extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const DT := 1.0 / 60.0
const JUMP_SPEED := 5.01 * 0.03125 * 60.0  # 9.39375 m/s

# Movement boots and Ice Skates vanilla 1.4.6.2 behavior:
# - accRunSpeed 6 (Hermes/Flurry/Sailfish/Spectre/Fairy/Sand/Hellfire/Amphibian) or
#   6.75 (Lightning/Frostspark/Terraspark) with 0.2x acceleration beyond maxRunSpeed.
# - Rocket Boots fuel 7, 10-tick burst delay, 30/15-tick delay2/sound delay, downward
#   acceleration/upward thrust clamp; only after jump release + re-hold in air.
# - Amphibian autoJump + jumpSpeedBoost 1.6 px/tick + extraFall 10.
# - IceSkates/Ice slippery acceleration/slowdown and 1.25x max speed; SandBoots 1.75x on sand.

const BOOT_CASES := [
	{"id": "HermesBoots", "acc": 6.0, "rocket": 0, "ice": false, "desert": false, "visual": 0, "auto": false, "jump": 0.0, "fall": 0, "speed": 1.0},
	{"id": "RocketBoots", "acc": 3.0, "rocket": 1, "ice": false, "desert": false, "visual": 0, "auto": false, "jump": 0.0, "fall": 0, "speed": 1.0},
	{"id": "SpectreBoots", "acc": 6.0, "rocket": 2, "ice": false, "desert": false, "visual": 0, "auto": false, "jump": 0.0, "fall": 0, "speed": 1.0},
	{"id": "LightningBoots", "acc": 6.75, "rocket": 2, "ice": false, "desert": false, "visual": 0, "auto": false, "jump": 0.0, "fall": 0, "speed": 1.08},
	{"id": "FrostsparkBoots", "acc": 6.75, "rocket": 3, "ice": true, "desert": false, "visual": 0, "auto": false, "jump": 0.0, "fall": 0, "speed": 1.08},
	{"id": "TerrasparkBoots", "acc": 6.75, "rocket": 4, "ice": true, "desert": false, "visual": 0, "auto": false, "jump": 0.0, "fall": 0, "speed": 1.08},
	{"id": "FlurryBoots", "acc": 6.0, "rocket": 0, "ice": false, "desert": false, "visual": 2, "auto": false, "jump": 0.0, "fall": 0, "speed": 1.0},
	{"id": "SailfishBoots", "acc": 6.0, "rocket": 0, "ice": false, "desert": false, "visual": 1, "auto": false, "jump": 0.0, "fall": 0, "speed": 1.0},
	{"id": "AmphibianBoots", "acc": 6.0, "rocket": 0, "ice": false, "desert": false, "visual": 1, "auto": true, "jump": 1.6, "fall": 10, "speed": 1.0},
	{"id": "FairyBoots", "acc": 6.0, "rocket": 2, "ice": false, "desert": false, "visual": 4, "auto": false, "jump": 0.0, "fall": 0, "speed": 1.0},
	{"id": "SandBoots", "acc": 6.0, "rocket": 0, "ice": false, "desert": true, "visual": 3, "auto": false, "jump": 0.0, "fall": 0, "speed": 1.0},
	{"id": "HellfireTreads", "acc": 6.0, "rocket": 5, "ice": false, "desert": false, "visual": 5, "auto": false, "jump": 0.0, "fall": 0, "speed": 1.0},
	{"id": "IceSkates", "acc": 3.0, "rocket": 0, "ice": true, "desert": false, "visual": 0, "auto": false, "jump": 0.0, "fall": 0, "speed": 1.0},
	{"id": "ArcticDivingGear", "acc": 3.0, "rocket": 0, "ice": true, "desert": false, "visual": 0, "auto": false, "jump": 0.0, "fall": 0, "speed": 1.0},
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
	if disable_physics:
		player.set_physics_process(false)
		player.set_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	player.Health = 100000
	player.HealthMax = 100000
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.ResetBootsStateForTest()
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _equip_boots(player: CharacterBody3D, item_id: String) -> void:
	player.ClearEquippedGear()
	player.ClearAllBuffsForTest()
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_bool(player.EquipAccessory(item_id)).override_failure_message(
		"EquipAccessory failed for " + item_id).is_true()
	player.ClearMainInventory()

func _step_speed(player: CharacterBody3D, block_id: String, ticks: int) -> Vector3:
	var velocity := Vector3.ZERO
	for _i in range(ticks):
		velocity = player.ApplyHorizontalMovementOnBlockForTest(
			velocity, Vector3.RIGHT, DT, block_id)
	return velocity

func _close(actual: float, expected: float, message: String, epsilon: float = 0.02) -> void:
	assert_bool(absf(actual - expected) <= epsilon).override_failure_message(
		"%s: expected %.4f, got %.4f" % [message, expected, actual]).is_true()

func test_boot_loadout_flags_and_item_stats() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	for case in BOOT_CASES:
		var item_id := str(case["id"])
		_equip_boots(player, item_id)
		assert_float(float(player.BootAccRunSpeedPx)).override_failure_message(
			item_id + " base accRunSpeed").is_equal_approx(float(case["acc"]), 0.001)
		assert_int(int(player.RocketBootsType)).override_failure_message(
			item_id + " rocketBoots type").is_equal(int(case["rocket"]))
		assert_bool(bool(player.IceSkateActive)).override_failure_message(
			item_id + " iceSkate").is_equal(bool(case["ice"]))
		assert_bool(bool(player.DesertBootsActive)).override_failure_message(
			item_id + " desertBoots").is_equal(bool(case["desert"]))
		assert_int(int(player.BootRunVisualKind)).override_failure_message(
			item_id + " run visual").is_equal(int(case["visual"]))
		assert_bool(bool(player.BootAutoJumpActive)).override_failure_message(
			item_id + " autoJump").is_equal(bool(case["auto"]))
		assert_float(float(player.BootJumpSpeedBoostPx)).override_failure_message(
			item_id + " jumpSpeedBoost").is_equal_approx(float(case["jump"]), 0.001)
		assert_int(int(player.BootExtraFallBlocks)).override_failure_message(
			item_id + " extraFall").is_equal(int(case["fall"]))
		assert_float(float(player.EffectiveSpeed)).override_failure_message(
			item_id + " EffectiveSpeed").is_equal_approx(3.0 * float(case["speed"]), 0.001)
		assert_float(float(player.AccRunSpeedPixelsPerTick)).is_equal_approx(float(case["acc"]), 0.001)

	# No boots: default max/acc run speed 3 px/tick and no special flags.
	player.ClearEquippedGear()
	assert_float(float(player.BootAccRunSpeedPx)).is_equal_approx(3.0, 0.001)
	assert_float(float(player.AccRunSpeedPixelsPerTick)).is_equal_approx(3.0, 0.001)
	assert_int(int(player.RocketBootsType)).is_equal(0)
	assert_bool(bool(player.BootAutoJumpActive)).is_false()
	assert_float(float(player.EffectiveSpeed)).is_equal_approx(3.0, 0.001)

	await Helper.dispose_world(self, world)

func test_acc_run_speed_and_terrain_modifiers() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var scale := 0.03125 * 60.0 # 1.875 world/s per px/tick

	# Base: clamps at maxRunSpeed 3 px/tick = 5.625 m/s.
	player.ClearEquippedGear()
	_close(_step_speed(player, "Stone", 300).x, 3.0 * scale, "base run top speed")

	# Hermes: full acceleration 0.15 m/s per tick to 3 px/tick, then 0.2x to 6 px/tick.
	_equip_boots(player, "HermesBoots")
	var hermes_mid := _step_speed(player, "Stone", 30).x
	_close(hermes_mid, 30.0 * 0.15, "Hermes full runAcceleration 0.08 px/tick^2", 0.05)
	_close(_step_speed(player, "Stone", 400).x, 6.0 * scale, "Hermes accRunSpeed 6")
	# Releasing on ground decays by runSlowdown 0.2 px/tick^2 (0.375 m/s per tick).
	var hermes_top := Vector3.RIGHT * (6.0 * scale)
	var released: Vector3 = player.ApplyHorizontalMovementOnBlockForTest(
		hermes_top, Vector3.ZERO, DT, "Stone")
	_close(released.x, 6.0 * scale - 0.375, "Hermes release decay", 0.001)

	# RocketBoots alone has no accRunSpeed bonus.
	_equip_boots(player, "RocketBoots")
	_close(_step_speed(player, "Stone", 300).x, 3.0 * scale, "RocketBoots base run top speed")

	# Lightning/Frostspark/Terraspark accRunSpeed 6.75 (positive moveSpeed 8% does not scale acc).
	for item_id in ["LightningBoots", "FrostsparkBoots", "TerrasparkBoots"]:
		_equip_boots(player, str(item_id))
		_close(_step_speed(player, "Stone", 500).x, 6.75 * scale,
			str(item_id) + " accRunSpeed 6.75")
		_close(float(player.EffectiveSpeed), 3.24, str(item_id) + " +8% moveSpeed")

	# SandBoots (Dunerider): 1.75x max/acc on sand; 6 px/tick tops 6*1.75.
	_equip_boots(player, "SandBoots")
	_close(_step_speed(player, "Stone", 500).x, 6.0 * scale, "SandBoots on stone")
	_close(_step_speed(player, "Sand", 900).x, 6.0 * 1.75 * scale, "SandBoots on sand")
	# Without SandBoots sand has no modifier.
	player.ClearEquippedGear()
	_close(_step_speed(player, "Sand", 300).x, 3.0 * scale, "no boots on sand")

	# Ice without IceSkates: 0.7x acceleration, 0.1x release slowdown (slippery), same top speed.
	player.ClearEquippedGear()
	_close(_step_speed(player, "Ice", 300).x, 3.0 * scale, "no skates on ice top speed")
	var ice_velocity := Vector3.RIGHT * (3.0 * scale)
	var ice_released: Vector3 = player.ApplyHorizontalMovementOnBlockForTest(
		ice_velocity, Vector3.ZERO, DT, "Ice")
	_close(ice_released.x, 3.0 * scale - 0.375 * 0.1, "slippery ice release decay", 0.001)
	assert_bool(ice_released.x > 3.0 * scale - 0.05).is_true()

	# IceSkates on ice: 0.7*3.5 acceleration, 1.25x maxRunSpeed (3*1.25=3.75 px/tick),
	# normal slowdown; release decays by normal 0.375 m/s.
	_equip_boots(player, "IceSkates")
	_close(_step_speed(player, "Ice", 300).x, 3.0 * 1.25 * scale, "IceSkates on ice top speed")
	var skate_velocity := Vector3.RIGHT * (3.0 * 1.25 * scale)
	var skate_released: Vector3 = player.ApplyHorizontalMovementOnBlockForTest(
		skate_velocity, Vector3.ZERO, DT, "Ice")
	_close(skate_released.x, 3.0 * 1.25 * scale - 0.375, "IceSkates normal release decay", 0.001)

	# FrozenSlimeBlock (slippy2): no slowdown forced to 0; IceSkates adds 1.25x max.
	player.ClearEquippedGear()
	var slime_velocity := Vector3.RIGHT * (3.0 * scale)
	var slime_released: Vector3 = player.ApplyHorizontalMovementOnBlockForTest(
		slime_velocity, Vector3.ZERO, DT, "FrozenSlimeBlock")
	_close(slime_released.x, 3.0 * scale, "FrozenSlimeBlock zero slowdown", 0.0001)
	_equip_boots(player, "IceSkates")
	_close(_step_speed(player, "FrozenSlimeBlock", 300).x, 3.0 * 1.25 * scale,
		"IceSkates on FrozenSlimeBlock top speed")

	# Frostspark/Terraspark iceSkate + 6.75 accRunSpeed; ice factor only boosts maxRunSpeed.
	_equip_boots(player, "FrostsparkBoots")
	_close(_step_speed(player, "Ice", 600).x, 6.75 * scale, "Frostspark on ice accRunSpeed")
	_equip_boots(player, "TerrasparkBoots")
	_close(_step_speed(player, "Ice", 600).x, 6.75 * scale, "Terraspark on ice accRunSpeed")

	await Helper.dispose_world(self, world)

func test_rocket_boots_fuel_burst_thrust_and_types() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# RocketBoots type 1: ground resets fuel 7 and sets rocketRelease while jump is not held.
	_equip_boots(player, "RocketBoots")
	player.ResetBootsStateForTest()
	var v: Vector3 = player.ApplyRocketBootsFlightForTest(Vector3.ZERO, false, false, JUMP_SPEED)
	assert_int(int(player.RocketTimeTicks)).is_equal(7)
	assert_bool(bool(player.RocketReleaseForTest)).is_true()
	assert_bool(absf(v.y) < 0.0001).is_true()

	# Jump start resets canRocket/rocketRelease, so holding the initial jump never fires.
	v = player.ApplyRocketBootsFlightForTest(Vector3(0, JUMP_SPEED, 0), true, true, JUMP_SPEED)
	assert_bool(bool(player.CanRocketForTest)).is_false()
	assert_bool(bool(player.RocketReleaseForTest)).is_false()
	assert_int(int(player.RocketDelayTicks)).is_equal(0)
	_close(v.y, JUMP_SPEED, "jump start velocity unchanged", 0.0001)

	# After gravity lowers upward speed canRocket becomes true, but still no trigger until release.
	v = player.ApplyRocketBootsFlightForTest(Vector3(0, JUMP_SPEED - 0.75, 0), true, false, JUMP_SPEED)
	assert_bool(bool(player.CanRocketForTest)).is_true()
	assert_int(int(player.RocketDelayTicks)).is_equal(0)
	_close(v.y, JUMP_SPEED - 0.75, "holding initial jump does not rocket", 0.0001)

	# Release jump sets rocketRelease (still no thrust while not held).
	v = player.ApplyRocketBootsFlightForTest(Vector3(0, 7.0, 0), false, false, JUMP_SPEED)
	assert_bool(bool(player.RocketReleaseForTest)).is_true()
	assert_int(int(player.RocketDelayTicks)).is_equal(0)
	_close(v.y, 7.0, "released jump no thrust", 0.0001)

	# Re-hold jump in air: consumes 1 fuel, starts 10-tick burst, thrusts +0.1875 m/s/tick here.
	# vyUp=7.0/1.875=3.7333px/t; +0.1 base = 3.83333 (above 0.5*jumpSpeed 2.505, so no +0.1).
	v = player.ApplyRocketBootsFlightForTest(Vector3(0, 7.0, 0), true, false, JUMP_SPEED)
	assert_int(int(player.RocketTimeTicks)).override_failure_message(
		"Rocket burst should consume 1 of 7 fuel").is_equal(6)
	assert_int(int(player.RocketDelayTicks)).is_equal(9)
	assert_int(int(player.RocketDelay2Ticks)).is_equal(29)
	assert_int(int(player.RocketSoundDelayTicks)).is_equal(29)
	_close(v.y, 7.1875, "Rocket type 1 thrust +0.1875 m/s", 0.0002)

	# 9 more held ticks thrust through delay 9..1 -> 0 without consuming more fuel.
	for _i in range(9):
		v = player.ApplyRocketBootsFlightForTest(v, true, false, JUMP_SPEED)
	assert_int(int(player.RocketTimeTicks)).is_equal(6)
	assert_int(int(player.RocketDelayTicks)).is_equal(0)
	# Next held tick triggers another burst: fuel 5, delay 10 -> 9 after same-tick thrust.
	v = player.ApplyRocketBootsFlightForTest(v, true, false, JUMP_SPEED)
	assert_int(int(player.RocketTimeTicks)).is_equal(5)
	assert_int(int(player.RocketDelayTicks)).is_equal(9)

	# Zero fuel: no new burst, canRocket becomes false.
	player.SetRocketBootsStateForTest(0, 0, true, true)
	v = player.ApplyRocketBootsFlightForTest(Vector3(0, 7.0, 0), true, false, JUMP_SPEED)
	assert_bool(bool(player.CanRocketForTest)).is_false()
	assert_int(int(player.RocketDelayTicks)).is_equal(0)
	_close(v.y, 7.0, "empty rocket fuel no thrust", 0.0001)

	# Falling thrust includes extra +0.5 px/tick; upward clamp at 1.5*jumpSpeed.
	player.SetRocketBootsStateForTest(7, 0, true, true)
	v = player.ApplyRocketBootsFlightForTest(Vector3(0, -1.0, 0), true, false, JUMP_SPEED)
	# vyUp=-1/1.875=-0.5333 from falling: +0.1 base, +0.5 falling = +0.0667px/t -> 0.125 m/s.
	_close(v.y, 0.125, "falling rocket thrust 0.7 px/tick", 0.001)
	player.SetRocketBootsStateForTest(7, 0, true, true)
	v = player.ApplyRocketBootsFlightForTest(Vector3(0, 20.0, 0), true, false, JUMP_SPEED)
	_close(v.y, JUMP_SPEED * 1.5, "rocket upward speed clamp 1.5*jumpSpeed", 0.001)

	# Spectre/Lightning/Fairy type 2 use shorter delay2/sound 15; Frostspark 3, Terraspark 4.
	for case in [["SpectreBoots", 2], ["LightningBoots", 2], ["FairyBoots", 2],
			["FrostsparkBoots", 3], ["TerrasparkBoots", 4]]:
		_equip_boots(player, str(case[0]))
		player.ResetBootsStateForTest()
		player.ApplyRocketBootsFlightForTest(Vector3.ZERO, false, false, JUMP_SPEED) # ground refill/release
		player.ApplyRocketBootsFlightForTest(Vector3(0, JUMP_SPEED, 0), true, true, JUMP_SPEED)
		player.ApplyRocketBootsFlightForTest(Vector3(0, 7.0, 0), false, false, JUMP_SPEED)
		var rv: Vector3 = player.ApplyRocketBootsFlightForTest(Vector3(0, 7.0, 0), true, false, JUMP_SPEED)
		assert_int(int(player.RocketBootsType)).is_equal(int(case[1]))
		assert_int(int(player.RocketDelay2Ticks)).is_equal(14)
		assert_int(int(player.RocketSoundDelayTicks)).is_equal(14)
		assert_bool(rv.y > 7.0).is_true()

	# HellfireTreads type 5 uses the long 30-tick delay/sound like RocketBoots type 1.
	_equip_boots(player, "HellfireTreads")
	player.ResetBootsStateForTest()
	player.ApplyRocketBootsFlightForTest(Vector3.ZERO, false, false, JUMP_SPEED)
	player.ApplyRocketBootsFlightForTest(Vector3(0, JUMP_SPEED, 0), true, true, JUMP_SPEED)
	player.ApplyRocketBootsFlightForTest(Vector3(0, 7.0, 0), false, false, JUMP_SPEED)
	player.ApplyRocketBootsFlightForTest(Vector3(0, 7.0, 0), true, false, JUMP_SPEED)
	assert_int(int(player.RocketBootsType)).is_equal(5)
	# Vanilla rocketDelay2 30 only for RocketBoots (1); HellfireTreads type 5 uses 15.
	assert_int(int(player.RocketDelay2Ticks)).is_equal(14)
	# Vanilla sound delay/Item_13 includes vanityRocketBoots 1 and 5.
	assert_int(int(player.RocketSoundDelayTicks)).is_equal(29)

	await Helper.dispose_world(self, world)

func _arena_spawn() -> Array:
	var holder: Array = await _spawn_world(false)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	# Flat stone floor + tall clear shaft around spawn.
	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var base := Vector3i(terrain.to_local(player.global_position).floor())
	var feet_cell_y := int(floor(terrain.to_local(player.global_position).y - float(player.FeetOffsetY) / 0.5))
	var floor_y := feet_cell_y - 1
	for x in range(base.x - 3, base.x + 18):
		for z in range(base.z - 2, base.z + 3):
			for y in range(feet_cell_y, feet_cell_y + 36):
				tool.set_voxel(Vector3i(x, y, z), 0)
			tool.set_voxel(Vector3i(x, floor_y, z), int(world.GetBlockModel("Stone")))
	var stand_local := Vector3(base.x + 0.5, feet_cell_y + float(player.FeetOffsetY) / 0.5 + 0.05, base.z + 0.5)
	player.global_position = terrain.to_global(stand_local)
	player.velocity = Vector3.ZERO
	for _i in range(30):
		await get_tree().physics_frame
		if player.is_on_floor() and absf(float(player.velocity.y)) < 0.05:
			break
	assert_bool(player.is_on_floor()).is_true()
	return [world, player]

func test_amphibian_auto_jump_jump_boost_and_floor_probe() -> void:
	var holder: Array = await _arena_spawn()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	for action in ["jump", "move_left", "move_right"]:
		Input.action_release(action)
	player.ClearEquippedGear()
	assert_str(str(player.StandingFloorBlockForBootsForTest)).is_equal("Stone")

	# Baseline held jump peak ~3.0647m and holding jump through landing does not rebound.
	var ground_y := float(player.global_position.y)
	Input.action_press("jump")
	var base_peak := ground_y
	for _i in range(48):
		await get_tree().physics_frame
		base_peak = maxf(base_peak, float(player.global_position.y))
	Input.action_release("jump")
	var base_rise := base_peak - ground_y
	for _i in range(90):
		await get_tree().physics_frame
		if player.is_on_floor():
			break
	player.velocity = Vector3.ZERO
	player.global_position.y = ground_y
	for _i in range(5):
		await get_tree().physics_frame

	# AmphibianBoots: jumpSpeedBoost +1.6 px/tick -> peak ~4.61m; autoJump rebinds while held.
	_equip_boots(player, "AmphibianBoots")
	assert_bool(bool(player.BootAutoJumpActive)).is_true()
	assert_float(float(player.BootJumpSpeedBoostPx)).is_equal_approx(1.6, 0.001)
	assert_int(int(player.BootExtraFallBlocks)).is_equal(10)
	assert_int(int(player.RocketBootsType)).is_equal(0)
	ground_y = float(player.global_position.y)
	Input.action_press("jump")
	var amphi_peak := ground_y
	var takeoffs := 0
	var prev_vy := 0.0
	for _i in range(170):
		await get_tree().physics_frame
		var vy := float(player.velocity.y)
		if vy > 8.0 and prev_vy < 2.0:
			takeoffs += 1
			amphi_peak = maxf(amphi_peak, float(player.global_position.y))
		amphi_peak = maxf(amphi_peak, float(player.global_position.y))
		prev_vy = vy
	Input.action_release("jump")
	var amphi_rise := amphi_peak - ground_y
	assert_bool(amphi_rise > base_rise + 1.0).override_failure_message(
		"Amphibian jump boost should raise peak from %.3f to > %.3f, got %.3f" % [
			base_rise, base_rise + 1.0, amphi_rise]).is_true()
	assert_int(takeoffs).override_failure_message(
		"Holding jump with Amphibian autoJump must rebound while held (takeoffs=%d)" % takeoffs).is_greater_equal(2)
	Input.action_release("jump")
	for _i in range(90):
		await get_tree().physics_frame
		if player.is_on_floor():
			break
	player.ClearEquippedGear()
	await Helper.dispose_world(self, world)

func test_rocket_boots_actual_physics_integration() -> void:
	var holder: Array = await _arena_spawn()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	for action in ["jump", "move_left", "move_right"]:
		Input.action_release(action)
	player.ClearEquippedGear()
	await get_tree().physics_frame
	await get_tree().physics_frame

	# Baseline full held jump: peak ~3.066m and total air time in frames.
	var ground_y := float(player.global_position.y)
	Input.action_press("jump")
	var base_peak := ground_y
	var base_air_frames := 0
	for i in range(90):
		await get_tree().physics_frame
		base_peak = maxf(base_peak, float(player.global_position.y))
		if i > 5 and player.is_on_floor():
			break
		base_air_frames = i + 1
	Input.action_release("jump")
	var base_rise := base_peak - ground_y
	for _i in range(5):
		await get_tree().physics_frame
	player.velocity = Vector3.ZERO
	player.global_position.y = ground_y
	for _i in range(3):
		await get_tree().physics_frame

	# RocketBoots: jump, release, then hold jump near apex; sustained bursts keep us airborne.
	_equip_boots(player, "RocketBoots")
	player.ResetBootsStateForTest()
	for _i in range(2):
		await get_tree().physics_frame
	assert_int(int(player.RocketTimeTicks)).override_failure_message(
		"Rocket fuel should refill to 7 while grounded").is_equal(7)
	ground_y = float(player.global_position.y)
	var rocket_peak := ground_y
	Input.action_press("jump")
	for _i in range(15):
		await get_tree().physics_frame
		rocket_peak = maxf(rocket_peak, float(player.global_position.y))
	Input.action_release("jump")
	await get_tree().physics_frame
	rocket_peak = maxf(rocket_peak, float(player.global_position.y))
	# Wait until near apex/falling so rocket thrust accelerates upward (0.6 > 0.4 gravity).
	for _i in range(30):
		await get_tree().physics_frame
		rocket_peak = maxf(rocket_peak, float(player.global_position.y))
		if float(player.velocity.y) <= 0.2:
			break
	Input.action_press("jump")
	var fuel_used := false
	var rocket_air_frames := 0
	for i in range(160):
		await get_tree().physics_frame
		rocket_peak = maxf(rocket_peak, float(player.global_position.y))
		if int(player.RocketTimeTicks) < 7:
			fuel_used = true
		if i > 5 and player.is_on_floor():
			break
		rocket_air_frames = i + 1
	Input.action_release("jump")
	assert_bool(fuel_used).override_failure_message(
		"RocketBoots must consume fuel after jump release + midair re-hold").is_true()
	assert_bool(rocket_air_frames > base_air_frames + 25).override_failure_message(
		"RocketBoots flight should extend air time above baseline %d frames, got %d" % [
			base_air_frames, rocket_air_frames]).is_true()
	assert_bool(rocket_peak > ground_y + 2.0).override_failure_message(
		"RocketBoots flight should still reach a meaningful height, got %.3f" % (rocket_peak - ground_y)).is_true()
	player.ClearEquippedGear()
	await Helper.dispose_world(self, world)
