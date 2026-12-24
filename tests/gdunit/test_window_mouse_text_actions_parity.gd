extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const WARM := Color(1.0, 231.0 / 255.0, 127.0 / 255.0, 1.0)
const BROWN := Color(165.0 / 255.0, 42.0 / 255.0, 42.0 / 255.0, 1.0)
const GREY := Color(100.0 / 255.0, 100.0 / 255.0, 100.0 / 255.0, 1.0)

# Regression for UI-DRESSER-STYLIST-MOUSETEXT-ACTION-PARITY:
# Vanilla MouseText action buttons render outlined text at 0.9 scale, 1.1 on hover,
# Brown hover color, and Color(100,100,100) when disabled. Applied to Dresser
# Change/Cancel and Stylist Buy/Cancel; zero-price Hair Buy is disabled like vanilla.

func _spawn_world() -> Array:
	get_tree().root.size = Vector2i(1536, 900)
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.velocity = Vector3.ZERO
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, ui]

func _open_dresser(world: Node, player: CharacterBody3D, ui: Control) -> bool:
	var anchor: Vector3i = Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(3, 3, 0)
	var tool = world.Terrain.get_voxel_tool()
	for x in range(-1, 2):
		for y in range(-1, 2):
			tool.set_voxel(anchor + Vector3i(x, y, 0), 0)
		tool.set_voxel(anchor + Vector3i(x, -1, 0), world.GetBlockModel("Stone"))
	player.ClearMainInventory()
	player.GiveItem("GoldenDresser", 1)
	player.SelectItemById("GoldenDresser")
	if not player.PlaceSelectedBlockAt(anchor):
		return false
	var box: Node3D = get_tree().get_nodes_in_group("storage_chests").back()
	player.global_position = box.global_position + Vector3(0, 0.5, 1.0)
	var camera := Camera3D.new()
	world.add_child(camera)
	camera.global_position = box.global_position + Vector3(0.7, 0.7, 2.0)
	camera.look_at(box.global_position + Vector3.UP * 0.22)
	camera.make_current()
	await get_tree().process_frame
	await get_tree().process_frame
	var lower: Vector2 = camera.unproject_position(box.global_position + Vector3.UP * 0.22)
	var opened: bool = player.TryToggleFixture(lower)
	await get_tree().process_frame
	await get_tree().process_frame
	return opened

func _open_hair_window(ui: Control, player: CharacterBody3D) -> bool:
	var stylist: Node = null
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc) and str(npc.TypeId) == "Stylist":
			stylist = npc
		elif is_instance_valid(npc):
			npc.global_position = player.global_position + Vector3(80.0, 0.0, 0.0)
	if stylist == null:
		return false
	stylist.global_position = player.global_position + Vector3(1.7, 0.0, -2.0)
	if stylist.has_node("Ai"):
		stylist.get_node("Ai").set_physics_process(false)
	stylist.set_physics_process(false)
	stylist.velocity = Vector3.ZERO
	await get_tree().physics_frame
	await get_tree().physics_frame
	player.SetThirdPersonView(false)
	var camera := get_tree().root.get_camera_3d()
	camera.look_at(stylist.global_position + Vector3.UP * 0.35)
	await get_tree().process_frame
	await get_tree().process_frame
	if not ui.TryTalkAt(get_tree().root.get_visible_rect().size * 0.5):
		return false
	await get_tree().process_frame
	var hair_btn := ui.find_child("HairStyle", true, false) as BaseButton
	if hair_btn == null:
		return false
	hair_btn.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	return bool(ui.HairWindowOpen)

func _assert_mouse_text_style(button: Button, label: String) -> void:
	assert_object(button).override_failure_message("Missing " + label).is_not_null()
	if button == null:
		return
	assert_bool(button.scale.is_equal_approx(Vector2(0.9, 0.9))).override_failure_message(
		label + " initial scale %s" % str(button.scale)).is_true()
	assert_bool(button.pivot_offset.is_equal_approx(button.size * 0.5)).is_true()
	assert_bool(button.get_theme_color("font_color").is_equal_approx(WARM)).override_failure_message(
		label + " normal color").is_true()
	assert_bool(button.get_theme_color("font_hover_color").is_equal_approx(BROWN)).override_failure_message(
		label + " hover color").is_true()
	assert_bool(button.get_theme_color("font_disabled_color").is_equal_approx(GREY)).override_failure_message(
		label + " disabled color").is_true()

func test_dresser_mouse_text_action_states() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]

	assert_bool(await _open_dresser(world, player, ui)).override_failure_message(
		"Dresser did not open").is_true()
	var save := ui.find_child("DresserSave", true, false) as Button
	var cancel := ui.find_child("DresserCancel", true, false) as Button
	_assert_mouse_text_style(save, "DresserSave")
	_assert_mouse_text_style(cancel, "DresserCancel")
	if save != null and cancel != null:
		assert_bool(save.disabled).override_failure_message(
			"Dresser Change must start disabled").is_true()
		save.emit_signal("mouse_entered")
		assert_bool(save.scale.is_equal_approx(Vector2(0.9, 0.9))).override_failure_message(
			"Disabled Change must not enlarge on hover").is_true()
		save.emit_signal("mouse_exited")
		# Edit shirt color -> Change enables and hover enlarges 0.9 -> 1.1.
		(ui.find_child("DresserBar0", true, false) as HSlider).value = 0.4
		assert_bool(save.disabled).is_false()
		save.emit_signal("mouse_entered")
		assert_bool(save.scale.is_equal_approx(Vector2(1.1, 1.1))).override_failure_message(
			"Enabled Change hover scale %s" % str(save.scale)).is_true()
		save.emit_signal("mouse_exited")
		assert_bool(save.scale.is_equal_approx(Vector2(0.9, 0.9))).is_true()
		cancel.emit_signal("mouse_entered")
		assert_bool(cancel.scale.is_equal_approx(Vector2(1.1, 1.1))).is_true()
		cancel.emit_signal("mouse_exited")
		assert_bool(cancel.scale.is_equal_approx(Vector2(0.9, 0.9))).is_true()
		cancel.emit_signal("pressed")
		await get_tree().process_frame
		assert_bool(ui.DresserOpen).is_false()
	await Helper.dispose_world(self, world)

func test_stylist_mouse_text_action_states() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]

	assert_bool(await _open_hair_window(ui, player)).override_failure_message(
		"Hair window did not open").is_true()
	var buy := ui.find_child("HairBuy", true, false) as Button
	var hair_cancel := ui.find_child("HairCancel", true, false) as Button
	_assert_mouse_text_style(buy, "HairBuy")
	_assert_mouse_text_style(hair_cancel, "HairCancel")
	if buy != null and hair_cancel != null:
		assert_int(int(ui.HairWindowPrice)).is_equal(0)
		assert_bool(buy.disabled).override_failure_message(
			"Zero-price Hair Buy must be disabled like vanilla").is_true()
		buy.emit_signal("mouse_entered")
		assert_bool(buy.scale.is_equal_approx(Vector2(0.9, 0.9))).override_failure_message(
			"Disabled Hair Buy must not enlarge on hover").is_true()
		buy.emit_signal("mouse_exited")
		buy.emit_signal("pressed")
		await get_tree().process_frame
		assert_bool(ui.HairWindowOpen).override_failure_message(
			"Disabled zero-price Hair Buy must not close window").is_true()

		# Selecting another hairstyle raises price and enables Buy with formatted label.
		(ui.find_child("HairSlot_4", true, false) as Button).emit_signal("pressed")
		await get_tree().process_frame
		assert_int(int(ui.HairWindowPrice)).is_greater(0)
		assert_bool(buy.disabled).is_false()
		assert_bool(buy.text != str(TranslationServer.translate("Main.GameUI.Buy"))).is_true()
		buy.emit_signal("mouse_entered")
		assert_bool(buy.scale.is_equal_approx(Vector2(1.1, 1.1))).override_failure_message(
			"Enabled Hair Buy hover scale %s" % str(buy.scale)).is_true()
		buy.emit_signal("mouse_exited")
		assert_bool(buy.scale.is_equal_approx(Vector2(0.9, 0.9))).is_true()
		hair_cancel.emit_signal("pressed")
		await get_tree().process_frame
		assert_bool(ui.HairWindowOpen).is_false()

	await Helper.dispose_world(self, world)
