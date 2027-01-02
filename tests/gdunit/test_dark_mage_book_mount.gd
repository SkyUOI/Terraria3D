extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 Dark Mage's Tome / DarkMageBookMountItem (Item 4796 -> MountID 48):
# useStyle 4, channel, UseSound Item25, useAnimation/useTime 20, noMelee.
# Mount.Initialize mounts[48]: spawnDust 62, buff 283, heightBoost 14,
# flightTimeMax 320, fallDamage 0, usesHover true, runSpeed 8, dashSpeed 8,
# acceleration 0.2, jumpHeight 5, jumpSpeed 6, totalFrames 6, runningFrameDelay 8,
# backTexture Extra_170 (62x180 -> 6 frames of 62x30).

func _spawn_world(disable_player: bool = true) -> Array:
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
			npc.velocity = Vector3.ZERO
			npc.collision_layer = 0
			npc.collision_mask = 0
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	if disable_player:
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

func _feet_offset_local(player: CharacterBody3D) -> float:
	return float(player.FeetOffsetY) / 0.5

func _feet_cell_y(world: Node, player: CharacterBody3D) -> int:
	var local_y: float = world.Terrain.to_local(player.global_position).y
	return int(floor(local_y - _feet_offset_local(player)))

func _clear_lane_air(world: Node, player: CharacterBody3D, x_from: int = -6, x_to: int = 50) -> void:
	var tool = world.Terrain.get_voxel_tool()
	var feet_y := _feet_cell_y(world, player)
	for x in range(x_from, x_to):
		for y in range(feet_y, feet_y + 9):
			for z in range(-1, 2):
				tool.set_voxel(Vector3i(x, y, z), 0)

func _spawn_local_position(world: Node, player: CharacterBody3D) -> Vector3:
	return world.Terrain.to_global(Vector3(0.5, float(_feet_cell_y(world, player)) + _feet_offset_local(player) + 0.05, 0.5))

func _select_mount(player: CharacterBody3D, item_id: String) -> bool:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	if not player.SelectItemById(item_id):
		return false
	return player.ToggleMount()

func test_dark_mage_book_item_stats_sprite_toggle_and_cleanup() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spec = player.SpecialEquip
	assert_bool(ResourceLoader.exists("res://resources/images/Extra_170.png")).is_true()
	assert_bool(ResourceLoader.exists("res://resources/images/Item_4796.png")).is_true()
	player.ClearMainInventory()
	player.GiveItem("DarkMageBookMountItem", 1)
	assert_bool(player.SelectItemById("DarkMageBookMountItem")).is_true()
	assert_int(int(player.SelectedItemCategoryForTest)).override_failure_message(
		"DarkMageBookMountItem should be Accessory category").is_equal(3)
	assert_bool(player.ToggleMount()).is_true()
	assert_bool(bool(spec.IsMounted)).is_true()
	assert_bool(bool(spec.IsDarkMageBookMount)).is_true()
	assert_str(str(spec.ActiveMountKind)).is_equal("DarkMageBook")
	assert_str(str(spec.ActiveMountItemId)).is_equal("DarkMageBookMountItem")
	assert_int(int(spec.ActiveMountType)).is_equal(48)
	assert_bool(bool(spec.IsHoverMount)).is_true()
	assert_bool(bool(spec.IsFlyingMount)).is_true()
	assert_bool(bool(spec.IsPoweredFlightMount)).is_false()
	assert_bool(bool(spec.DarkMageBookMountVisible)).override_failure_message(
		"DarkMageBookMountVisible should be true while mounted").is_true()
	assert_str(str(spec.DarkMageBookMountSpriteName)).is_equal("Extra_170")
	assert_int(int(spec.DarkMageBookMountFrameCount)).is_equal(6)
	var sprite = spec.get_node_or_null("DarkMageBookMount")
	assert_object(sprite).override_failure_message("Missing DarkMageBookMount sprite node").is_not_null()
	if sprite != null:
		assert_str(str(sprite.SpriteName)).is_equal("Extra_170")
	var base_speed := float(player.EffectiveSpeed)
	assert_float(float(spec.MountRunSpeedMeters(false)) / base_speed).is_equal_approx(8.0 / 3.0, 0.02)
	assert_float(float(spec.MountDashSpeedMeters(false)) / base_speed).is_equal_approx(8.0 / 3.0, 0.02)
	assert_float(float(spec.MountJumpScale)).is_equal_approx(6.0 / 5.01, 0.02)
	assert_float(float(spec.MountFallDamageMultiplier)).is_equal_approx(0.0, 0.001)
	assert_bool(bool(spec.MountBlocksExtraJumps)).is_true()
	assert_float(float(spec.PirateShipFlightTicks)).is_equal_approx(320.0, 0.1)
	assert_bool(player.ToggleMount()).is_false()
	assert_bool(bool(spec.IsMounted)).is_false()
	assert_bool(bool(spec.DarkMageBookMountVisible)).is_false()
	assert_str(str(spec.ActiveMountKind)).is_empty()
	await get_tree().process_frame
	await Helper.dispose_world(self, world)

func test_dark_mage_book_hover_thrust_fuel_and_fatigue() -> void:
	var holder: Array = await _spawn_world(false)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spec = player.SpecialEquip
	_clear_lane_air(world, player)
	var spawn_pos := _spawn_local_position(world, player)
	await get_tree().physics_frame
	assert_bool(_select_mount(player, "DarkMageBookMountItem")).is_true()
	await get_tree().physics_frame
	var start_y: float = player.global_position.y
	Input.action_press("jump")
	for _i in range(32):
		await get_tree().physics_frame
	assert_bool(player.global_position.y > start_y + 0.7).override_failure_message(
		"DarkMageBook hover did not ascend (start=%.2f now=%.2f)" % [start_y, player.global_position.y]).is_true()
	assert_bool(bool(spec.MountHoverThrusting)).is_true()
	assert_bool(float(spec.PirateShipFlightTicks) < 314.0 and float(spec.PirateShipFlightTicks) > 280.0).override_failure_message(
		"DarkMageBook hover fuel should drain while thrusting (fuel=%.1f)" % float(spec.PirateShipFlightTicks)).is_true()
	Input.action_release("jump")
	var fuel_after_release := float(spec.PirateShipFlightTicks)
	for _i in range(24):
		await get_tree().physics_frame
	assert_bool(player.global_position.y > start_y + 0.45).override_failure_message(
		"DarkMageBook should hover in place after releasing JUMP").is_true()
	assert_bool(absf(float(player.velocity.y)) < 0.8).is_true()
	assert_bool(absf(float(spec.PirateShipFlightTicks) - fuel_after_release) < 0.5).is_true()
	spec.SetMountFlightTicksForTest(1.0)
	Input.action_press("jump")
	for _i in range(12):
		await get_tree().physics_frame
	Input.action_release("jump")
	assert_bool(float(spec.PirateShipFlightTicks) <= 0.01).is_true()
	assert_bool(float(spec.MountFatigue) > 0.0).is_true()
	assert_bool(bool(spec.MountHoverThrusting)).is_false()
	var exhausted_y: float = player.global_position.y
	for _i in range(20):
		await get_tree().physics_frame
	assert_bool(player.global_position.y < exhausted_y - 0.1).override_failure_message(
		"Exhausted DarkMageBook should descend (%.2f -> %.2f)" % [exhausted_y, player.global_position.y]).is_true()
	player.ToggleMount()
	await Helper.dispose_world(self, world)
