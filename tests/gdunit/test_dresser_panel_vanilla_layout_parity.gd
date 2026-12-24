extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for UI-DRESSER-PANEL-VANILLA-LAYOUT-COLORS:
# Main.DrawClothesWindow draws a 462x163 Inventory_Back13 panel at
# (screenWidth/2 - 231, screenHeight/2 + 60) with:
# - preview box (220,10,50,58) using Color(46,106,98)*0.6 DrawInvBG
# - six colour target slots at (282/338/394, 10/66): Inventory_Back8,
#   selected Inventory_Back14, ColorShirt/Undershirt/Pants/Shoes/Eye/Skin
#   icons and ColorEyeBack over the eye slot
# - three 178x16 bars at (22,16/42/68): Hue / ColorBar + ColorBlip x168,
#   ColorSlider knob, Slider_Highlight hover
# - MouseText Change (22,124) disabled until changed and Cancel (152,124)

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

func _slot(ui: Control, part: String) -> Button:
	return ui.find_child("Dresser" + part, true, false) as Button

func _back_texture(slot: Button) -> String:
	var back := slot.find_child("Back", true, false) as TextureRect
	return str(back.texture.resource_path) if back != null and back.texture != null else ""

func _icon(slot: Button) -> TextureRect:
	return slot.find_child("Icon", true, false) as TextureRect

func _assert_bar(ui: Control, index: int, x: float, y: float, base_texture: String) -> HSlider:
	var bar := ui.find_child("DresserBar%d" % index, true, false) as HSlider
	assert_object(bar).override_failure_message("Missing DresserBar%d" % index).is_not_null()
	if bar == null:
		return null
	assert_bool(bar.position.is_equal_approx(Vector2(x, y))).override_failure_message(
		"DresserBar%d position %s != (%s,%s)" % [index, str(bar.position), str(x), str(y)]).is_true()
	assert_bool(bar.size.is_equal_approx(Vector2(178, 16))).override_failure_message(
		"DresserBar%d size %s" % [index, str(bar.size)]).is_true()
	var base := bar.find_child("Base", true, false) as TextureRect
	assert_object(base).override_failure_message("Missing bar base %d" % index).is_not_null()
	if base != null:
		assert_str(str(base.texture.resource_path)).override_failure_message(
			"DresserBar%d base texture %s" % [index, str(base.texture.resource_path)]).ends_with(base_texture)
	var highlight := bar.find_child("Highlight", true, false) as TextureRect
	assert_object(highlight).override_failure_message("Missing bar highlight %d" % index).is_not_null()
	if highlight != null:
		assert_str(str(highlight.texture.resource_path)).ends_with("Slider_Highlight.png")
		assert_bool(highlight.visible).is_false()
		assert_bool(highlight.self_modulate.is_equal_approx(Color(1, 231.0 / 255.0, 69.0 / 255.0, 1))).is_true()
		bar.emit_signal("mouse_entered")
		assert_bool(highlight.visible).override_failure_message(
			"DresserBar%d highlight must show on hover" % index).is_true()
		bar.emit_signal("mouse_exited")
		assert_bool(highlight.visible).is_false()
	var knob := bar.find_child("Slider", true, false) as TextureRect
	assert_object(knob).override_failure_message("Missing bar slider %d" % index).is_not_null()
	if knob != null:
		assert_str(str(knob.texture.resource_path)).ends_with("ColorSlider.png")
	if index != 0:
		for sample in [0, 83, 167]:
			assert_object(bar.find_child("Blip_%d" % sample, true, false)).override_failure_message(
				"DresserBar%d missing Blip_%d" % [index, sample]).is_not_null()
	return bar

func test_dresser_window_matches_vanilla_clothes_layout_and_controls() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	assert_bool(await _open_dresser(world, player, ui)).override_failure_message(
		"Dresser clothes window did not open").is_true()
	assert_bool(ui.DresserOpen).is_true()

	var panel := ui.find_child("DresserPanel", true, false) as NinePatchRect
	assert_object(panel).override_failure_message("Missing DresserPanel").is_not_null()
	if panel == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(panel.size.is_equal_approx(Vector2(462, 163))).override_failure_message(
		"Panel size %s != (462,163)" % str(panel.size)).is_true()
	var expected_pos := Vector2(floorf((1536.0 - 462.0) * 0.5), floorf(900.0 * 0.5 + 60.0))
	assert_bool(panel.position.is_equal_approx(expected_pos)).override_failure_message(
		"Panel position %s != %s" % [str(panel.position), str(expected_pos)]).is_true()

	# Preview box uses the vanilla black-green DrawInvBG rectangle.
	var preview_box := panel.find_child("DresserPreviewBox", true, false) as Control
	assert_object(preview_box).override_failure_message("Missing DresserPreviewBox").is_not_null()
	if preview_box != null:
		assert_bool(preview_box.position.is_equal_approx(Vector2(220, 10))).is_true()
		assert_bool(preview_box.size.is_equal_approx(Vector2(50, 58))).is_true()
		var preview_back := preview_box.find_child("PreviewBack", true, false) as NinePatchRect
		assert_object(preview_back).is_not_null()
		if preview_back != null:
			assert_bool(preview_back.self_modulate.is_equal_approx(
				Color(46.0 / 255.0, 106.0 / 255.0, 98.0 / 255.0, 1.0) * 0.6)).is_true()
		var preview := preview_box.find_child("DresserPreview", true, false) as TextureRect
		assert_object(preview).override_failure_message("Missing DresserPreview").is_not_null()
		if preview != null:
			assert_object(preview.texture).override_failure_message(
				"DresserPreview composite missing").is_not_null()

	# Six colour targets at the vanilla grid positions, selected uses Inventory_Back14.
	var expected_slots := {
		"Shirt": Vector2(282, 10), "Undershirt": Vector2(338, 10), "Pants": Vector2(282, 66),
		"Shoes": Vector2(338, 66), "Eye": Vector2(394, 10), "Skin": Vector2(394, 66),
	}
	for part in expected_slots:
		var slot := _slot(ui, part)
		assert_object(slot).override_failure_message("Missing Dresser" + part).is_not_null()
		if slot == null:
			continue
		assert_bool(slot.position.is_equal_approx(expected_slots[part])).override_failure_message(
			"Dresser%s position %s != %s" % [part, str(slot.position), str(expected_slots[part])]).is_true()
		assert_bool(slot.size.is_equal_approx(Vector2(52, 52))).is_true()
		var expected_back := "Inventory_Back14.png" if part == "Shirt" else "Inventory_Back8.png"
		assert_str(_back_texture(slot)).override_failure_message(
			"Dresser%s back must be %s" % [part, expected_back]).ends_with(expected_back)
		var back := slot.find_child("Back", true, false) as TextureRect
		if back != null:
			assert_bool(back.self_modulate.is_equal_approx(Color(200.0 / 255.0, 200.0 / 255.0, 200.0 / 255.0, 200.0 / 255.0))).is_true()
		var icon := _icon(slot)
		assert_object(icon).override_failure_message("Dresser%s missing Icon" % part).is_not_null()
		if icon != null:
			assert_str(str(icon.texture.resource_path)).override_failure_message(
				"Dresser%s icon texture" % part).ends_with("UI/CharCreation/Color%s.png" % part)
		if part == "Eye":
			var eye_back := slot.find_child("EyeBack", true, false) as TextureRect
			assert_object(eye_back).override_failure_message("Missing ColorEyeBack overlay").is_not_null()
			if eye_back != null:
				assert_str(str(eye_back.texture.resource_path)).ends_with("UI/CharCreation/ColorEyeBack.png")

	# Three vanilla colour bars with ColorBlip samples and ColorSlider knobs.
	var bar0 := _assert_bar(ui, 0, 22, 16, "Hue.png")
	var bar1 := _assert_bar(ui, 1, 22, 42, "ColorBar.png")
	var bar2 := _assert_bar(ui, 2, 22, 68, "ColorBar.png")
	assert_object(bar0).is_not_null()
	assert_object(bar1).is_not_null()
	assert_object(bar2).is_not_null()

	# MouseText Change/Cancel at vanilla positions; Change is disabled until dirty.
	var save := ui.find_child("DresserSave", true, false) as Button
	var cancel := ui.find_child("DresserCancel", true, false) as Button
	assert_object(save).override_failure_message("Missing DresserSave").is_not_null()
	assert_object(cancel).override_failure_message("Missing DresserCancel").is_not_null()
	if save != null and cancel != null:
		assert_str(save.text).is_equal(TranslationServer.translate("Main.GameUI.Change"))
		assert_str(cancel.text).is_equal(TranslationServer.translate("Main.GameUI.Cancel"))
		assert_bool(save.position.is_equal_approx(Vector2(22, 124))).is_true()
		assert_bool(cancel.position.is_equal_approx(Vector2(152, 124))).is_true()
		assert_bool(save.disabled).override_failure_message(
			"Change must be disabled before any colour change").is_true()

	if bar0 == null or bar1 == null or bar2 == null or save == null:
		await Helper.dispose_world(self, world)
		return

	# Live colour edit: sliders map to vanilla knob positions and enable Change.
	var shirt_icon := _icon(_slot(ui, "Shirt"))
	var original_icon_color := shirt_icon.self_modulate if shirt_icon != null else Color.BLACK
	var original_shirt: String = ui.DresserProfileColorHexForTest("Shirt")
	bar0.value = 0.25
	bar1.value = 0.5
	bar2.value = 0.575
	var knob0 := bar0.find_child("Slider", true, false) as TextureRect
	var knob1 := bar1.find_child("Slider", true, false) as TextureRect
	var knob2 := bar2.find_child("Slider", true, false) as TextureRect
	assert_bool(knob0.position.is_equal_approx(Vector2(176.0 * 0.25 - 5.5, -4.5))).is_true()
	assert_bool(knob1.position.is_equal_approx(Vector2(176.0 * 0.5 - 5.5, -4.5))).is_true()
	assert_bool(knob2.position.is_equal_approx(Vector2(176.0 * 0.5 - 5.5, -4.5))).is_true()
	assert_bool(save.disabled).override_failure_message(
		"Change must enable after a colour edit").is_false()
	var edited_shirt := shirt_icon.self_modulate if shirt_icon != null else Color.BLACK
	assert_bool(edited_shirt != original_icon_color).override_failure_message(
		"Slot icon must preview the edited colour").is_true()

	# Selecting Undershirt moves the Inventory_Back14 selection and refreshes bars.
	_slot(ui, "Undershirt").pressed.emit()
	await get_tree().process_frame
	assert_str(_back_texture(_slot(ui, "Undershirt"))).ends_with("Inventory_Back14.png")
	assert_str(_back_texture(_slot(ui, "Shirt"))).ends_with("Inventory_Back8.png")

	# Cancel closes without committing. Reopen resets Change to disabled.
	cancel.pressed.emit()
	await get_tree().process_frame
	assert_bool(ui.DresserOpen).is_false()
	assert_str(ui.DresserProfileColorHexForTest("Shirt")).is_equal(original_shirt)
	assert_bool(await _open_dresser(world, player, ui)).is_true()
	var save2 := ui.find_child("DresserSave", true, false) as Button
	assert_bool(save2.disabled).override_failure_message(
		"Change must be disabled again after cancel/reopen").is_true()

	# Save commits the edited shirt colour.
	var b0 := ui.find_child("DresserBar0", true, false) as HSlider
	b0.value = 0.25
	(ui.find_child("DresserBar1", true, false) as HSlider).value = 0.5
	(ui.find_child("DresserBar2", true, false) as HSlider).value = 0.575
	var expected_hex: String = _icon(_slot(ui, "Shirt")).self_modulate.to_html(false)
	save2.pressed.emit()
	await get_tree().process_frame
	assert_bool(ui.DresserOpen).is_false()
	assert_str(ui.DresserProfileColorHexForTest("Shirt")).is_not_equal(original_shirt)
	assert_str(ui.DresserProfileColorHexForTest("Shirt")).override_failure_message(
		"Saved shirt color %s != expected %s" % [ui.DresserProfileColorHexForTest("Shirt"), expected_hex]).is_equal(expected_hex)

	await Helper.dispose_world(self, world)
