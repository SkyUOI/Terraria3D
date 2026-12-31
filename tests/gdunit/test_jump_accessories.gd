extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 jump accessories:
# - ShinyRedBalloon 159 / BalloonPufferfish 3225: jumpBoost -> jumpHeight max 20,
#   jumpSpeed max 6.51 px/tick before jumpSpeedBoost additions.
# - FrogLeg 2423: autoJump, jumpSpeedBoost +1.6 px/tick, extraFall +10.
# - FrogFlipper 3994: same as Frog Leg + accFlipper (Player.HasFlipperSwim).

const ITEM_CASES := [
	{"id": "FrogLeg", "auto": true, "boost": 1.6, "fall": 10, "jump_boost": false, "flipper": false},
	{"id": "FrogFlipper", "auto": true, "boost": 1.6, "fall": 10, "jump_boost": false, "flipper": true},
	{"id": "ShinyRedBalloon", "auto": false, "boost": 0.0, "fall": 0, "jump_boost": true, "flipper": false},
	{"id": "BalloonPufferfish", "auto": false, "boost": 0.0, "fall": 0, "jump_boost": true, "flipper": false},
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
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _equip_list(player: CharacterBody3D, item_ids: Array) -> void:
	player.ClearEquippedGear()
	player.ClearAllBuffsForTest()
	player.ClearMainInventory()
	for item_id in item_ids:
		player.GiveItem(str(item_id), 1)
		assert_bool(player.EquipAccessory(str(item_id))).override_failure_message(
			"EquipAccessory failed for " + str(item_id)).is_true()
		player.ClearMainInventory()

func test_jump_accessory_flags_and_stacking() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]

	for case in ITEM_CASES:
		var item_id := str(case["id"])
		_equip_list(player, [item_id])
		assert_bool(bool(player.BootAutoJumpActive)).override_failure_message(
			item_id + " autoJump").is_equal(bool(case["auto"]))
		assert_float(float(player.BootJumpSpeedBoostPx)).override_failure_message(
			item_id + " jumpSpeedBoost").is_equal_approx(float(case["boost"]), 0.001)
		assert_int(int(player.BootExtraFallBlocks)).override_failure_message(
			item_id + " extraFall").is_equal(int(case["fall"]))
		assert_bool(bool(player.BootJumpBoostActive)).override_failure_message(
			item_id + " jumpBoost").is_equal(bool(case["jump_boost"]))
		assert_bool(bool(player.HasFlipperSwim)).override_failure_message(
			item_id + " accFlipper").is_equal(bool(case["flipper"]))

	# No jump accessories.
	_equip_list(player, [])
	assert_bool(bool(player.BootAutoJumpActive)).is_false()
	assert_float(float(player.BootJumpSpeedBoostPx)).is_equal_approx(0.0, 0.001)
	assert_int(int(player.BootExtraFallBlocks)).is_equal(0)
	assert_bool(bool(player.BootJumpBoostActive)).is_false()
	assert_bool(bool(player.HasFlipperSwim)).is_false()

	# Additive stacking: FrogLeg + FrogFlipper + ShinyRedBalloon.
	_equip_list(player, ["FrogLeg", "FrogFlipper", "ShinyRedBalloon"])
	assert_bool(bool(player.BootAutoJumpActive)).is_true()
	assert_float(float(player.BootJumpSpeedBoostPx)).is_equal_approx(3.2, 0.001)
	assert_int(int(player.BootExtraFallBlocks)).is_equal(20)
	assert_bool(bool(player.BootJumpBoostActive)).is_true()
	assert_bool(bool(player.HasFlipperSwim)).is_true()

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

func _settle_ground(player: CharacterBody3D, ground_y: float) -> void:
	for _i in range(90):
		await get_tree().physics_frame
		if player.is_on_floor():
			break
	player.velocity = Vector3.ZERO
	player.global_position.y = ground_y
	for _i in range(5):
		await get_tree().physics_frame

func _held_jump_peak(player: CharacterBody3D) -> float:
	var ground_y := float(player.global_position.y)
	Input.action_press("jump")
	var peak := ground_y
	for _i in range(60):
		await get_tree().physics_frame
		peak = maxf(peak, float(player.global_position.y))
	Input.action_release("jump")
	var rise := peak - ground_y
	await _settle_ground(player, ground_y)
	return rise

func test_red_balloon_jump_boost_peak() -> void:
	var holder: Array = await _arena_spawn()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	for action in ["jump", "move_left", "move_right"]:
		Input.action_release(action)
	_equip_list(player, [])
	await get_tree().physics_frame
	var base_rise := await _held_jump_peak(player)

	# ShinyRedBalloon: jumpHeight max 20 ticks (vs 15) and jumpSpeed max 6.51 px/tick (vs 5.01).
	_equip_list(player, ["ShinyRedBalloon"])
	assert_bool(bool(player.BootJumpBoostActive)).is_true()
	var balloon_rise := await _held_jump_peak(player)
	assert_bool(balloon_rise > base_rise + 1.5).override_failure_message(
		"ShinyRedBalloon jumpBoost peak should exceed base %.3f by >1.5m, got %.3f" % [
			base_rise, balloon_rise]).is_true()

	# BalloonPufferfish shares vanilla jumpBoost true (no other jump modifiers).
	_equip_list(player, ["BalloonPufferfish"])
	assert_bool(bool(player.BootJumpBoostActive)).is_true()
	var puffer_rise := await _held_jump_peak(player)
	assert_bool(absf(puffer_rise - balloon_rise) < 0.1).override_failure_message(
		"BalloonPufferfish jumpBoost peak %.3f should match ShinyRedBalloon %.3f" % [
			puffer_rise, balloon_rise]).is_true()
	_equip_list(player, [])
	await Helper.dispose_world(self, world)

func test_frog_leg_and_frog_flipper_jump_physics() -> void:
	var holder: Array = await _arena_spawn()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	for action in ["jump", "move_left", "move_right"]:
		Input.action_release(action)
	_equip_list(player, [])
	await get_tree().physics_frame
	var base_rise := await _held_jump_peak(player)

	# FrogLeg: autoJump, +1.6 px/tick jumpSpeedBoost, +10 extraFall; held jump rebounds.
	_equip_list(player, ["FrogLeg"])
	assert_bool(bool(player.BootAutoJumpActive)).is_true()
	assert_bool(bool(player.HasFlipperSwim)).is_false()
	var ground_y := float(player.global_position.y)
	Input.action_press("jump")
	var peak := ground_y
	var takeoffs := 0
	var prev_vy := 0.0
	for _i in range(160):
		await get_tree().physics_frame
		var vy := float(player.velocity.y)
		if vy > 8.0 and prev_vy < 2.0:
			takeoffs += 1
		peak = maxf(peak, float(player.global_position.y))
		prev_vy = vy
	Input.action_release("jump")
	var frog_rise := peak - ground_y
	assert_bool(frog_rise > base_rise + 1.0).override_failure_message(
		"Frog Leg jumpSpeedBoost +1.6 should raise peak above %.3f +1m, got %.3f" % [
			base_rise, frog_rise]).is_true()
	assert_int(takeoffs).override_failure_message(
		"Holding jump with Frog Leg autoJump must rebound (takeoffs=%d)" % takeoffs).is_greater_equal(2)
	await _settle_ground(player, ground_y)

	# FrogFlipper shares autoJump/+1.6/+10 and grants accFlipper (HasFlipperSwim true).
	_equip_list(player, ["FrogFlipper"])
	assert_bool(bool(player.BootAutoJumpActive)).is_true()
	assert_float(float(player.BootJumpSpeedBoostPx)).is_equal_approx(1.6, 0.001)
	assert_int(int(player.BootExtraFallBlocks)).is_equal(10)
	assert_bool(bool(player.HasFlipperSwim)).is_true()
	var flipper_rise := await _held_jump_peak(player)
	assert_bool(flipper_rise > base_rise + 1.0).override_failure_message(
		"Frog Flipper jumpSpeedBoost +1.6 should raise peak above %.3f +1m, got %.3f" % [
			base_rise, flipper_rise]).is_true()
	_equip_list(player, [])
	await Helper.dispose_world(self, world)
