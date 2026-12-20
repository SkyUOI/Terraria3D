extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-TOWN-TAVERNKEEP-HELP-REWARD-BATCH:
# - First Tavernkeep Help grants 10 Defender Medals and shows Town.BartenderSpecialText.FirstHelp
#   (vanilla Lang.BartenderHelpText bartenderQuestLog == 0 branch), persisted in
#   bartender_help.json so the gift is one-time.
# - Subsequent help clicks cycle all 11 vanilla Town.BartenderHelpText.Help_1..11 lines
#   without granting further medals.

func _help_state_path() -> String:
	return ProjectSettings.globalize_path("user://Worlds/Test/bartender_help.json")

func _spawn_world() -> Array:
	for path in [ProjectSettings.globalize_path("user://Worlds/Test/world_state.json"), _help_state_path()]:
		if FileAccess.file_exists(path):
			DirAccess.remove_absolute(path)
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

func _close_ui(ui: Control) -> void:
	if ui.PylonMenuOpen:
		ui.ClosePylonPanel()
	if ui.PlayerInventoryOpen or ui.IsTalking:
		ui.SetPlayerInventoryOpen(false)
	if ui.IsTalking:
		ui.HandleEscape()
	await get_tree().process_frame

func _find_npc(type_id: String) -> Node:
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc) and str(npc.TypeId) == type_id:
			return npc
	return null

func _talk_to(ui: Control, player: CharacterBody3D, type_id: String) -> Node:
	var npc := _find_npc(type_id)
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
	var center := get_tree().root.get_visible_rect().size * 0.5
	if not ui.TryTalkAt(center):
		return null
	return npc

func _tr(key: String) -> String:
	return str(TranslationServer.translate(key))

func _press_button(ui: Control, name: String) -> bool:
	var button = ui.find_child(name, true, false)
	if button == null or not button.is_visible_in_tree():
		return false
	button.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	return true

func test_tavernkeep_help_first_gift_and_11_line_cycle() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	assert_bool(_tr("Town.BartenderSpecialText.FirstHelp") != "Town.BartenderSpecialText.FirstHelp").is_true()
	world.MarkBossDefeated("BrainOfCthulhu")
	world.TrySpawnTavernkeep()
	await get_tree().process_frame
	await get_tree().physics_frame
	var tavern := _find_npc("Tavernkeep")
	assert_object(tavern).override_failure_message("Tavernkeep did not spawn after Brain of Cthulhu").is_not_null()
	if tavern == null:
		await Helper.dispose_world(self, world)
		return
	_park_all_npcs_far(player)
	player.ClearMainInventory()
	await _close_ui(ui)
	var talked := await _talk_to(ui, player, "Tavernkeep")
	assert_object(talked).override_failure_message("Could not talk to Tavernkeep").is_not_null()
	if talked == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(ui.IsTalking).is_true()
	assert_object(ui.find_child("Shop", true, false)).is_not_null()
	assert_object(ui.find_child("Help", true, false)).is_not_null()
	assert_int(int(player.CountInventoryItem("DefenderMedal"))).is_equal(0)

	assert_bool(await _press_button(ui, "Help")).is_true()
	assert_str(str(ui.find_child("Speech", true, false).text)).override_failure_message(
		"First Tavernkeep Help should show vanilla FirstHelp text").is_equal(
		_tr("Town.BartenderSpecialText.FirstHelp"))
	assert_int(int(player.CountInventoryItem("DefenderMedal"))).override_failure_message(
		"First Tavernkeep Help should grant 10 Defender Medals").is_equal(10)
	assert_bool(FileAccess.file_exists(_help_state_path())).override_failure_message(
		"bartender_help.json should persist the one-time gift").is_true()

	for i in range(11):
		var key := "Town.BartenderHelpText.Help_%d" % (i % 11 + 1)
		assert_bool(await _press_button(ui, "Help")).is_true()
		assert_str(str(ui.find_child("Speech", true, false).text)).override_failure_message(
			"Tavernkeep Help click %d should show %s" % [i + 1, key]).is_equal(_tr(key))
		assert_int(int(player.CountInventoryItem("DefenderMedal"))).is_equal(10)
	# 12th post-gift click wraps from Help_11 to Help_1.
	assert_bool(await _press_button(ui, "Help")).is_true()
	assert_str(str(ui.find_child("Speech", true, false).text)).is_equal(_tr("Town.BartenderHelpText.Help_1"))
	assert_int(int(player.CountInventoryItem("DefenderMedal"))).is_equal(10)

	await _close_ui(ui)
	await Helper.dispose_world(self, world)
	var state_path := _help_state_path()
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
