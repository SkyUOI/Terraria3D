extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for WORLD-DOWNED-CLOWN-CLOTHIER-STOCK:
# Vanilla Chest.SetupShop case 5 Clothier adds ClownHat/ClownShirt/ClownPants (503-505)
# when NPC.downedClown is set, placed after FamiliarWig and before Blood Moon Mime.
# Killing a natural Blood Moon Clown (TypeId "Clown", not statue-spawned) records the flag.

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

func _close_ui(ui: Control) -> void:
	if ui.PlayerInventoryOpen or ui.IsTalking:
		ui.SetPlayerInventoryOpen(false)
	if ui.IsTalking:
		ui.HandleEscape()
	await get_tree().process_frame

func _open_clothier_shop(ui: Control, player: CharacterBody3D) -> bool:
	await _close_ui(ui)
	var far := player.global_position + Vector3(220.0, 0.0, 0.0)
	var clothier: Node = null
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if str(npc.TypeId) == "Clothier":
				clothier = npc
			else:
				npc.global_position = far
				npc.HomePosition = far
				npc.HasMovedIn = false
	if clothier == null:
		return false
	clothier.velocity = Vector3.ZERO
	if clothier.has_node("Ai"):
		clothier.get_node("Ai").set_physics_process(false)
	clothier.set_physics_process(false)
	clothier.global_position = player.global_position + Vector3(1.7, 0.0, -2.0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	player.SetThirdPersonView(false)
	var camera := get_tree().root.get_camera_3d()
	camera.look_at(clothier.global_position + Vector3.UP * 0.35)
	await get_tree().process_frame
	await get_tree().process_frame
	var center := get_tree().root.get_visible_rect().size * 0.5
	if not ui.TryTalkAt(center):
		return false
	var button = ui.find_child("Shop", true, false)
	if button == null or not button.is_visible_in_tree():
		return false
	button.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	return bool(ui.ShopOpen)

func _stock(ui: Control) -> Array:
	var result: Array = []
	for i in range(int(ui.ShopStockCount)):
		result.append(str(ui.ShopItemAt(i)))
	return result

func test_clothier_clown_stock_unlocks_after_clown_defeat() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	assert_bool(world.IsBossDefeated("Clown")).override_failure_message(
		"Clown should not be defeated initially").is_false()

	assert_bool(await _open_clothier_shop(ui, player)).override_failure_message(
		"Could not open Clothier shop").is_true()
	var before := _stock(ui)
	assert_bool(before.has("ClownHat") or before.has("ClownShirt") or before.has("ClownPants")).override_failure_message(
		"Clothier must not sell Clown outfit before Clown defeat: %s" % str(before)).is_false()
	assert_int(before.find("FamiliarWig")).is_greater_equal(0)
	await _close_ui(ui)

	# Spawn and defeat a Blood Moon Clown through the real death flow.
	world.SpawnManager.SpawnMinion("Clown", player.global_position + Vector3(0.0, 2.0, -5.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	var clown: Node = null
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and str(node.TypeId) == "Clown":
			clown = node
			break
	assert_object(clown).override_failure_message("Clown minion not spawned").is_not_null()
	if clown != null:
		clown.TakeDamage(9999999, Vector3.ZERO, 0.0, 0)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(world.IsBossDefeated("Clown")).override_failure_message(
		"Killing Clown must record downedClown flag").is_true()

	assert_bool(await _open_clothier_shop(ui, player)).override_failure_message(
		"Could not reopen Clothier shop").is_true()
	var after := _stock(ui)
	var iw := after.find("FamiliarWig")
	assert_int(iw).is_greater_equal(0)
	if iw >= 0:
		assert_str(str(after[iw + 1])).override_failure_message("Clothier order ClownHat").is_equal("ClownHat")
		assert_str(str(after[iw + 2])).override_failure_message("Clothier order ClownShirt").is_equal("ClownShirt")
		assert_str(str(after[iw + 3])).override_failure_message("Clothier order ClownPants").is_equal("ClownPants")
	await _close_ui(ui)
	await Helper.dispose_world(self, world)
