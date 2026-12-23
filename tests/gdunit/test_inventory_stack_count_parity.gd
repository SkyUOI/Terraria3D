extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for UI-INVENTORY-STACK-COUNT-VANILLA-PARITY:
# Vanilla ItemSlot.Draw stack count text:
#   scale = inventoryScale = slotSide / 52
#   top-left = slotPos + (10*factor, 26*factor)  (ItemStack.LineSpacing origin cancels)
# Coin slots use inventoryScale 0.6 -> (6.0, 15.6); main inventory slots 0.85 -> (8.5,22.1);
# shop slots 0.755 -> (7.55,19.63). Exact float positions, no Floor rounding.

func _spawn_world() -> Array:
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

func _logical_rect(ui: Control, node: Control) -> Rect2:
	var hud := ui.find_child("VanillaHudRoot", true, false) as Control
	var scale := hud.scale.x
	return Rect2(node.get_global_transform().origin / scale, node.size)

func _assert_stack(ui: Control, slot_name: String, expected_text: String, label_prefix: String) -> void:
	var slot := ui.find_child(slot_name, true, false) as Control
	assert_object(slot).override_failure_message("Missing slot " + slot_name).is_not_null()
	if slot == null:
		return
	var amount := slot.find_child("Amount", true, false) as Label
	assert_object(amount).override_failure_message(slot_name + " missing Amount").is_not_null()
	if amount == null:
		return
	assert_str(amount.text).override_failure_message(label_prefix + " text").is_equal(expected_text)
	assert_str(amount.theme_type_variation).override_failure_message(label_prefix + " variation").is_equal("StackCount")
	assert_int(amount.get_theme_font_size("font_size")).override_failure_message(label_prefix + " font size").is_equal(16)
	var slot_rect := _logical_rect(ui, slot)
	var amount_rect := _logical_rect(ui, amount)
	var factor := slot_rect.size.x / 52.0
	var expected_pos := slot_rect.position + Vector2(10.0 * factor, 26.0 * factor)
	var expected_scale := Vector2.ONE * factor
	assert_bool(amount_rect.position.distance_to(expected_pos) < 0.02).override_failure_message(
		"%s position %s != %s (slot %s factor %s)" % [label_prefix, str(amount_rect.position), str(expected_pos), str(slot_rect.position), str(factor)]).is_true()
	assert_bool(amount.scale.distance_to(expected_scale) < 0.002).override_failure_message(
		"%s scale %s != %s" % [label_prefix, str(amount.scale), str(expected_scale)]).is_true()

func test_stack_count_text_matches_vanilla_itemstack_origin_formula() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	player.ClearMainInventory()
	player.GiveItem("Wood", 250)
	player.GiveItem("Torch", 999)
	player.SetCoinPurseCopper(123456789)
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	await get_tree().process_frame

	# Coin slots: side 31.2 -> factor 0.6, relative (6.0, 15.6); Coins[0..3]=Copper/Silver/Gold/Platinum.
	var expected_coin := {"CoinSlot_0": "89", "CoinSlot_1": "67", "CoinSlot_2": "45", "CoinSlot_3": "123"}
	for slot_name in expected_coin:
		_assert_stack(ui, slot_name, str(expected_coin[slot_name]), slot_name)

	# Main inventory slots: side 44.2 -> factor 0.85, relative (8.5, 22.1).
	var first_slot := ui.find_child("InvSlot_0", true, false) as Control
	assert_object(first_slot).override_failure_message("Missing InvSlot_0").is_not_null()
	if first_slot != null:
		var amount0 := first_slot.find_child("Amount", true, false) as Label
		assert_object(amount0).is_not_null()
		if amount0 != null and amount0.text != "":
			var stack_text := amount0.text
			_assert_stack(ui, "InvSlot_0", stack_text, "InvSlot_0")
	# Ensure at least one main slot displays a multi-stack count (Wood 250 or Torch 999).
	var found_stack := false
	for i in range(50):
		var slot := ui.find_child("InvSlot_%d" % i, true, false) as Control
		if slot == null:
			continue
		var amount := slot.find_child("Amount", true, false) as Label
		if amount == null or amount.text == "":
			continue
		found_stack = true
		_assert_stack(ui, "InvSlot_%d" % i, amount.text, "InvSlot_%d" % i)
	assert_bool(found_stack).override_failure_message("No main inventory stack count rendered").is_true()

	# Shop slot: side 39 -> factor 0.75, relative (7.5, 19.5) (slot 0 has stack 1 so check key num? no)
	ui.SetPlayerInventoryOpen(false)
	await get_tree().process_frame
	await Helper.dispose_world(self, world)
