class_name TestShrimpyTruffleCuteFishron
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Vanilla 1.4.6.2 Shrimpy Truffle (3367) -> MountID 12 Cute Fishron:
# - Mount.Initialize stats: run 2, dash 1, acceleration 0.2, jump 3, fall 0,
#   hover/fuel 320, blockExtraJumps, 23-frame Mount_CuteFishron1 sheet.
# - MountFishronSpecial: low health <= half, water/shimmer wet, rain + exposed,
#   or 60/420-tick special counter; +15% all damage and full speed while special,
#   half run/accel and no damage bonus otherwise.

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
	player.Health = 1000
	player.HealthMax = 1000
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	player.ClearAllBuffsForTest()
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _select_mount(player: CharacterBody3D, item_id: String) -> bool:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	if not player.SelectItemById(item_id):
		return false
	return player.ToggleMount()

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


func test_cute_fishron_mount_stats_sprite_and_sound() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spec = player.SpecialEquip
	assert_bool(ResourceLoader.exists("res://resources/images/Mount_CuteFishron1.png")).is_true()
	assert_bool(bool(spec.IsMountItemId("ShrimpyTruffle"))).is_true()
	player.set_process(false)
	var sm = world.SoundManagerNode
	sm.set_process(false)
	sm.StopTrackedSounds()
	var played_before := int(sm.PlayedCount)
	assert_bool(_select_mount(player, "ShrimpyTruffle")).override_failure_message(
		"Shrimpy Truffle should toggle the Cute Fishron mount").is_true()
	assert_str(str(spec.ActiveMountKind)).is_equal("CuteFishron")
	assert_str(str(spec.ActiveMountItemId)).is_equal("ShrimpyTruffle")
	assert_int(int(spec.ActiveMountType)).is_equal(12)
	assert_bool(bool(spec.IsCuteFishronMount)).is_true()
	assert_bool(bool(spec.IsChilletMount)).is_false()
	assert_bool(bool(spec.IsHoverMount)).is_true()
	assert_bool(bool(spec.IsFlyingMount)).is_true()
	assert_bool(bool(spec.MountBlocksExtraJumps)).is_true()
	assert_float(float(spec.MountFallDamageMultiplier)).is_equal_approx(0.0, 0.001)
	assert_float(float(spec.MountJumpScale)).is_equal_approx(3.0 / 5.01, 0.001)
	assert_bool(bool(spec.CuteFishronMountVisible)).override_failure_message(
		"CuteFishronMountVisible should be true while mounted").is_true()
	assert_str(str(spec.CuteFishronMountSpriteName)).is_equal("Mount_CuteFishron1")
	assert_int(int(spec.CuteFishronMountFrameCount)).is_equal(23)
	var mount_sprite = spec.get_node_or_null("CuteFishronMount")
	assert_object(mount_sprite).override_failure_message("Missing CuteFishronMount sprite node").is_not_null()
	if mount_sprite != null:
		assert_str(str(mount_sprite.SpriteName)).is_equal("Mount_CuteFishron1")
		assert_int(int(mount_sprite.TotalFrames)).is_equal(23)
		assert_int(int(mount_sprite.SheetRows)).is_equal(23)
		assert_bool(bool(mount_sprite.visible)).is_true()
	assert_int(int(sm.PlayedCount)).override_failure_message(
		"Shrimpy Truffle activation should play Item_25").is_greater(played_before)
	assert_str(str(sm.LastSpatialSound)).contains("Item_25")
	# Non-special state: half run/accel, no damage bonus.
	assert_bool(bool(spec.IsCuteFishronSpecial)).is_false()
	assert_float(float(spec.MountAllDamageBonus)).is_equal_approx(0.0, 0.0001)
	var base_speed := float(player.EffectiveSpeed)
	assert_float(float(spec.MountRunSpeedMeters(false)) / base_speed).is_equal_approx(1.0 / 3.0, 0.001)
	assert_float(float(spec.MountDashSpeedMeters(false)) / base_speed).is_equal_approx(1.0 / 3.0, 0.001)
	assert_float(float(spec.MountAccelerationMetersPerSecond2)).is_equal_approx(0.2 * 60.0 * 0.5, 0.001)
	assert_float(float(spec.CuteFishronMountLightEnergy)).is_equal_approx(0.0, 0.001)
	assert_bool(player.ToggleMount()).is_false()
	assert_bool(bool(spec.IsMounted)).is_false()
	assert_int(int(spec.ActiveMountType)).is_equal(-1)
	assert_bool(bool(spec.CuteFishronMountVisible)).is_false()
	assert_bool(bool(spec.IsCuteFishronSpecial)).is_false()
	assert_float(float(spec.MountAllDamageBonus)).is_equal_approx(0.0, 0.0001)
	await Helper.dispose_world(self, world)


func test_cute_fishron_special_half_health_damage_and_counter() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spec = player.SpecialEquip
	player.set_process(false)
	player.SetBodyFluidForTest(0)
	assert_bool(_select_mount(player, "ShrimpyTruffle")).is_true()
	var base_melee := float(player.MeleeDamageMultiplier)
	var base_ranged := float(player.RangedDamageMultiplier)
	var base_magic := float(player.MagicDamageMultiplier)
	var base_summon := float(player.SummonDamageMultiplier)
	var base_speed := float(player.EffectiveSpeed)

	# Health <= half triggers special and a 60-tick counter.
	player.Health = player.EffectiveMaxHealth / 2
	spec.AdvanceCuteFishronMountTicksForTest(1)
	assert_bool(bool(spec.IsCuteFishronSpecial)).override_failure_message(
		"<= half health should enable Cute Fishron special mode").is_true()
	assert_float(float(spec.CuteFishronSpecialCounter)).is_equal_approx(60.0, 0.01)
	assert_float(float(spec.MountAllDamageBonus)).is_equal_approx(0.15, 0.0001)
	assert_float(float(spec.MountRunSpeedMeters(false)) / base_speed).is_equal_approx(2.0 / 3.0, 0.001)
	assert_float(float(spec.MountDashSpeedMeters(false)) / base_speed).is_equal_approx(2.0 / 3.0, 0.001)
	assert_float(float(spec.MountAccelerationMetersPerSecond2)).is_equal_approx(0.2 * 60.0, 0.001)
	assert_float(float(player.MeleeDamageMultiplier) - base_melee).is_equal_approx(0.15, 0.001)
	assert_float(float(player.RangedDamageMultiplier) - base_ranged).is_equal_approx(0.15, 0.001)
	assert_float(float(player.MagicDamageMultiplier) - base_magic).is_equal_approx(0.15, 0.001)
	assert_float(float(player.SummonDamageMultiplier) - base_summon).is_equal_approx(0.15, 0.001)
	assert_float(float(spec.CuteFishronMountLightEnergy)).is_greater(0.5)

	# Counter persists after healing: 59 ticks remain special, tick 60 expires.
	player.Health = player.EffectiveMaxHealth
	spec.AdvanceCuteFishronMountTicksForTest(59)
	assert_bool(bool(spec.IsCuteFishronSpecial)).override_failure_message(
		"60-tick special counter should still be active at 1 tick remaining").is_true()
	assert_float(float(spec.CuteFishronSpecialCounter)).is_between(0.9, 1.1)
	assert_float(float(spec.MountAllDamageBonus)).is_equal_approx(0.15, 0.0001)
	spec.AdvanceCuteFishronMountTicksForTest(1)
	assert_bool(bool(spec.IsCuteFishronSpecial)).override_failure_message(
		"Special counter should expire after 60 ticks").is_false()
	assert_float(float(spec.MountAllDamageBonus)).is_equal_approx(0.0, 0.0001)
	assert_float(float(player.MeleeDamageMultiplier)).is_equal_approx(base_melee, 0.001)
	assert_float(float(spec.CuteFishronMountLightEnergy)).is_equal_approx(0.0, 0.001)
	await Helper.dispose_world(self, world)


func test_cute_fishron_wet_shimmer_honey_lava_and_rain_rules() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spec = player.SpecialEquip
	player.set_process(false)
	player.SetBodyFluidForTest(0)
	assert_bool(_select_mount(player, "ShrimpyTruffle")).is_true()
	player.Health = player.EffectiveMaxHealth

	# Water (1) and Shimmer (4) are special wet fluids; Lava (2) and Honey (3) are not.
	player.SetBodyFluidForTest(1)
	spec.ResetCuteFishronSpecialCounterForTest()
	assert_bool(bool(spec.IsCuteFishronSpecial)).override_failure_message(
		"Water wetness should enable Cute Fishron special").is_true()
	assert_float(float(spec.CuteFishronSpecialCounter)).is_equal_approx(420.0, 0.01)

	player.SetBodyFluidForTest(3)
	spec.ResetCuteFishronSpecialCounterForTest()
	assert_bool(bool(spec.IsCuteFishronSpecial)).override_failure_message(
		"Honey wetness should not enable Cute Fishron special").is_false()
	player.SetBodyFluidForTest(2)
	spec.ResetCuteFishronSpecialCounterForTest()
	assert_bool(bool(spec.IsCuteFishronSpecial)).override_failure_message(
		"Lava wetness should not enable Cute Fishron special").is_false()
	player.SetBodyFluidForTest(4)
	spec.ResetCuteFishronSpecialCounterForTest()
	assert_bool(bool(spec.IsCuteFishronSpecial)).override_failure_message(
		"Shimmer wetness should enable Cute Fishron special").is_true()
	assert_float(float(spec.CuteFishronSpecialCounter)).is_equal_approx(420.0, 0.01)

	player.SetBodyFluidForTest(0)
	spec.ResetCuteFishronSpecialCounterForTest()
	assert_bool(bool(spec.IsCuteFishronSpecial)).is_false()

	# Rain in an exposed surface place sets the 420-tick counter; stopping rain
	# leaves special active until the counter decays.
	var events = world.WorldEvents
	events.SetRain(true)
	spec.ResetCuteFishronSpecialCounterForTest()
	assert_bool(bool(spec.IsCuteFishronSpecial)).override_failure_message(
		"Rain should enable Cute Fishron special when exposed").is_true()
	assert_float(float(spec.CuteFishronSpecialCounter)).is_equal_approx(420.0, 0.01)
	events.SetRain(false)
	spec.AdvanceCuteFishronMountTicksForTest(419)
	assert_bool(bool(spec.IsCuteFishronSpecial)).is_true()
	spec.AdvanceCuteFishronMountTicksForTest(1)
	assert_bool(bool(spec.IsCuteFishronSpecial)).override_failure_message(
		"Rain special should end after the 420-tick counter expires").is_false()
	await Helper.dispose_world(self, world)


func test_cute_fishron_hover_flight_and_fatigue() -> void:
	var holder: Array = await _spawn_world(false)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spec = player.SpecialEquip
	_clear_lane_air(world, player)
	var spawn_pos := _spawn_local_position(world, player)
	player.Health = player.EffectiveMaxHealth
	player.SetBodyFluidForTest(0)
	player.global_position = spawn_pos
	player.velocity = Vector3.ZERO
	for _i in range(20):
		await get_tree().physics_frame
		if player.is_on_floor():
			break
	assert_bool(_select_mount(player, "ShrimpyTruffle")).is_true()
	await get_tree().physics_frame
	var start_y: float = player.global_position.y
	Input.action_press("jump")
	for _i in range(32):
		await get_tree().physics_frame
	assert_bool(player.global_position.y > start_y + 0.4).override_failure_message(
		"Cute Fishron hover did not ascend (start=%.2f now=%.2f)" % [start_y, player.global_position.y]).is_true()
	assert_bool(bool(spec.MountHoverThrusting)).is_true()
	assert_bool(float(spec.PirateShipFlightTicks) < 314.0 and float(spec.PirateShipFlightTicks) > 260.0).is_true()
	Input.action_release("jump")
	var fuel_after := float(spec.PirateShipFlightTicks)
	for _i in range(20):
		await get_tree().physics_frame
	assert_bool(absf(float(player.velocity.y)) < 0.8).is_true()
	assert_bool(absf(float(spec.PirateShipFlightTicks) - fuel_after) < 0.5).is_true()
	player.ToggleMount()
	await Helper.dispose_world(self, world)
