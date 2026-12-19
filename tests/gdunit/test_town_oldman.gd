extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-TOWN-OLDMAN-CURSE-DUNGEON-BATCH:
# - Vanilla Old Man (NPC 37): NPC_37 21-frame sprite, Portrait_OldMan, NPCs.NPCName.OldMan,
#   localized greeting, day dialog without Curse action, night Curse action (UI 50 localized)
#   that spawns Skeletron and closes the dialog; Old Man is removed once Skeletron is defeated.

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

func test_oldman_sprite_portrait_name_and_day_dialog_without_curse() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	await _close_ui(ui)
	var npc := _find_npc("OldMan")
	assert_object(npc).override_failure_message("Missing OldMan NPC").is_not_null()
	if npc == null:
		await Helper.dispose_world(self, world)
		return
	var expected_name := _tr("NPCs.NPCName.OldMan")
	assert_bool(expected_name != "" and expected_name != "NPCs.NPCName.OldMan").override_failure_message(
		"NPCs.NPCName.OldMan is not localized").is_true()
	assert_str(str(npc.GivenName)).override_failure_message("OldMan should use NPCs.NPCName.OldMan").is_equal(expected_name)
	var sprite = npc.get_node("Hd2dSprite")
	assert_str(str(sprite.SpriteName)).override_failure_message("OldMan sprite mismatch").is_equal("NPC_37")
	assert_int(int(sprite.TotalFrames)).override_failure_message("OldMan frame count mismatch").is_equal(21)
	for asset_path in [
		"res://resources/images/NPC_37.png",
		"res://resources/images/TownNPCs/Portraits/Portrait_OldMan.png",
	]:
		assert_object(load(asset_path)).override_failure_message("Missing asset " + asset_path).is_not_null()
	_park_all_npcs_far(player)
	await _close_ui(ui)
	var talked := await _talk_to(ui, player, "OldMan")
	assert_object(talked).override_failure_message("Could not talk to OldMan").is_not_null()
	if talked == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(ui.IsTalking).is_true()
	assert_str(str(ui.find_child("NpcName", true, false).text)).is_equal(expected_name)
	var portrait = ui.find_child("Portrait", true, false)
	assert_object(portrait.texture).override_failure_message("OldMan missing portrait").is_not_null()
	if portrait.texture != null:
		assert_str(portrait.texture.resource_path.get_file()).is_equal("Portrait_OldMan.png")
	var greeting := str(ui.find_child("Speech", true, false).text)
	var raw_greeting := _tr("Main.Terraria3D.Town.OldManGreeting")
	assert_bool(not greeting.is_empty() and greeting == raw_greeting and greeting != "Main.Terraria3D.Town.OldManGreeting").override_failure_message(
		"OldMan greeting not localized (got %s)" % greeting).is_true()
	var shop_btn = ui.find_child("Shop", true, false)
	assert_bool(shop_btn == null or not shop_btn.is_visible_in_tree()).override_failure_message(
		"OldMan must not expose a Shop action").is_true()
	var curse_btn = ui.find_child("Curse", true, false)
	assert_bool(curse_btn == null or not curse_btn.is_visible_in_tree()).override_failure_message(
		"OldMan Curse action must only appear at night").is_true()
	var mood_btn = ui.find_child("Mood", true, false)
	assert_object(mood_btn).override_failure_message("OldMan missing Mood action").is_not_null()
	if mood_btn != null:
		mood_btn.emit_signal("pressed")
		await get_tree().process_frame
		var mood_text := str(ui.find_child("Speech", true, false).text)
		assert_bool(not mood_text.is_empty() and not mood_text.contains("TownNPCMood") and not mood_text.begins_with("Town.")).override_failure_message(
			"OldMan mood line not localized (got %s)" % mood_text).is_true()
	await Helper.dispose_world(self, world)

func test_oldman_night_curse_spawns_skeletron_and_defeat_removes_oldman() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	world.DayCycleNode.SetMinutes(60.0)
	await get_tree().process_frame
	_park_all_npcs_far(player)
	await _close_ui(ui)
	var npc := await _talk_to(ui, player, "OldMan")
	assert_object(npc).override_failure_message("Could not talk to OldMan at night").is_not_null()
	if npc == null:
		await Helper.dispose_world(self, world)
		return
	var curse_btn = ui.find_child("Curse", true, false)
	assert_object(curse_btn).override_failure_message("OldMan missing Curse action at night").is_not_null()
	if curse_btn != null:
		assert_bool(curse_btn.is_visible_in_tree()).override_failure_message("OldMan Curse not visible at night").is_true()
		var expected_curse := _tr("Legacy.LegacyInterface.50")
		assert_bool(expected_curse != "" and expected_curse != "Legacy.LegacyInterface.50").override_failure_message(
			"Legacy.LegacyInterface.50 not localized").is_true()
		assert_str(str(curse_btn.text)).override_failure_message("Curse button label mismatch").is_equal(expected_curse)
		curse_btn.emit_signal("pressed")
		await get_tree().process_frame
		await get_tree().process_frame
	assert_bool(ui.IsTalking).override_failure_message("Curse should close the Old Man dialog").is_false()
	var found_skeletron := false
	for boss in get_tree().get_nodes_in_group("boss"):
		if is_instance_valid(boss) and str(boss.TypeId) == "Skeletron":
			found_skeletron = true
	assert_bool(found_skeletron).override_failure_message("Old Man Curse did not spawn Skeletron").is_true()
	# Once Skeletron is defeated the Old Man vanishes like vanilla NPC 37.
	world.MarkBossDefeated("Skeletron")
	await get_tree().process_frame
	if is_instance_valid(npc):
		npc.set_physics_process(true)
	await get_tree().physics_frame
	await get_tree().physics_frame
	await get_tree().process_frame
	assert_object(_find_npc("OldMan")).override_failure_message("OldMan should vanish after Skeletron defeat").is_null()
	await Helper.dispose_world(self, world)
