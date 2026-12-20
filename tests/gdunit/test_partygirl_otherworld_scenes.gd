extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-TOWN-PARTYGIRL-OTHERWORLD-MUSIC-SCENES-BATCH:
# - Party Girl Music action activates session swapMusic and selects vanilla Otherworld cues:
#   day 63 -> night 64 -> surface rain 62 -> Blood Moon 79 -> Eclipse 79 -> underground 65 ->
#   Underworld 71 -> Plantera boss 85 -> back to day 63 after boss removal.
# - Regular DayCycle players stay paused/muted while swap is active, and toggle-off clears.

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
	world.DayCycleNode.BloodMoonActive = false
	world.DayCycleNode.RainActive = false
	world.DayCycleNode.BossActive = false
	world.DayCycleNode.CurrentDepth = 0
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	if bool(world.WorldEvents.IsBloodMoon):
		world.WorldEvents.EndBloodMoon()
	if bool(world.WorldEvents.IsSolarEclipse):
		world.WorldEvents.StopEclipse()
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
	await get_tree().process_frame
	return true

func _settle(_controller) -> void:
	for _i in range(3):
		await get_tree().process_frame

func test_partygirl_otherworld_scene_tracks_follow_world_state() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	_park_all_npcs_far(player)
	player.ClearMainInventory()
	player.SelectHotbarSlot(0)
	await _close_ui(ui)
	var talked := await _talk_to(ui, player, "PartyGirl")
	assert_object(talked).override_failure_message("Could not talk to PartyGirl").is_not_null()
	if talked == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(await _press_button(ui, "Music")).is_true()
	var controller = world.find_child("MusicSwapController", true, false)
	assert_object(controller).override_failure_message("Missing MusicSwapController child").is_not_null()
	if controller == null:
		await Helper.dispose_world(self, world)
		return
	await _settle(controller)
	assert_bool(bool(controller.SwapActive)).is_true()
	assert_str(str(controller.SelectedSwapTrack)).is_equal("Music_63.ogg")

	# Night forest -> Otherworld Night 64.
	world.DayCycleNode.SetMinutes(60.0)
	await _settle(controller)
	assert_str(str(controller.SelectedSwapTrack)).override_failure_message(
		"Night forest should use Otherworld Night 64").is_equal("Music_64.ogg")

	# Day + rain -> Otherworld Rain 62.
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.SetRain(true)
	await _settle(controller)
	assert_str(str(controller.SelectedSwapTrack)).override_failure_message(
		"Day rain forest should use Otherworld Rain 62").is_equal("Music_62.ogg")
	world.WorldEvents.SetRain(false)
	await _settle(controller)
	assert_str(str(controller.SelectedSwapTrack)).is_equal("Music_63.ogg")

	# Blood Moon -> Eerie 79 (StartBloodMoon moves clock to night 1220).
	world.WorldEvents.StartBloodMoon()
	await _settle(controller)
	assert_str(str(controller.SelectedSwapTrack)).override_failure_message(
		"Blood Moon should use Otherworld Eerie 79").is_equal("Music_79.ogg")
	assert_bool(bool(controller.RegularTracksPaused)).is_true()
	world.WorldEvents.EndBloodMoon()
	world.DayCycleNode.SetMinutes(600.0)
	await _settle(controller)
	assert_str(str(controller.SelectedSwapTrack)).is_equal("Music_63.ogg")

	# Solar Eclipse (surface daytime) -> Eerie 79.
	world.WorldEvents.HardmodeOverrideForTest = 1
	assert_bool(world.WorldEvents.StartEclipse()).is_true()
	await _settle(controller)
	assert_str(str(controller.SelectedSwapTrack)).override_failure_message(
		"Solar Eclipse should use Otherworld Eerie 79").is_equal("Music_79.ogg")
	world.WorldEvents.StopEclipse()
	world.WorldEvents.HardmodeOverrideForTest = -1
	await _settle(controller)
	assert_str(str(controller.SelectedSwapTrack)).is_equal("Music_63.ogg")

	# Underground -> 65; Underworld -> 71. Main updates DayCycle.CurrentDepth from the
	# player's voxel Y each frame, so move the player vertically (0.5 world units per voxel).
	var surface_pos := player.global_position
	player.global_position = surface_pos + Vector3.DOWN * 20.0
	await _settle(controller)
	assert_str(str(controller.SelectedSwapTrack)).override_failure_message(
		"Underground forest should use Otherworld Underground 65").is_equal("Music_65.ogg")
	player.global_position = surface_pos + Vector3.DOWN * 220.0
	await _settle(controller)
	assert_str(str(controller.SelectedSwapTrack)).override_failure_message(
		"Underworld should use Otherworld Underworld 71").is_equal("Music_71.ogg")
	player.global_position = surface_pos
	await _settle(controller)
	assert_str(str(controller.SelectedSwapTrack)).is_equal("Music_63.ogg")

	# Active Plantera boss -> 85; removes back to day track.
	var boss = world.SpawnManager.SpawnBossNearPlayer("Plantera")
	assert_object(boss).override_failure_message("Failed to spawn Plantera").is_not_null()
	if boss != null:
		boss.set_physics_process(false)
		await get_tree().process_frame
		await get_tree().process_frame
		assert_str(str(controller.SelectedSwapTrack)).override_failure_message(
			"Plantera boss should use Otherworld Plantera 85").is_equal("Music_85.ogg")
		boss.queue_free()
		world.DayCycleNode.BossActive = false
		await get_tree().process_frame
		await get_tree().process_frame
		assert_str(str(controller.SelectedSwapTrack)).override_failure_message(
			"Removing boss should restore Otherworld day track").is_equal("Music_63.ogg")

	# Reopen Party Girl dialog and toggle off: regular music resumes and selected track clears.
	await _close_ui(ui)
	var talked_again := await _talk_to(ui, player, "PartyGirl")
	assert_object(talked_again).override_failure_message("Could not reopen PartyGirl dialog").is_not_null()
	assert_bool(await _press_button(ui, "Music")).is_true()
	assert_bool(bool(controller.SwapActive)).is_false()
	assert_str(str(controller.SelectedSwapTrack)).is_equal("")
	assert_bool(bool(controller.RegularTracksPaused)).is_false()

	await _close_ui(ui)
	await Helper.dispose_world(self, world)
