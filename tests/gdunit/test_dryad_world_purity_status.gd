extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-TOWN-DRYAD-WORLD-PURITY-STATUS-BATCH:
# - Vanilla NPCInteractions.DryadPurification: Dryad non-cola dialog exposes Status
#   (Legacy.LegacyInterface.49) and clicking it shows Lang.GetDryadWorldStatusDialog text
#   built from the deterministic finite macro-world purity survey.
# - Holding Joja Cola replaces Status with the Stardew Purify action; carrying it unselected
#   keeps Status and shows PlayerHasColaButIsNotHoldingIt.
# - Override hook verifies exact balanced and entirely-pure formatted branches in the real UI.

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

func _fmt(key: String, args: Array) -> String:
	return _tr(key).format(args)

func _press_button(ui: Control, name: String) -> bool:
	var button = ui.find_child(name, true, false)
	if button == null or not button.is_visible_in_tree():
		return false
	button.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	return true

func test_dryad_status_dialog_survey_override_and_cola_mutex() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	_park_all_npcs_far(player)
	player.ClearMainInventory()
	player.SelectHotbarSlot(0)
	await _close_ui(ui)

	var talked := await _talk_to(ui, player, "Dryad")
	assert_object(talked).override_failure_message("Could not talk to Dryad").is_not_null()
	if talked == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(ui.IsTalking).is_true()
	assert_str(str(ui.find_child("Speech", true, false).text)).is_equal(
		_tr("Main.Terraria3D.Town.DryadGreeting"))
	var status_btn = ui.find_child("Status", true, false)
	var status_label := _tr("Legacy.LegacyInterface.49")
	assert_bool(status_label != "Legacy.LegacyInterface.49" and not status_label.is_empty()).is_true()
	assert_object(status_btn).override_failure_message("Dryad missing vanilla Status action").is_not_null()
	if status_btn != null:
		assert_bool(status_btn.is_visible_in_tree()).is_true()
		assert_str(str(status_btn.text)).is_equal(status_label)
	var purify_btn = ui.find_child("Purify", true, false)
	assert_bool(purify_btn == null or not purify_btn.is_visible_in_tree()).override_failure_message(
		"Dryad must not show Stardew Purify without selected Joja Cola").is_true()

	# Real deterministic macro-world survey snapshot through the actual UI button.
	assert_bool(await _press_button(ui, "Status")).is_true()
	var speech_after_real := str(ui.find_child("Speech", true, false).text)
	var expected_real := str(ui.GetDryadWorldStatusDialogForTest())
	assert_bool(not expected_real.is_empty()).is_true()
	assert_str(speech_after_real).override_failure_message(
		"Dryad Status should show Lang.GetDryadWorldStatusDialog text").is_equal(expected_real)
	assert_bool(speech_after_real.contains(str(world.WorldName))).override_failure_message(
		"World status must include the world name: " + speech_after_real).is_true()
	assert_bool(not speech_after_real.contains("Town.DryadSpecialText")).is_true()
	var any_description := false
	for desc in ["WorldDescriptionBalanced", "WorldDescriptionFairyTale", "WorldDescriptionGrim", "WorldDescriptionWork", "WorldDescriptionClose"]:
		if speech_after_real.contains(_tr("Town.DryadSpecialText." + desc)):
			any_description = true
	assert_bool(any_description).override_failure_message(
		"World status missing a vanilla description clause: " + speech_after_real).is_true()
	# Survey snapshot is cached and deterministic across repeated clicks.
	assert_bool(await _press_button(ui, "Status")).is_true()
	assert_str(str(ui.find_child("Speech", true, false).text)).is_equal(speech_after_real)

	# Override a balanced hallow+corrupt world and verify exact formatted branch.
	ui.SetDryadWorldPurityOverrideForTest(10, 12, 0)
	assert_bool(await _press_button(ui, "Status")).is_true()
	var balanced_expected := "%s %s" % [
		_fmt("Town.DryadSpecialText.WorldStatusHallowCorrupt", [str(world.WorldName), 10, 12]),
		_tr("Town.DryadSpecialText.WorldDescriptionBalanced")]
	assert_str(str(ui.find_child("Speech", true, false).text)).override_failure_message(
		"Balanced override status mismatch").is_equal(balanced_expected)

	# Override an entirely pure world: early-return pure line without description.
	ui.SetDryadWorldPurityOverrideForTest(0, 0, 0)
	assert_bool(await _press_button(ui, "Status")).is_true()
	var pure_expected := _fmt("Town.DryadSpecialText.WorldStatusPure", [str(world.WorldName)])
	assert_str(str(ui.find_child("Speech", true, false).text)).override_failure_message(
		"Pure override status mismatch").is_equal(pure_expected)
	ui.ClearDryadWorldPurityOverrideForTest()

	# Holding Joja Cola selects the Stardew Purify interaction and hides Status.
	await _close_ui(ui)
	player.GiveItem("JojaCola", 2)
	player.SelectHotbarSlot(0)
	talked = await _talk_to(ui, player, "Dryad")
	assert_object(talked).is_not_null()
	if talked == null:
		await Helper.dispose_world(self, world)
		return
	assert_str(str(ui.find_child("Speech", true, false).text)).is_equal(
		_tr("Game.StardewTalk.PlayerHasColaAndIsHoldingIt"))
	purify_btn = ui.find_child("Purify", true, false)
	status_btn = ui.find_child("Status", true, false)
	assert_object(purify_btn).override_failure_message("Missing Stardew Purify while holding Joja Cola").is_not_null()
	assert_bool(purify_btn != null and purify_btn.is_visible_in_tree()).is_true()
	assert_bool(status_btn == null or not status_btn.is_visible_in_tree()).override_failure_message(
		"Holding Joja Cola must hide the vanilla Status action").is_true()

	# Carrying Joja Cola unselected keeps Status and shows the carrying-cola line.
	await _close_ui(ui)
	player.GiveItem("DirtBlock", 5)
	player.SelectHotbarSlot(1)
	talked = await _talk_to(ui, player, "Dryad")
	assert_object(talked).is_not_null()
	if talked == null:
		await Helper.dispose_world(self, world)
		return
	assert_str(str(ui.find_child("Speech", true, false).text)).is_equal(
		_tr("Game.StardewTalk.PlayerHasColaButIsNotHoldingIt"))
	status_btn = ui.find_child("Status", true, false)
	purify_btn = ui.find_child("Purify", true, false)
	assert_object(status_btn).override_failure_message(
		"Dryad should keep Status while carrying Joja Cola unselected").is_not_null()
	assert_bool(status_btn != null and status_btn.is_visible_in_tree()).is_true()
	assert_bool(purify_btn == null or not purify_btn.is_visible_in_tree()).is_true()

	ui.ClearDryadWorldPurityOverrideForTest()
	await _close_ui(ui)
	player.ClearMainInventory()
	await Helper.dispose_world(self, world)
