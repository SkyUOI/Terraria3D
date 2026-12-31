extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-POTION-MOVEMENT-BATCH:
# - Item 302 WaterWalkingPotion -> Buff 15 WaterWalking (36000 ticks = 600s): stand on liquid top surface,
#   holding DOWN (move_back) lets the player enter liquid, buff loss removes surface support.
# - Item 305 GravitationPotion -> Buff 18 Gravitation (10800 ticks = 180s): fresh Up key press
#   (reverse_gravity action, arrow Up) flips gravity direction/UpDirection, buff loss resets it to normal.
# - Buff_15/Buff_18 icons/localized tooltips.

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
	var settled := await Helper.wait_for_player_floor(self, player)
	if not settled:
		await get_tree().create_timer(8.0).timeout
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
	return [world, player, ui]

func _push_motion(pos: Vector2) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	get_tree().root.push_input(motion, true)

func _tr(key: String) -> String:
	return str(TranslationServer.translate(key))

func _use_potion(player: CharacterBody3D, item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	player.SelectHotbarSlot(0)
	await get_tree().process_frame
	player.UseSelectedItem()
	await get_tree().process_frame
	await get_tree().process_frame

func _assert_active_icon(ui: Control, icon_name: String, buff_key: String, desc_key: String) -> void:
	assert_int(int(ui.VisibleBuffSlotCount)).is_equal(1)
	var icon := ui.find_child("BuffIcon_0", true, false) as Control
	assert_object(icon).is_not_null()
	if icon != null:
		var icon_tex := icon.find_child("Icon", true, false) as TextureRect
		assert_object(icon_tex).is_not_null()
		if icon_tex != null and icon_tex.texture != null:
			assert_str(str(icon_tex.texture.resource_path)).ends_with(icon_name)
		_push_motion(icon.get_global_rect().get_center())
		await get_tree().process_frame
		await get_tree().process_frame
		var buff_tip := ui.find_child("BuffTooltip", true, false) as Control
		assert_bool(buff_tip.is_visible_in_tree()).is_true()
		var buff_tip_text := str((ui.find_child("BuffTooltipText", true, false) as Label).text)
		assert_bool(buff_tip_text.contains(_tr(buff_key))).override_failure_message(
			"Buff tooltip missing name %s: %s" % [buff_key, buff_tip_text]).is_true()
		assert_bool(buff_tip_text.contains(_tr(desc_key))).override_failure_message(
			"Buff tooltip missing description %s: %s" % [desc_key, buff_tip_text]).is_true()

func _wait_for_liquid_surface(player: CharacterBody3D, max_frames: int = 180) -> bool:
	for _i in range(max_frames):
		await get_tree().physics_frame
		if bool(player.OnLiquidSurface):
			return true
	return false

func test_movement_potion_buffs_items_icons_and_tooltips() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	player.ClearMainInventory()

	assert_bool(bool(player.ThirdPersonView)).is_false()
	assert_bool(bool(player.PlayerModelVisible)).override_failure_message(
		"First-person view must hide the third-person PlayerModel").is_false()
	assert_bool(bool(player.WaterWalkingActive)).is_false()
	assert_bool(bool(player.GravitationActive)).is_false()
	assert_bool(bool(player.GravityFlipped)).is_false()
	assert_int(int(player.GravityDirection)).is_equal(1)

	await _use_potion(player, "WaterWalkingPotion")
	assert_int(int(player.CountInventoryItem("WaterWalkingPotion"))).is_equal(0)
	assert_bool(player.HasBuff("WaterWalking")).is_true()
	assert_bool(bool(player.WaterWalkingActive)).is_true()
	var water_remaining := float(player.GetBuffRemainingTime("WaterWalking"))
	assert_bool(water_remaining > 598.0 and water_remaining <= 600.0).is_true()
	await _assert_active_icon(ui, "Buff_15.png", "Game.BuffName.WaterWalking", "Game.BuffDescription.WaterWalking")
	player.RemoveBuff("WaterWalking")
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(player.WaterWalkingActive)).is_false()

	await _use_potion(player, "GravitationPotion")
	assert_int(int(player.CountInventoryItem("GravitationPotion"))).is_equal(0)
	assert_bool(player.HasBuff("Gravitation")).is_true()
	assert_bool(bool(player.GravitationActive)).is_true()
	var grav_remaining := float(player.GetBuffRemainingTime("Gravitation"))
	assert_bool(grav_remaining > 178.0 and grav_remaining <= 180.0).is_true()
	await _assert_active_icon(ui, "Buff_18.png", "Game.BuffName.Gravitation", "Game.BuffDescription.Gravitation")
	player.RemoveBuff("Gravitation")
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(player.GravitationActive)).is_false()
	assert_bool(bool(player.GravityFlipped)).is_false()
	assert_int(int(player.GravityDirection)).is_equal(1)

	player.ClearMainInventory()
	await Helper.dispose_world(self, world)

func test_water_walking_surface_movement_down_key_and_buff_loss() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.ClearMainInventory()
	# Inside the bounded world horizontally (world units = voxel coordinates * 0.5).
	var water_center := Vector3(40.0, 100.0, 40.0)
	# Large pool so holding move_back (which also walks backward in 3D) stays over water while sinking.
	world.FluidSystem.AddFluidBox("WaterWalkTest", 1, water_center, Vector3(12.0, 4.0, 12.0))
	var surface_y := water_center.y + 2.0
	player.ApplyBuff("WaterWalking", 600.0)
	player.global_position = Vector3(water_center.x, surface_y + 2.5, water_center.z)
	player.velocity = Vector3.ZERO
	await get_tree().process_frame
	var landed := await _wait_for_liquid_surface(player, 180)
	assert_bool(landed).override_failure_message(
		"Water Walking should catch the falling player on the liquid surface").is_true()
	assert_bool(absf((float(player.global_position.y) - float(player.FeetOffsetY)) - surface_y) < 0.15).override_failure_message(
		"Player capsule feet should rest on liquid top surface").is_true()
	assert_int(int(world.FluidSystem.GetFluidTypeAt(player.global_position))).is_equal(0)
	for _i in range(30):
		await get_tree().physics_frame
	assert_bool(bool(player.OnLiquidSurface)).override_failure_message(
		"Water Walking should keep supporting the player while idle").is_true()
	assert_bool(absf((float(player.global_position.y) - float(player.FeetOffsetY)) - surface_y) < 0.15).is_true()

	# Walking horizontally while supported keeps the player on the liquid surface.
	var x_before := float(player.global_position.x)
	Input.action_press("move_right")
	for _i in range(12):
		await get_tree().physics_frame
	Input.action_release("move_right")
	assert_bool(absf(float(player.global_position.x) - x_before) > 0.05).override_failure_message(
		"move_right should move the player across the liquid surface").is_true()
	assert_bool(bool(player.OnLiquidSurface)).is_true()
	await get_tree().physics_frame

	# Holding DOWN (S / move_back) lets the player enter water like vanilla fallThrough.
	player.global_position = Vector3(water_center.x, surface_y + 1.6, water_center.z)
	player.velocity = Vector3.ZERO
	var landed_again := await _wait_for_liquid_surface(player, 120)
	assert_bool(landed_again).is_true()
	Input.action_press("move_back")
	for _i in range(45):
		await get_tree().physics_frame
	assert_bool(bool(player.OnLiquidSurface)).override_failure_message(
		"Holding DOWN should disable water walking surface support").is_false()
	assert_bool(float(player.global_position.y) < surface_y).override_failure_message(
		"Holding DOWN should let the player sink below the liquid surface").is_true()
	Input.action_release("move_back")
	await get_tree().physics_frame

	# Buff loss removes surface support and the player sinks through the water top.
	player.global_position = Vector3(water_center.x, surface_y + 1.6, water_center.z)
	player.velocity = Vector3.ZERO
	var landed_third := await _wait_for_liquid_surface(player, 120)
	assert_bool(landed_third).is_true()
	player.RemoveBuff("WaterWalking")
	for _i in range(60):
		await get_tree().physics_frame
	assert_bool(bool(player.OnLiquidSurface)).override_failure_message(
		"Removing Water Walking must stop surface support").is_false()
	assert_bool(float(player.global_position.y) < surface_y).override_failure_message(
		"Without Water Walking the player must fall through the liquid surface").is_true()

	Input.action_release("move_back")
	Input.action_release("move_right")
	await Helper.dispose_world(self, world)

func test_gravitation_flip_up_key_gravity_acceleration_and_reset() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	player.ClearMainInventory()
	player.ApplyBuff("Gravitation", 180.0)
	player.global_position = Vector3(320.0, 140.0, 320.0)
	player.velocity = Vector3.ZERO
	for _i in range(20):
		await get_tree().physics_frame
	assert_bool(player.is_on_floor()).is_false()
	assert_bool(bool(player.GravityFlipped)).is_false()
	assert_bool(player.up_direction == Vector3.UP).is_true()

	# Fresh press of the Up action reverses gravity (vanilla controlUp && releaseUp).
	Input.action_press("reverse_gravity")
	await get_tree().physics_frame
	Input.action_release("reverse_gravity")
	await get_tree().physics_frame
	assert_bool(bool(player.GravityFlipped)).override_failure_message(
		"Pressing reverse_gravity while Gravitation is active should flip gravity").is_true()
	assert_int(int(player.GravityDirection)).is_equal(-1)
	assert_bool(player.up_direction == Vector3.DOWN).is_true()
	# Gravity flips direction immediately; zero inherited falling speed so the acceleration delta is isolated.
	player.velocity = Vector3.ZERO
	var y_flipped := float(player.global_position.y)
	for _i in range(24):
		await get_tree().physics_frame
	assert_bool(float(player.global_position.y) > y_flipped + 0.25).override_failure_message(
		"Flipped gravity should accelerate the player upward").is_true()

	# Second fresh press restores normal gravity and floor direction.
	Input.action_press("reverse_gravity")
	await get_tree().physics_frame
	Input.action_release("reverse_gravity")
	await get_tree().physics_frame
	assert_bool(bool(player.GravityFlipped)).is_false()
	assert_int(int(player.GravityDirection)).is_equal(1)
	assert_bool(player.up_direction == Vector3.UP).is_true()
	player.velocity = Vector3.ZERO
	var y_restored := float(player.global_position.y)
	for _i in range(24):
		await get_tree().physics_frame
	assert_bool(float(player.global_position.y) < y_restored - 0.20).override_failure_message(
		"Restored normal gravity should accelerate the player downward").is_true()

	# Removing/expiring Gravitation resets flipped gravity and model direction.
	assert_bool(bool(player.ToggleGravityFlipForTest())).is_true()
	assert_bool(bool(player.GravityFlipped)).is_true()
	player.RemoveBuff("Gravitation")
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_bool(bool(player.GravityFlipped)).override_failure_message(
		"Losing Gravitation should reset flipped gravity").is_false()
	assert_int(int(player.GravityDirection)).is_equal(1)
	assert_bool(player.up_direction == Vector3.UP).is_true()
	assert_bool(bool(player.ToggleGravityFlipForTest())).is_false()

	# Third-person PlayerModel: visible and upright, stays upright through gravity flip, hidden in first person.
	player.SetThirdPersonView(true)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(player.ThirdPersonView)).is_true()
	assert_bool(bool(player.PlayerModelVisible)).override_failure_message(
		"Third-person view should show PlayerModel").is_true()
	assert_bool(bool(player.ThirdPersonModelUpright)).override_failure_message(
		"Third-person PlayerModel must be upright (not inverted)").is_true()
	var model_rot: Vector3 = player.PlayerModelRotationDegrees
	assert_bool(absf(model_rot.z) < 0.01 and absf(model_rot.x) < 0.01 and absf(model_rot.y) < 0.01).is_true()
	player.ApplyBuff("Gravitation", 180.0)
	assert_bool(bool(player.ToggleGravityFlipForTest())).is_true()
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_bool(bool(player.GravityFlipped)).is_true()
	assert_bool(bool(player.ThirdPersonModelUpright)).override_failure_message(
		"Gravitation flip must not invert the third-person PlayerModel").is_true()
	model_rot = player.PlayerModelRotationDegrees
	assert_bool(absf(model_rot.z) < 0.01 and absf(model_rot.x) < 0.01 and absf(model_rot.y) < 0.01).is_true()
	assert_bool(float(player.get_node("PlayerModel").scale.y) > 0.0).override_failure_message(
		"Third-person PlayerModel must not be vertically mirrored").is_true()
	player.RemoveBuff("Gravitation")
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_bool(bool(player.GravityFlipped)).is_false()
	player.SetThirdPersonView(false)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(player.ThirdPersonView)).is_false()
	assert_bool(bool(player.PlayerModelVisible)).override_failure_message(
		"Switching back to first-person must hide the third-person PlayerModel").is_false()

	await Helper.dispose_world(self, world)
