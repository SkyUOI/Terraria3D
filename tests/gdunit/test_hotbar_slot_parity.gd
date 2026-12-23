extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for UI-HOTBAR-SLOT-VANILLA-PARITY:
# Vanilla Main.GUIHotbarDrawInner / ItemSlot.Draw context 13:
# - scale moves 0.05/tick toward 1 selected / 0.75 unselected
# - y = int(20 + 22*(1-scale)), x increments int(52*scale)+4 from 20
# - selected bg Inventory_Back14 White; unselected Inventory_Back (200,200,200,200)
# - lightColor alpha = int(75 + 150*scale) applies to icon, key number, stack count.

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

func _assert_near(actual: float, expected: float, message: String, eps: float = 0.01) -> void:
	assert_bool(absf(actual - expected) <= eps).override_failure_message(
		"%s: expected %.4f got %.4f" % [message, expected, actual]).is_true()

func _assert_vec(actual: Vector2, expected: Vector2, message: String, eps: float = 0.01) -> void:
	assert_bool(actual.distance_to(expected) <= eps).override_failure_message(
		"%s: expected %s got %s" % [message, str(expected), str(actual)]).is_true()

func _slot(ui: Control, index: int) -> Control:
	var slot := ui.find_child("InvSlot_%d" % index, true, false) as Control
	assert_object(slot).override_failure_message("Missing InvSlot_%d" % index).is_not_null()
	return slot

func _bg_path(slot: Control) -> String:
	var bg := slot.find_child("Bg", true, false) as TextureRect
	return str(bg.texture.resource_path) if bg != null and bg.texture != null else ""

func test_closed_hotbar_scale_position_background_and_light_alpha() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	ui.SetPlayerInventoryOpen(false)
	player.ClearMainInventory()
	player.SelectHotbarSlot(0)
	player.GiveItem("Wood", 250)
	player.GiveItem("Torch", 5)
	player.GiveItem("Acorn", 99)
	ui.RefreshAllHud()
	# Let the 0.05/tick hotbar animation settle to 1.0 for selected slot 0.
	for _i in range(40):
		await get_tree().process_frame
	ui.RefreshAllHud()
	await get_tree().process_frame

	# Selected slot 0: side 52, origin (20,20), Inventory_Back14 White, light alpha 225/255.
	var s0 := _slot(ui, 0)
	_assert_vec(s0.size, Vector2(52, 52), "s0.size")
	_assert_vec(s0.position, Vector2(20, 20), "s0.position")
	assert_bool(_bg_path(s0).ends_with("Inventory_Back14.png")).override_failure_message(
		"selected hotbar bg path: " + _bg_path(s0)).is_true()
	var bg0 := s0.find_child("Bg", true, false) as TextureRect
	assert_bool(bg0.modulate.is_equal_approx(Color.WHITE)).override_failure_message(
		"selected bg must be white: %s" % str(bg0.modulate)).is_true()
	_assert_near(s0.find_child("Icon", true, false).modulate.a, 225.0 / 255.0, "selected icon alpha")
	_assert_near(s0.find_child("KeyNum", true, false).modulate.a, 225.0 / 255.0, "selected key alpha")
	_assert_near(s0.find_child("Amount", true, false).modulate.a, 225.0 / 255.0, "selected amount alpha")

	# Unselected slot 1: origin (76,25), side 39, Inventory_Back (200,200,200,200), alpha 187/255.
	var s1 := _slot(ui, 1)
	_assert_vec(s1.size, Vector2(39, 39), "s1.size")
	_assert_vec(s1.position, Vector2(76, 25), "s1.position")
	assert_bool(_bg_path(s1).ends_with("Inventory_Back.png")).override_failure_message(
		"unselected hotbar bg path: " + _bg_path(s1)).is_true()
	var bg1 := s1.find_child("Bg", true, false) as TextureRect
	var unselected_bg := Color(200.0 / 255.0, 200.0 / 255.0, 200.0 / 255.0, 200.0 / 255.0)
	assert_bool(bg1.modulate.is_equal_approx(unselected_bg)).override_failure_message(
		"unselected bg %s != %s" % [str(bg1.modulate), str(unselected_bg)]).is_true()
	_assert_near(s1.find_child("Icon", true, false).modulate.a, 187.0 / 255.0, "unselected icon alpha")
	_assert_near(s1.find_child("KeyNum", true, false).modulate.a, 187.0 / 255.0, "unselected key alpha")
	_assert_near(s1.find_child("Amount", true, false).modulate.a, 187.0 / 255.0, "unselected amount alpha")

	# Empty slot 5 ghost uses 0.36 * light alpha; x = 76 + 43 + 43 + 43 + 43 = 248.
	var s5 := _slot(ui, 5)
	_assert_vec(s5.size, Vector2(39, 39), "s5.size")
	_assert_vec(s5.position, Vector2(248, 25), "s5.position")
	_assert_near(s5.find_child("Icon", true, false).modulate.a, 0.36 * 187.0 / 255.0, "empty ghost alpha")
	_assert_near(s5.find_child("KeyNum", true, false).modulate.a, 187.0 / 255.0, "empty key alpha")

	# One deterministic tick after selecting slot 1: 0->0.95, 1->0.80.
	player.SelectHotbarSlot(1)
	ui.StepHotbarAnimationForTest(1.0 / 60.0)
	_assert_vec(s0.size, Vector2(52.0 * 0.95, 52.0 * 0.95), "s0.size")
	_assert_vec(s0.position, Vector2(20, 21), "s0.position")
	assert_bool(_bg_path(s0).ends_with("Inventory_Back.png")).is_true()
	_assert_near(s0.find_child("Icon", true, false).modulate.a, 217.0 / 255.0, "mid-animation selected icon alpha")
	_assert_vec(s1.size, Vector2(52.0 * 0.80, 52.0 * 0.80), "s1.size")
	# x for slot 1 after slot 0 at 0.95: 20 + int(52*0.95)+4 = 20 + 49 + 4 = 73.
	_assert_vec(s1.position, Vector2(73, 24), "s1.position")
	assert_bool(_bg_path(s1).ends_with("Inventory_Back14.png")).is_true()
	_assert_near(s1.find_child("Icon", true, false).modulate.a, 195.0 / 255.0, "mid-animation new selected icon alpha")
	# slot 0 advances x for slot 1 using truncated side 49, and slot 1 advances 41+4=45 -> slot2 at 118.
	var s2 := _slot(ui, 2)
	_assert_vec(s2.position, Vector2(118, 25), "s2.position")

	# Finish the animation and restore slot 0 selected.
	for _i in range(10):
		ui.StepHotbarAnimationForTest(1.0 / 60.0)
	player.SelectHotbarSlot(0)
	ui.RefreshAllHud()
	for _i in range(40):
		await get_tree().process_frame
	await Helper.dispose_world(self, world)
