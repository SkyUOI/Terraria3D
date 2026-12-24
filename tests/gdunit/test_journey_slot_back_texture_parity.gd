extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for UI-CREATIVE-SLOT-CONTEXT-29-34-TEXTURES:
# Vanilla UICreativeItemGrid draws item slots with ItemSlot.Draw context 29 when fully
# researched (Inventory_Back18 tinted 53,69,127,255) or context 34 otherwise
# (Inventory_Back18 tinted (25,44,65,180) * 0.9).

func _spawn_world() -> Array:
	if DisplayServer.get_name() == "headless":
		get_tree().root.size = Vector2i(1280, 720)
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
			npc.set_physics_process(false)
	player.set_physics_process(false)
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _slot_bg(menu: Control, item_id: String) -> TextureRect:
	var slot := menu.find_child("ItemSlot_" + item_id, true, false) as Button
	assert_object(slot).override_failure_message("Missing creative item slot " + item_id).is_not_null()
	if slot == null:
		return null
	return slot.find_child("Bg", true, false) as TextureRect

func test_creative_slots_use_vanilla_back18_context_colors() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var ui: Node = world.get_node("MainGameUI")
	ui.ToggleJourneyMenu()
	await get_tree().process_frame
	await get_tree().process_frame
	var menu: Control = ui.JourneyPowersMenu
	menu.OpenCategory("research")
	await get_tree().process_frame
	menu.SetSearchText("Torch")
	await get_tree().process_frame
	await get_tree().process_frame

	var pending := Color(25.0 / 255.0, 44.0 / 255.0, 65.0 / 255.0, 180.0 / 255.0) * 0.9
	var done := Color(53.0 / 255.0, 69.0 / 255.0, 127.0 / 255.0, 1.0)
	assert_bool(menu.IsResearched("Torch")).is_false()
	var bg := _slot_bg(menu, "Torch")
	if bg != null:
		assert_str(str(bg.texture.resource_path)).override_failure_message(
			"Unresearched creative slot background texture").contains("Inventory_Back18.png")
		assert_bool(bg.modulate.is_equal_approx(pending)).override_failure_message(
			"Context 34 modulate %s != %s" % [str(bg.modulate), str(pending)]).is_true()

	# Fully researching switches the same slot to context 29 (fully researched color).
	assert_bool(menu.ResearchItem("Torch")).is_true()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(menu.IsResearched("Torch")).is_true()
	bg = _slot_bg(menu, "Torch")
	if bg != null:
		assert_str(str(bg.texture.resource_path)).override_failure_message(
			"Researched creative slot background texture").contains("Inventory_Back18.png")
		assert_bool(bg.modulate.is_equal_approx(done)).override_failure_message(
			"Context 29 modulate %s != %s" % [str(bg.modulate), str(done)]).is_true()

	# Duplication grid lists researched items and uses the fully researched background.
	menu.OpenCategory("duplication")
	await get_tree().process_frame
	await get_tree().process_frame
	bg = _slot_bg(menu, "Torch")
	if bg != null:
		assert_str(str(bg.texture.resource_path)).contains("Inventory_Back18.png")
		assert_bool(bg.modulate.is_equal_approx(done)).is_true()
	await Helper.dispose_world(self, world)
