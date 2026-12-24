extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for UI-STYLIST-HAIR-SLOT-TEXTURE-PARITY:
# Vanilla Main.DrawHairWindow draws each hair slot with Inventory_Back14 (selected)
# or Inventory_Back8 (unselected) at Color(200,200,200,200); the hovered slot draws
# UI/PanelBorder spliced at the 52x52 slot rect with 13px corners in OurFavoriteColor
# Color(255,231,69); hair previews start at y=4.

const SLOT_BACK := Color(200.0 / 255.0, 200.0 / 255.0, 200.0 / 255.0, 200.0 / 255.0)
const HOVER_GOLD := Color(255.0 / 255.0, 231.0 / 255.0, 69.0 / 255.0, 1.0)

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
			npc.velocity = Vector3.ZERO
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

func _park_all_npcs_far(player: CharacterBody3D) -> void:
	var far := player.global_position + Vector3(220.0, 0.0, 0.0)
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.global_position = far
			npc.HomePosition = far
			npc.HasMovedIn = false

func _talk_to(ui: Control, player: CharacterBody3D, type_id: String) -> Node:
	var npc: Node = null
	for candidate in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(candidate) and str(candidate.TypeId) == type_id:
			npc = candidate
			break
	if npc == null:
		return null
	for other in get_tree().get_nodes_in_group("npc"):
		if other != npc and other.global_position.distance_to(player.global_position) < 8.0:
			other.global_position = player.global_position + Vector3(80.0, 0.0, 0.0)
	npc.velocity = Vector3.ZERO
	if npc.has_node("Ai"):
		npc.get_node("Ai").set_physics_process(false)
	npc.set_physics_process(false)
	npc.global_position = player.global_position + Vector3(1.7, 0.0, -2.0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	player.SetThirdPersonView(false)
	var camera := get_tree().root.get_camera_3d()
	camera.look_at(npc.global_position + Vector3.UP * 0.35)
	await get_tree().process_frame
	await get_tree().process_frame
	if not ui.TryTalkAt(get_tree().root.get_visible_rect().size * 0.5):
		return null
	return npc

func _open_hair_window() -> Array:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	_park_all_npcs_far(player)
	if ui.PlayerInventoryOpen or ui.IsTalking:
		ui.SetPlayerInventoryOpen(false)
	if ui.IsTalking:
		ui.HandleEscape()
	await get_tree().process_frame
	var talked := await _talk_to(ui, player, "Stylist")
	assert_object(talked).override_failure_message("Could not talk to Stylist").is_not_null()
	if talked != null:
		var hair_btn := ui.find_child("HairStyle", true, false) as BaseButton
		assert_object(hair_btn).override_failure_message("Stylist missing HairStyle action").is_not_null()
		if hair_btn != null:
			hair_btn.emit_signal("pressed")
			await get_tree().process_frame
			await get_tree().process_frame
	assert_bool(ui.HairWindowOpen).override_failure_message("Hair window did not open").is_true()
	return [world, player, ui]

func test_stylist_hair_slots_use_vanilla_tint_selected_texture_and_hover_border() -> void:
	var holder: Array = await _open_hair_window()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	if not ui.HairWindowOpen:
		await Helper.dispose_world(self, world)
		return
	var panel := ui.find_child("HairStyleBack", true, false) as TextureRect
	assert_object(panel).override_failure_message("Missing HairStyleBack failed").is_not_null()
	if panel != null:
		assert_bool(panel.self_modulate.is_equal_approx(SLOT_BACK)).override_failure_message(
			"HairStyleBack modulate %s != %s" % [str(panel.self_modulate), str(SLOT_BACK)]).is_true()

	var selected_slot := -1
	for i in range(15):
		var slot := ui.find_child("HairSlot_%d" % i, true, false) as Button
		assert_object(slot).override_failure_message("Missing HairSlot_%d" % i).is_not_null()
		if slot == null:
			continue
		var back := slot.find_child("Back", true, false) as TextureRect
		var preview := slot.find_child("Preview", true, false) as TextureRect
		var hover := slot.find_child("HoverBorder", true, false) as NinePatchRect
		assert_object(back).override_failure_message("Missing slot Back %d" % i).is_not_null()
		assert_object(preview).override_failure_message("Missing slot Preview %d" % i).is_not_null()
		assert_object(hover).override_failure_message("Missing slot HoverBorder %d" % i).is_not_null()
		if back != null:
			assert_bool(back.self_modulate.is_equal_approx(SLOT_BACK)).override_failure_message(
				"slot %d back modulate %s != %s" % [i, str(back.self_modulate), str(SLOT_BACK)]).is_true()
			var style_id := int(ui.HairWindowStyleAt(i))
			var selected := style_id + 1 == int(ui.HairWindowSelectedStyle)
			if selected:
				selected_slot = i
			var expected_file := "Inventory_Back14.png" if selected else "Inventory_Back8.png"
			assert_str(str(back.texture.resource_path).get_file()).override_failure_message(
				"slot %d texture %s != %s" % [i, str(back.texture.resource_path), expected_file]).is_equal(expected_file)
		if preview != null:
			assert_bool(preview.position.is_equal_approx(Vector2(6, 4))).override_failure_message(
				"slot %d preview position %s != (6, 4)" % [i, str(preview.position)]).is_true()
		if hover != null:
			assert_bool(str(hover.texture.resource_path).ends_with("UI/PanelBorder.png")).is_true()
			assert_bool(hover.position.is_equal_approx(Vector2.ZERO)).override_failure_message(
				"slot %d hover position %s != (0,0)" % [i, str(hover.position)]).is_true()
			assert_bool(hover.size.is_equal_approx(Vector2(52, 52))).override_failure_message(
				"slot %d hover size %s != (52,52)" % [i, str(hover.size)]).is_true()
			assert_int(hover.patch_margin_left).is_equal(13)
			assert_int(hover.patch_margin_right).is_equal(13)
			assert_int(hover.patch_margin_top).is_equal(13)
			assert_int(hover.patch_margin_bottom).is_equal(13)
			assert_bool(hover.self_modulate.is_equal_approx(HOVER_GOLD)).override_failure_message(
				"slot %d hover modulate %s != %s" % [i, str(hover.self_modulate), str(HOVER_GOLD)]).is_true()
			assert_bool(hover.visible).is_false()
	assert_int(selected_slot).override_failure_message("No selected hair slot found").is_equal(0)

	var hover_slot := ui.find_child("HairSlot_3", true, false) as Button
	if hover_slot != null:
		var hover_border := hover_slot.find_child("HoverBorder", true, false) as NinePatchRect
		hover_slot.emit_signal("mouse_entered")
		assert_bool(hover_border.visible).is_true()
		hover_slot.emit_signal("mouse_exited")
		assert_bool(hover_border.visible).is_false()

	# Selecting slot 5 moves Inventory_Back14 from the old selected slot to slot 5.
	var slot5 := ui.find_child("HairSlot_5", true, false) as Button
	if slot5 != null:
		slot5.emit_signal("pressed")
		await get_tree().process_frame
		var back5 := slot5.find_child("Back", true, false) as TextureRect
		assert_str(str(back5.texture.resource_path).get_file()).is_equal("Inventory_Back14.png")
		assert_bool(back5.self_modulate.is_equal_approx(SLOT_BACK)).is_true()
		var old_selected := ui.find_child("HairSlot_%d" % selected_slot, true, false) as Button
		if old_selected != null:
			var old_back := old_selected.find_child("Back", true, false) as TextureRect
			assert_str(str(old_back.texture.resource_path).get_file()).is_equal("Inventory_Back8.png")
			assert_bool(old_back.self_modulate.is_equal_approx(SLOT_BACK)).is_true()
	await Helper.dispose_world(self, world)
