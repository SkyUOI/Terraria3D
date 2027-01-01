class_name TestWingsFlight
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 wings and Soaring Insignia:
# - All 51 wing accessories map to ArmorIDs.Wing slots 1..51 with exact
#   WingStatsInitializer FlyTime / AccRunSpeedOverride / AccRunAccelerationMult /
#   down-hover stats.
# - WingMovement special parameter branches (Jetpack 4, Fishron 26, 44/45 hover boost,
#   29/32, 30/31, hover-down wings) and WingAirLogicTweaks horizontal speed/accel.
# - hasWings negates normal fall damage; rocket boot fuel converts to wing time (x6).
# - EmpressFlightBooster (Soaring Insignia): +7.5% moveSpeed, +1.8 jumpSpeedBoost,
#   1.75x runAcceleration, infinite wing flight time and rocket fuel refill.

const WING_SLOTS := {
	"DemonWings": 1, "AngelWings": 2, "RedsWings": 3, "Jetpack": 4,
	"ButterflyWings": 5, "FairyWings": 6, "HarpyWings": 7, "BoneWings": 8,
	"FlameWings": 9, "FrozenWings": 10, "GhostWings": 11, "SteampunkWings": 12,
	"LeafWings": 13, "BatWings": 14, "BeeWings": 15, "DTownsWings": 16,
	"WillsWings": 17, "CrownosWings": 18, "CenxsWings": 19,
	"TatteredFairyWings": 20, "SpookyWings": 21, "Hoverboard": 22,
	"FestiveWings": 23, "BeetleWings": 24, "FinWings": 25, "FishronWings": 26,
	"MothronWings": 27, "BejeweledValkyrieWing": 28, "WingsSolar": 29,
	"WingsVortex": 30, "WingsNebula": 31, "WingsStardust": 32,
	"Yoraiz0rWings": 33, "JimsWings": 34, "SkiphsWings": 35, "LokisWings": 36,
	"BetsyWings": 37, "ArkhalisWings": 38, "LeinforsWings": 39,
	"GhostarsWings": 40, "SafemanWings": 41, "FoodBarbarianWings": 42,
	"GroxTheGreatWings": 43, "RainbowWings": 44, "LongRainbowTrailWings": 45,
	"CreativeWings": 46, "ChickenBonesWings": 47, "ChippysWings": 48,
	"HeroicisWings": 49, "KazzymodusWings": 50, "LunasWings": 51,
}

const STAT_CASES := [
	{"id": "CreativeWings", "slot": 46, "fly": 25, "speed": 3.0, "accel": 1.0, "down": false, "down_speed": -1.0, "down_accel": 1.0, "water": false},
	{"id": "DemonWings", "slot": 1, "fly": 100, "speed": 6.25, "accel": 1.0, "down": false, "down_speed": -1.0, "down_accel": 1.0, "water": false},
	{"id": "AngelWings", "slot": 2, "fly": 100, "speed": 6.25, "accel": 1.0, "down": false, "down_speed": -1.0, "down_accel": 1.0, "water": false},
	{"id": "FinWings", "slot": 25, "fly": 130, "speed": 6.75, "accel": 1.0, "down": false, "down_speed": -1.0, "down_accel": 1.0, "water": false},
	{"id": "HarpyWings", "slot": 7, "fly": 130, "speed": 6.75, "accel": 1.0, "down": false, "down_speed": -1.0, "down_accel": 1.0, "water": false},
	{"id": "Jetpack", "slot": 4, "fly": 150, "speed": 6.5, "accel": 1.0, "down": false, "down_speed": -1.0, "down_accel": 1.0, "water": false},
	{"id": "BeeWings", "slot": 15, "fly": 160, "speed": 7.5, "accel": 1.0, "down": false, "down_speed": -1.0, "down_accel": 1.0, "water": false},
	{"id": "GhostWings", "slot": 11, "fly": 170, "speed": 7.5, "accel": 1.0, "down": false, "down_speed": -1.0, "down_accel": 1.0, "water": false},
	{"id": "Hoverboard", "slot": 22, "fly": 170, "speed": 6.5, "accel": 1.0, "down": true, "down_speed": 10.0, "down_accel": 10.0, "water": false},
	{"id": "SpookyWings", "slot": 21, "fly": 180, "speed": 7.5, "accel": 1.0, "down": false, "down_speed": -1.0, "down_accel": 1.0, "water": false},
	{"id": "FishronWings", "slot": 26, "fly": 180, "speed": 8.0, "accel": 2.0, "down": false, "down_speed": -1.0, "down_accel": 1.0, "water": true},
	{"id": "LongRainbowTrailWings", "slot": 45, "fly": 180, "speed": 8.0, "accel": 4.5, "down": true, "down_speed": 16.0, "down_accel": 16.0, "water": false},
	{"id": "BetsyWings", "slot": 37, "fly": 150, "speed": 7.0, "accel": 2.5, "down": true, "down_speed": 12.0, "down_accel": 12.0, "water": false},
	{"id": "RainbowWings", "slot": 44, "fly": 150, "speed": 8.0, "accel": 2.0, "down": false, "down_speed": -1.0, "down_accel": 1.0, "water": false},
	{"id": "WingsSolar", "slot": 29, "fly": 180, "speed": 9.0, "accel": 2.5, "down": false, "down_speed": -1.0, "down_accel": 1.0, "water": false},
	{"id": "WingsStardust", "slot": 32, "fly": 180, "speed": 9.0, "accel": 2.5, "down": false, "down_speed": -1.0, "down_accel": 1.0, "water": false},
	{"id": "WingsVortex", "slot": 30, "fly": 180, "speed": 6.5, "accel": 1.5, "down": true, "down_speed": 12.0, "down_accel": 12.0, "water": false},
	{"id": "WingsNebula", "slot": 31, "fly": 180, "speed": 6.5, "accel": 1.5, "down": true, "down_speed": 12.0, "down_accel": 12.0, "water": false},
	{"id": "DTownsWings", "slot": 16, "fly": 150, "speed": 7.0, "accel": 1.0, "down": false, "down_speed": -1.0, "down_accel": 1.0, "water": false},
	{"id": "ChippysWings", "slot": 48, "fly": 150, "speed": 7.0, "accel": 1.0, "down": false, "down_speed": -1.0, "down_accel": 1.0, "water": false},
	{"id": "HeroicisWings", "slot": 49, "fly": 150, "speed": 7.0, "accel": 1.0, "down": false, "down_speed": -1.0, "down_accel": 1.0, "water": false},
	{"id": "LunasWings", "slot": 51, "fly": 150, "speed": 7.0, "accel": 1.0, "down": false, "down_speed": -1.0, "down_accel": 1.0, "water": false},
]

const PX_PER_TICK_TO_WORLD_PER_SEC := 1.875
const DEMON_JUMP_SPEED_WORLD := 5.01 * 1.875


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
	player.ResetWingStateForTest()
	player.ResetBootsStateForTest()
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]


func _equip_list(player: CharacterBody3D, item_ids: Array) -> void:
	player.ClearEquippedGear()
	player.ClearMainInventory()
	for item_id in item_ids:
		player.GiveItem(str(item_id), 1)
		assert_bool(player.EquipAccessory(str(item_id))).override_failure_message(
			"EquipAccessory failed for " + str(item_id)).is_true()
		player.ClearMainInventory()


func _close(actual: float, expected: float, message: String, epsilon: float = 0.001) -> void:
	assert_bool(absf(actual - expected) <= epsilon).override_failure_message(
		"%s: expected %.4f, got %.4f" % [message, expected, actual]).is_true()


func test_wing_catalog_slots_stats_and_soaring_insignia_stats() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	assert_int(WING_SLOTS.size()).is_equal(51)
	var seen_slots := {}
	for item_id in WING_SLOTS:
		_equip_list(player, [item_id])
		assert_bool(player.HasWingAccessory).override_failure_message(
			str(item_id) + " should be recognized as a wing").is_true()
		assert_int(int(player.ActiveWingSlot)).override_failure_message(
			str(item_id) + " wing slot").is_equal(int(WING_SLOTS[item_id]))
		assert_bool(player.NoFallDamageActive).override_failure_message(
			str(item_id) + " hasWings negates fall damage").is_true()
		assert_bool(int(player.WingTimeMax) > 0).is_true()
		seen_slots[int(player.ActiveWingSlot)] = true
	assert_int(seen_slots.size()).override_failure_message(
		"All ArmorIDs.Wing slots 1..51 must be covered").is_equal(51)

	for case in STAT_CASES:
		_equip_list(player, [str(case["id"])])
		var item_id := str(case["id"])
		assert_int(int(player.ActiveWingSlot)).override_failure_message(item_id + " slot").is_equal(int(case["slot"]))
		_close(float(player.ActiveWingFlyTime), float(case["fly"]), item_id + " FlyTime")
		_close(float(player.ActiveWingAccRunSpeedOverride), float(case["speed"]), item_id + " AccRunSpeedOverride")
		_close(float(player.ActiveWingAccRunAccelerationMult), float(case["accel"]), item_id + " AccRunAccelerationMult")
		assert_bool(bool(player.ActiveWingHasDownHoverStats)).override_failure_message(
			item_id + " HasDownHoverStats").is_equal(bool(case["down"]))
		_close(float(player.ActiveWingDownHoverSpeedOverride), float(case["down_speed"]), item_id + " DownHoverSpeedOverride")
		_close(float(player.ActiveWingDownHoverAccelerationMult), float(case["down_accel"]), item_id + " DownHoverAccelerationMult")
		assert_bool(bool(player.ActiveWingIgnoreWater)).override_failure_message(
			item_id + " Fishron ignoreWater").is_equal(bool(case["water"]))

	# Soaring Insignia: +7.5% moveSpeed, +1.8 jumpSpeedBoost, no wing/fall protection by itself.
	_equip_list(player, [])
	var base_speed := float(player.EffectiveSpeed)
	_close(float(player.SoaringJumpSpeedBoostPx), 0.0, "no Soaring jump boost")
	_close(float(player.SoaringRunAccelerationMultiplier), 1.0, "no Soaring accel")
	_equip_list(player, ["EmpressFlightBooster"])
	_close(float(player.EffectiveSpeed) / base_speed, 1.075, "Soaring Insignia moveSpeed +7.5%")
	_close(float(player.SoaringJumpSpeedBoostPx), 1.8, "Soaring Insignia jumpSpeedBoost +1.8")
	_close(float(player.EffectiveJumpSpeedBoostPx), 1.8, "Soaring effective jump boost")
	_close(float(player.SoaringRunAccelerationMultiplier), 1.75, "Soaring runAcceleration x1.75")
	assert_bool(player.HasWingAccessory).is_false()
	assert_bool(player.NoFallDamageActive).is_false()

	await Helper.dispose_world(self, world)


func test_wing_movement_soaring_infinite_flight_and_rocket_conversion() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# Ascending wing tick: DemonWings (170? 100 FlyTime default params), 1.875 m/s per px/tick.
	_equip_list(player, ["DemonWings"])
	player.RefreshWingGroundForTest()
	_close(float(player.WingTimeMax), 100.0, "DemonWings FlyTime")
	_close(float(player.WingTimeTicksForTest), 100.0, "ground refills wingTime")
	var risen: Vector3 = player.ApplyWingMovementStepForTest(Vector3(0.0, 2.0, 0.0), true, false, false, false, DEMON_JUMP_SPEED_WORLD)
	# u_px = 2.0/1.875 = 1.0667 -> +0.1 lift -> +0.1 slow-accel = 1.2667 px/tick.
	_close(float(risen.y), 1.2666667 * PX_PER_TICK_TO_WORLD_PER_SEC, "wing ascend velocity")
	_close(float(player.WingTimeTicksForTest), 99.0, "wingTime decrements 1 per wing tick")

	# Falling wing tick slows descent by num2=0.5 px/tick^2.
	player.RefreshWingGroundForTest()
	var slowed: Vector3 = player.ApplyWingMovementStepForTest(Vector3(0.0, -2.0, 0.0), true, false, false, false, DEMON_JUMP_SPEED_WORLD)
	# u_px = -1.0667 -> +0.1 -> -0.9667 (<0) -> +0.5 = -0.4667 px/tick.
	_close(float(slowed.y), -0.4666667 * PX_PER_TICK_TO_WORLD_PER_SEC, "wing slows fall")
	_close(float(player.WingTimeTicksForTest), 99.0, "wingTime fall tick")

	# Jetpack (wingsLogic 4) holding up uses its own hover branch and consumes 2 wingTime.
	_equip_list(player, ["Jetpack"])
	player.RefreshWingGroundForTest()
	_close(float(player.WingTimeTicksForTest), 150.0, "Jetpack FlyTime")
	var hovered: Vector3 = player.ApplyWingMovementStepForTest(Vector3.ZERO, true, true, false, false, DEMON_JUMP_SPEED_WORLD)
	# u_px: 0 -> +0.2 -> +0.2 (below jumpSpeed) = 0.4 px/tick.
	_close(float(hovered.y), 0.4 * PX_PER_TICK_TO_WORLD_PER_SEC, "Jetpack hover up lift")
	_close(float(player.WingTimeTicksForTest), 148.0, "Jetpack hover consumes 2 wingTime")

	# Normal wings exhaust after FlyTime; Soaring Insignia keeps wingTime at max while active.
	_equip_list(player, ["DemonWings", "EmpressFlightBooster"])
	player.RefreshWingGroundForTest()
	for _i in range(300):
		player.ApplyWingMovementStepForTest(Vector3(0.0, 2.0, 0.0), true, false, false, false, DEMON_JUMP_SPEED_WORLD)
	_close(float(player.WingTimeTicksForTest), 100.0, "Soaring Insignia keeps wingTime at max")

	# Rocket boot fuel converts to wingTime at 6 ticks/fuel while wings are active.
	_equip_list(player, ["DemonWings", "RocketBoots"])
	player.SetWingTimeForTest(100.0)
	player.SetRocketBootsStateForTest(7, 0, true, true)
	assert_bool(player.ConvertRocketTimeToWingTimeForTest()).is_true()
	_close(float(player.WingTimeTicksForTest), 142.0, "7 rocket fuel -> +42 wingTime")
	assert_int(int(player.RocketTimeTicks)).is_equal(0)
	assert_bool(player.ConvertRocketTimeToWingTimeForTest()).is_false()

	await Helper.dispose_world(self, world)


func _arena_spawn() -> Array:
	var holder: Array = await _spawn_world(false)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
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


func test_wings_live_flight_and_soaring_hold_jump() -> void:
	var holder: Array = await _arena_spawn()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	for action in ["jump", "move_left", "move_right", "move_forward", "move_back"]:
		Input.action_release(action)

	# No wing: held jump is a normal jump and WingFlightActive stays false.
	_equip_list(player, [])
	await get_tree().physics_frame
	var ground_y := float(player.global_position.y)
	Input.action_press("jump")
	var base_peak := ground_y
	var wing_seen := false
	for _i in range(60):
		await get_tree().physics_frame
		base_peak = maxf(base_peak, float(player.global_position.y))
		wing_seen = wing_seen or bool(player.WingFlightActive)
	Input.action_release("jump")
	assert_bool(wing_seen).override_failure_message("No wing must not activate wing flight").is_false()
	for _i in range(60):
		await get_tree().physics_frame
		if player.is_on_floor():
			break
	player.global_position.y = ground_y
	player.velocity = Vector3.ZERO
	for _i in range(5):
		await get_tree().physics_frame

	# DemonWings: held jump extends flight after the 15 jump ticks and consumes wingTime.
	_equip_list(player, ["DemonWings"])
	await get_tree().physics_frame
	ground_y = float(player.global_position.y)
	Input.action_press("jump")
	var wing_peak := ground_y
	var saw_wing_flight := false
	var min_wing_time := 100.0
	for _i in range(80):
		await get_tree().physics_frame
		wing_peak = maxf(wing_peak, float(player.global_position.y))
		if bool(player.WingFlightActive):
			saw_wing_flight = true
			min_wing_time = minf(min_wing_time, float(player.WingTimeTicksForTest))
	Input.action_release("jump")
	var wing_rise := wing_peak - ground_y
	var base_rise := base_peak - ground_y
	assert_bool(saw_wing_flight).override_failure_message(
		"DemonWings held jump must activate wing flight").is_true()
	assert_bool(wing_rise > base_rise + 1.0).override_failure_message(
		"Wing flight rise %.3f should exceed base jump rise %.3f + 1m" % [wing_rise, base_rise]).is_true()
	assert_bool(min_wing_time < 99.0).override_failure_message(
		"Wing flight must consume wingTime (min %.2f)" % min_wing_time).is_true()
	_equip_list(player, ["DemonWings", "EmpressFlightBooster"])
	player.RefreshWingGroundForTest()
	Input.action_press("jump")
	var soaring_seen := false
	var soaring_min_time := 100.0
	for _i in range(120):
		await get_tree().physics_frame
		if bool(player.WingFlightActive):
			soaring_seen = true
			soaring_min_time = minf(soaring_min_time, float(player.WingTimeTicksForTest))
	Input.action_release("jump")
	assert_bool(soaring_seen).override_failure_message(
		"Soaring Insignia + DemonWings must sustain wing flight").is_true()
	_close(soaring_min_time, 100.0, "Soaring Insignia wingTime never drops while flying")
	await Helper.dispose_world(self, world)


func test_wing_air_horizontal_speed_and_soaring_acceleration() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	# Baseline horizontal acceleration without flight/Soaring.
	_equip_list(player, [])
	var base_tick: Vector3 = player.ApplyHorizontalMovementForTest(Vector3.ZERO, Vector3.RIGHT, 1.0 / 60.0)
	_close(float(base_tick.x), 0.15, "base first-tick horizontal speed 9 m/s^2 / 60")

	# Soaring Insignia: x1.75 runAcceleration; existing moveSpeed +7.5% also flows into
	# project's shared PositiveMoveSpeedBonus acceleration term.
	_equip_list(player, ["EmpressFlightBooster"])
	var soar_tick: Vector3 = player.ApplyHorizontalMovementForTest(Vector3.ZERO, Vector3.RIGHT, 1.0 / 60.0)
	_close(float(soar_tick.x) / float(base_tick.x), 1.75 * 1.075, "Soaring runAcceleration x1.75 (+7.5% moveSpeed)")

	# FishronWings AccRunAccelerationMult = 2: first airborne horizontal tick doubles accel.
	_equip_list(player, ["FishronWings"])
	var fishron_tick: Vector3 = player.ApplyHorizontalMovementForTest(Vector3(0.0, -1.0, 0.0), Vector3.RIGHT, 1.0 / 60.0)
	_close(float(fishron_tick.x), 0.15 * 2.0, "FishronWings acceleration x2")

	# Airborne wing horizontal cap uses AccRunSpeedOverride (DemonWings 6.25 px/tick) instead
	# of base maxRunSpeed 3 px/tick.
	_equip_list(player, ["DemonWings"])
	var v := Vector3(0.0, -1.0, 0.0)
	for _i in range(1200):
		v = player.ApplyHorizontalMovementForTest(v, Vector3.RIGHT, 1.0 / 60.0)
	_close(float(v.x), 6.25 * PX_PER_TICK_TO_WORLD_PER_SEC, "DemonWings airborne horizontal cap", 0.02)

	# Hoverboard down-hover speed override stat is present.
	_equip_list(player, ["Hoverboard"])
	assert_bool(bool(player.ActiveWingHasDownHoverStats)).is_true()
	_close(float(player.ActiveWingDownHoverSpeedOverride), 10.0, "Hoverboard down hover speed")
	_close(float(player.ActiveWingDownHoverAccelerationMult), 10.0, "Hoverboard down hover accel")

	await Helper.dispose_world(self, world)
