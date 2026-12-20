extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-TOWN-PARTYGIRL-MUSIC-SWAP-BATCH:
# - PartyGirl dialog exposes GameUI.Music action beside Shop.
# - Clicking toggles session swap state, shows one of Town.PartyGirlSpecialText.Music1..3,
#   pauses DayCycle regular AudioStreamPlayers and selects Otherworld day track Music_63.ogg /
#   night track Music_64.ogg based on current day/night/underground state; toggling off unpauses
#   regular players and clears the swap track.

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

func _daycycle_players(world: Node) -> Array:
	var out := []
	for child in world.DayCycleNode.get_children():
		if child is AudioStreamPlayer:
			out.append(child)
	return out

func test_partygirl_music_action_toggles_otherworld_tracks_and_pauses_regular_music() -> void:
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
	assert_bool(ui.IsTalking).is_true()
	assert_str(str(ui.find_child("Speech", true, false).text)).is_equal(
		_tr("Main.Terraria3D.Town.PartyGirlGreeting"))
	assert_object(ui.find_child("Shop", true, false)).is_not_null()
	var music_btn = ui.find_child("Music", true, false)
	var music_label := _tr("Main.GameUI.Music")
	assert_bool(music_label != "Main.GameUI.Music" and not music_label.is_empty()).is_true()
	assert_object(music_btn).override_failure_message("PartyGirl missing Music action").is_not_null()
	if music_btn != null:
		assert_bool(music_btn.is_visible_in_tree()).is_true()
		assert_str(str(music_btn.text)).is_equal(music_label)
	assert_bool(world.find_child("MusicSwapController", true, false) == null).is_true()

	var music_lines: Array = []
	for i in range(1, 4):
		music_lines.append(_tr("Town.PartyGirlSpecialText.Music%d" % i))

	# Day toggle: swaps to Otherworld Day (MusicID 63) and pauses regular players.
	assert_bool(await _press_button(ui, "Music")).is_true()
	assert_bool(music_lines.has(str(ui.find_child("Speech", true, false).text))).override_failure_message(
		"PartyGirl Music action should show a Music1..3 line").is_true()
	var controller = world.find_child("MusicSwapController", true, false)
	assert_object(controller).override_failure_message("Missing MusicSwapController child").is_not_null()
	if controller == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(bool(controller.SwapActive)).is_true()
	assert_str(str(controller.SelectedSwapTrack)).is_equal("Music_63.ogg")
	assert_bool(bool(controller.RegularTracksPaused)).is_true()
	var regular := _daycycle_players(world)
	assert_bool(regular.size() >= 2).is_true()
	assert_int(int(controller.RegularPlayerCount)).is_equal(regular.size())
	for p in regular:
		if str(p.name) not in ["SwapDay", "SwapNight"]:
			assert_bool(absf(float(p.volume_linear)) < 0.0001).override_failure_message(
				"Regular DayCycle music volume should be muted while swap active").is_true()

	# Night: controller switches to Otherworld Night (MusicID 64) while regular stays paused.
	world.DayCycleNode.SetMinutes(60.0)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_str(str(controller.SelectedSwapTrack)).is_equal("Music_64.ogg")
	assert_bool(bool(controller.RegularTracksPaused)).is_true()

	# Second toggle: swap off, regular players unpause and selected track clears.
	assert_bool(await _press_button(ui, "Music")).is_true()
	assert_bool(music_lines.has(str(ui.find_child("Speech", true, false).text))).is_true()
	assert_bool(bool(controller.SwapActive)).is_false()
	assert_str(str(controller.SelectedSwapTrack)).is_equal("")
	assert_bool(bool(controller.RegularTracksPaused)).override_failure_message(
		"Regular DayCycle music should resume when swap is off").is_false()

	await _close_ui(ui)
	await Helper.dispose_world(self, world)
