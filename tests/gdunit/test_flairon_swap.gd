extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ITEM-STUB-FLAIRON-FLAIROON-SWAP:
# Vanilla HasItemSwap pair Flairon (2611 Flairoon) <-> FlaironFlail (5526 Flairon):
# right-click selected item in world or the slot in inventory swaps forms while keeping
# stack/prefix; both are damage 66 flails; Flairon shoots Projectile 404.

var world: Node
var player: CharacterBody3D
var ui: Control

func _spawn_world() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	world = Helper.spawn_world(self)
	get_tree().current_scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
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

func _right_click_slot(slot_name: String) -> void:
	var slot := ui.find_child(slot_name, true, false) as Control
	var pos := slot.get_global_rect().get_center()
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	get_tree().root.push_input(motion, true)
	for pressed in [true, false]:
		var ev := InputEventMouseButton.new()
		ev.position = pos
		ev.global_position = pos
		ev.button_index = MOUSE_BUTTON_RIGHT
		ev.pressed = pressed
		get_tree().root.push_input(ev, true)
	await get_tree().process_frame
	await get_tree().process_frame

func test_flairon_flail_alt_use_and_inventory_right_click_toggle() -> void:
	await _spawn_world()
	player.ClearMainInventory()
	player.GiveItem("FlaironFlail", 1)
	assert_bool(player.SelectItemById("FlaironFlail")).is_true()
	assert_str(player.SelectedItemIdForTest).is_equal("FlaironFlail")

	# World alternate-use right-click toggles selected FlaironFlail <-> Flairon.
	assert_bool(player.UseAlternateItem()).override_failure_message("UseAlternateItem should swap FlaironFlail").is_true()
	assert_str(player.SelectedItemIdForTest).is_equal("Flairon")
	assert_int(int(player.CountInventoryItem("Flairon"))).is_equal(1)
	assert_int(int(player.CountInventoryItem("FlaironFlail"))).is_equal(0)
	assert_bool(player.UseAlternateItem()).is_true()
	assert_str(player.SelectedItemIdForTest).is_equal("FlaironFlail")

	# Inventory right-click on a cursor-free slot toggles it without picking it up.
	player.ClearMainInventory()
	player.GiveItem("Flairon", 1)
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	ui.RefreshAllHud()
	await get_tree().process_frame
	await _right_click_slot("InvSlot_0")
	assert_int(int(player.CountInventoryItem("Flairon"))).is_equal(0)
	assert_int(int(player.CountInventoryItem("FlaironFlail"))).is_equal(1)
	await _right_click_slot("InvSlot_0")
	assert_int(int(player.CountInventoryItem("Flairon"))).is_equal(1)
	assert_int(int(player.CountInventoryItem("FlaironFlail"))).is_equal(0)
	ui.SetPlayerInventoryOpen(false)
	await get_tree().process_frame

	# Flairon uses the real Projectile_404 flail behaviour.
	player.ClearMainInventory()
	player.GiveItem("Flairon", 1)
	assert_bool(player.SelectItemById("Flairon")).is_true()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	assert_object(player.ActiveYoyo).override_failure_message("Flairon should spawn a flail projectile").is_not_null()
	if player.ActiveYoyo != null:
		assert_str(player.ActiveYoyo.SpriteName).override_failure_message("Flairon projectile sprite 404").is_equal("Projectile_404")
		assert_bool(player.ActiveYoyo.IsFlail).is_true()
		assert_bool(player.ActiveYoyo.SpawnBubblesOnHit).is_true()
		assert_bool(absf(player.ActiveYoyo.OutRange - 7.0) < 0.01).is_true()

	await Helper.dispose_world(self, world)
