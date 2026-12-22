extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for NPC-BOUND-RESCUE-CHAIN (vanilla NPC 105/106/123/354/376/589):
# - Authentic bound NPC sprites/frame counts, vanilla localized NPC names, hidden AI while bound.
# - Spawn conditions: Goblin after Goblin Army (downedGoblins) deep underground; Wizard in
#   Hardmode cavern; Mechanic after Skeletron at vanilla depth threshold; Webbed Stylist in
#   Spider Cave; Sleeping Angler on Ocean beach/water; Golfer Rescue in Underground Desert.
# - Right-click rescue transforms in place into 107/108/124/353/369/588, displays original
#   vanilla rescue dialogue (LegacyDialog 120/137/156, 315-318, 353-355, GolferSpecialText),
#   opens the town NPC's normal actions and persists savedGoblin/savedWizard/savedMech/
#   savedStylist/savedAngler/savedGolfer in world_state.json.

const BOUND_NPCS := [
	{
		"id": "BoundGoblin", "town": "GoblinTinkerer", "sprite": "NPC_105", "frames": 1,
		"target_sprite": "NPC_107", "target_frames": 25, "name": "GoblinTinkererNames.Grodax",
		"portrait": "Portrait_GoblinTinkerer.png",
		"dialogue": ["Legacy.LegacyDialog.120"],
		"actions": ["Shop", "Reforge"],
	},
	{
		"id": "BoundWizard", "town": "Wizard", "sprite": "NPC_106", "frames": 1,
		"target_sprite": "NPC_108", "target_frames": 23, "name": "WizardNames.Dalamar",
		"portrait": "Portrait_Wizard.png",
		"dialogue": ["Legacy.LegacyDialog.137"],
		"actions": ["Shop"],
	},
	{
		"id": "BoundMechanic", "town": "Mechanic", "sprite": "NPC_123", "frames": 1,
		"target_sprite": "NPC_124", "target_frames": 23, "name": "MechanicNames.Nancy",
		"portrait": "Portrait_Mechanic.png",
		"dialogue": ["Legacy.LegacyDialog.156"],
		"actions": ["Shop"],
	},
	{
		"id": "WebbedStylist", "town": "Stylist", "sprite": "NPC_354", "frames": 1,
		"target_sprite": "NPC_353", "target_frames": 23, "name": "StylistNames.Bri",
		"portrait": "Portrait_Stylist.png",
		"dialogue": [
			"Legacy.LegacyDialog.315", "Legacy.LegacyDialog.316",
			"Legacy.LegacyDialog.317", "Legacy.LegacyDialog.318",
		],
		"actions": ["Shop", "HairStyle"],
	},
	{
		"id": "SleepingAngler", "town": "Angler", "sprite": "NPC_376", "frames": 2,
		"target_sprite": "NPC_369", "target_frames": 23, "name": "AnglerNames.Bobby",
		"portrait": "Portrait_Angler.png",
		"dialogue": [
			"Legacy.LegacyDialog.353", "Legacy.LegacyDialog.354", "Legacy.LegacyDialog.355",
		],
		"actions": ["Quest"],
	},
	{
		"id": "GolferRescue", "town": "Golfer", "sprite": "NPC_589", "frames": 13,
		"target_sprite": "NPC_588", "target_frames": 25, "name": "GolferNames.Name_1",
		"portrait": "Portrait_Golfer.png",
		"dialogue": [
			"Town.GolferSpecialText.FirstMeeting1", "Town.GolferSpecialText.FirstMeeting2",
		],
		"actions": ["Shop"],
	},
]

func _state_path() -> String:
	return ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")

func _spawn_world(clear_state: bool = true) -> Array:
	if clear_state and FileAccess.file_exists(_state_path()):
		DirAccess.remove_absolute(_state_path())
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
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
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

func _bound_entries_by_id(type_id: String) -> Dictionary:
	for entry in BOUND_NPCS:
		if str(entry["id"]) == type_id:
			return entry
	return {}

func _find_npc(type_id: String) -> Node:
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc) and not npc.is_queued_for_deletion() and str(npc.TypeId) == type_id:
			return npc
	return null

func _count_npcs(type_id: String) -> int:
	var count := 0
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc) and not npc.is_queued_for_deletion() and str(npc.TypeId) == type_id:
			count += 1
	return count

func _close_ui(ui: Control) -> void:
	if ui.PylonMenuOpen:
		ui.ClosePylonPanel()
	if ui.PlayerInventoryOpen or ui.IsTalking:
		ui.SetPlayerInventoryOpen(false)
	if ui.IsTalking:
		ui.HandleEscape()
	await get_tree().process_frame

func _stage_for_talk(world: Node, player: CharacterBody3D, npc: Node) -> void:
	for other in get_tree().get_nodes_in_group("npc"):
		if other != npc and other.global_position.distance_to(player.global_position) < 9.0:
			other.global_position = player.global_position + Vector3(100.0, 0.0, 0.0)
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

func _tr(key: String) -> String:
	return str(TranslationServer.translate(key))

func test_bound_npc_registration_sprites_names_and_bound_state() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spawn_pos: Vector3 = world.Terrain.to_global(Vector3(0.5, 60.5, 0.5))
	for entry in BOUND_NPCS:
		var type_id := str(entry["id"])
		assert_bool(ResourceLoader.exists("res://resources/images/%s.png" % str(entry["sprite"]))).override_failure_message(
			"Missing authentic sprite " + str(entry["sprite"])).is_true()
		assert_bool(ResourceLoader.exists(
			"res://resources/images/TownNPCs/Portraits/%s" % str(entry["portrait"]))).override_failure_message(
			"Missing rescued portrait " + str(entry["portrait"])).is_true()
		assert_str(_tr("NPCs.NPCName." + type_id)).override_failure_message(
			"Missing vanilla NPCName key for " + type_id).is_not_equal("NPCs.NPCName." + type_id)

		var npc = world.SpawnBoundTownNpcAt(type_id, spawn_pos, true)
		assert_object(npc).override_failure_message("Failed to spawn " + type_id).is_not_null()
		if npc == null:
			continue
		npc.set_physics_process(false)
		assert_str(str(npc.TypeId)).is_equal(type_id)
		assert_bool(bool(npc.IsBoundTownNpc)).is_true()
		assert_str(str(npc.BoundRescueTargetTypeId)).is_equal(str(entry["town"]))
		assert_bool(npc.is_in_group("bound_town_npc")).is_true()
		assert_bool(bool(world.HasBoundTownNpc(type_id))).is_true()
		assert_bool(not npc.get_node("Ai").is_physics_processing()).override_failure_message(
			type_id + " must lie still with AI disabled until rescued").is_true()
		var sprite = npc.get_node("Hd2dSprite")
		assert_str(str(sprite.SpriteName)).override_failure_message(
			type_id + " sprite mismatch").is_equal(str(entry["sprite"]))
		assert_int(int(sprite.TotalFrames)).override_failure_message(
			type_id + " frame count mismatch").is_equal(int(entry["frames"]))
		var expected_name := _tr("NPCs.NPCName." + type_id)
		assert_str(str(npc.GivenName)).override_failure_message(
			type_id + " should use vanilla localized name").is_equal(expected_name)
		assert_bool(str(npc.GivenName) != type_id).is_true()
		# Vanilla localizations for the trapped names in both shipped base locales.
		var zh := load("res://resources/locales/zh-Hans.translation") as Translation
		var en := load("res://resources/locales/en-US.translation") as Translation
		assert_object(zh).is_not_null()
		assert_object(en).is_not_null()
		if zh != null and en != null:
			assert_str(zh.get_message("NPCs.NPCName." + type_id)).is_not_empty()
			assert_str(en.get_message("NPCs.NPCName." + type_id)).is_not_empty()
		npc.queue_free()
		await get_tree().process_frame
		await get_tree().physics_frame
	await Helper.dispose_world(self, world)

func test_bound_npc_spawn_conditions_and_progression_gates() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var surface_pos: Vector3 = player.global_position
	var goblin_site: Vector3 = world.GetBoundTownNpcSpawnSite("BoundGoblin")
	var wizard_site: Vector3 = world.GetBoundTownNpcSpawnSite("BoundWizard")
	var mechanic_site: Vector3 = world.GetBoundTownNpcSpawnSite("BoundMechanic")
	var stylist_site: Vector3 = world.GetBoundTownNpcSpawnSite("WebbedStylist")
	var angler_site: Vector3 = world.GetBoundTownNpcSpawnSite("SleepingAngler")
	var golfer_site: Vector3 = world.GetBoundTownNpcSpawnSite("GolferRescue")

	# Sites themselves are in the correct 3D environments; surface positions are rejected.
	assert_bool(bool(world.CanSpawnBoundTownNpcAt("WebbedStylist", stylist_site))).override_failure_message(
		"Webbed Stylist should be allowed in the Spider Cave").is_true()
	assert_bool(bool(world.CanSpawnBoundTownNpcAt("WebbedStylist", surface_pos))).override_failure_message(
		"Webbed Stylist must not spawn on the Forest surface").is_false()
	assert_bool(bool(world.CanSpawnBoundTownNpcAt("SleepingAngler", angler_site))).override_failure_message(
		"Sleeping Angler should be allowed on the Ocean beach").is_true()
	assert_bool(bool(world.CanSpawnBoundTownNpcAt("SleepingAngler", surface_pos))).override_failure_message(
		"Sleeping Angler must not spawn in the Forest").is_false()
	assert_bool(bool(world.CanSpawnBoundTownNpcAt("GolferRescue", golfer_site))).override_failure_message(
		"Golfer Rescue should be allowed in the Underground Desert").is_true()
	assert_bool(bool(world.CanSpawnBoundTownNpcAt("GolferRescue", surface_pos))).override_failure_message(
		"Golfer Rescue must not spawn on the surface").is_false()

	# BoundGoblin requires a defeated Goblin Army (vanilla downedGoblins).
	assert_bool(bool(world.CanSpawnBoundTownNpcAt("BoundGoblin", goblin_site))).is_false()
	world.WorldEvents.StartInvasion("GoblinArmy")
	world.WorldEvents.AdvanceInvasion(100)
	assert_str(str(world.WorldEvents.ActiveInvasion)).is_empty()
	assert_bool(bool(world.DownedGoblins)).override_failure_message(
		"Goblin Army victory should set vanilla downedGoblins").is_true()
	assert_bool(bool(world.CanSpawnBoundTownNpcAt("BoundGoblin", goblin_site))).override_failure_message(
		"Bound Goblin should be enabled deep underground after Goblin Army").is_true()
	assert_bool(bool(world.CanSpawnBoundTownNpcAt("BoundGoblin", surface_pos))).is_false()
	var shallow_local: Vector3 = world.Terrain.to_local(goblin_site) + Vector3(0.0, 86.0, 0.0)
	assert_bool(bool(world.CanSpawnBoundTownNpcAt("BoundGoblin",
		world.Terrain.to_global(shallow_local)))).override_failure_message(
		"Bound Goblin requires depth below the rock layer").is_false()

	# BoundWizard requires Hardmode + deep cavern.
	assert_bool(bool(world.CanSpawnBoundTownNpcAt("BoundWizard", wizard_site))).is_false()
	world.SetHardmodeForTest(true)
	assert_bool(bool(world.CanSpawnBoundTownNpcAt("BoundWizard", wizard_site))).override_failure_message(
		"Bound Wizard should be enabled in a Hardmode cavern").is_true()
	assert_bool(bool(world.CanSpawnBoundTownNpcAt("BoundWizard", surface_pos))).is_false()

	# BoundMechanic requires Skeletron defeated and the vanilla shallow-underground depth.
	assert_bool(bool(world.CanSpawnBoundTownNpcAt("BoundMechanic", mechanic_site))).is_false()
	world.MarkBossDefeated("Skeletron")
	assert_bool(bool(world.CanSpawnBoundTownNpcAt("BoundMechanic", mechanic_site))).override_failure_message(
		"Bound Mechanic should be enabled after Skeletron underground").is_true()
	assert_bool(bool(world.CanSpawnBoundTownNpcAt("BoundMechanic", surface_pos))).is_false()
	var shallow_mechanic_local: Vector3 = world.Terrain.to_local(mechanic_site) + Vector3(0.0, 86.0, 0.0)
	assert_bool(bool(world.CanSpawnBoundTownNpcAt("BoundMechanic",
		world.Terrain.to_global(shallow_mechanic_local)))).override_failure_message(
		"Bound Mechanic requires the vanilla depth > rockLayer/5 threshold").is_false()

	# Deterministic roll API mirrors vanilla denominators and avoids duplicates.
	assert_bool(bool(world.TryRollBoundTownNpcSpawn("BoundGoblin", 1))).is_false()
	assert_bool(bool(world.TryRollBoundTownNpcSpawn("BoundGoblin", 0))).override_failure_message(
		"Successful Bound Goblin roll should spawn NPC 105").is_true()
	var goblin := _find_npc("BoundGoblin")
	assert_object(goblin).is_not_null()
	if goblin != null:
		assert_str(str(goblin.get_node("Hd2dSprite").SpriteName)).is_equal("NPC_105")
		assert_bool(bool(world.HasBoundTownNpc("BoundGoblin"))).is_true()
		assert_bool(bool(world.CanSpawnBoundTownNpcAt("BoundGoblin", goblin_site))).override_failure_message(
			"Only one active Bound Goblin should be allowed (AnyNPCs(105))").is_false()
		goblin.queue_free()
		await get_tree().process_frame
		await get_tree().physics_frame
	assert_bool(bool(world.CanSpawnBoundTownNpcAt("BoundGoblin", goblin_site))).is_true()
	await Helper.dispose_world(self, world)

func test_bound_npc_right_click_rescue_dialogue_and_saved_flags() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	for entry in BOUND_NPCS:
		var type_id := str(entry["id"])
		var town_id := str(entry["town"])
		var spawn_pos: Vector3 = player.global_position + Vector3(1.7, 0.0, -2.0)
		var npc = world.SpawnBoundTownNpcAt(type_id, spawn_pos, true)
		assert_object(npc).override_failure_message("Could not spawn " + type_id).is_not_null()
		if npc == null:
			continue
		await _stage_for_talk(world, player, npc)
		var center := get_tree().root.get_visible_rect().size * 0.5
		# Right-click input path: vanilla Player._Input routes both left/right clicks to
		# TryTalkAt, which rescues bound NPCs before opening their dialog/shop.
		var click := InputEventMouseButton.new()
		click.button_index = MOUSE_BUTTON_RIGHT
		click.pressed = true
		click.position = center
		click.global_position = center
		Input.parse_input_event(click)
		await get_tree().process_frame
		await get_tree().process_frame
		assert_bool(bool(ui.IsTalking)).override_failure_message(
			"Right-clicking %s should open the rescued NPC dialog (talking=%s)" % [type_id, str(ui.IsTalking)]).is_true()
		assert_str(str(npc.TypeId)).override_failure_message(
			"Rescued %s type mismatch" % type_id).is_equal(town_id)
		assert_str(str(ui.TalkingToNpcId)).is_equal(town_id)
		assert_bool(bool(world.IsBoundNpcSaved(type_id))).override_failure_message(
			"%s should mark saved flag %s" % [type_id, type_id]).is_true()
		assert_bool(bool(npc.IsBoundTownNpc)).is_false()
		assert_bool(npc.is_in_group("bound_town_npc")).is_false()
		assert_bool(bool(world.HasBoundTownNpc(type_id))).is_false()
		var sprite = npc.get_node("Hd2dSprite")
		assert_str(str(sprite.SpriteName)).override_failure_message(
			"%s should switch to vanilla %s sprite" % [type_id, str(entry["target_sprite"])]).is_equal(str(entry["target_sprite"]))
		assert_int(int(sprite.TotalFrames)).is_equal(int(entry["target_frames"]))
		var expected_name := _tr("Town." + str(entry["name"]))
		assert_str(str(npc.GivenName)).override_failure_message(
			"%s should take town NPC name %s" % [type_id, str(entry["name"])]).is_equal(expected_name)
		var portrait = ui.find_child("Portrait", true, false)
		assert_object(portrait).override_failure_message("Missing dialog portrait for " + town_id).is_not_null()
		if portrait != null:
			assert_str(portrait.texture.resource_path.get_file()).is_equal(str(entry["portrait"]))
		var speech: Label = ui.find_child("Speech", true, false)
		assert_object(speech).is_not_null()
		if speech != null:
			var speech_text := str(speech.text)
			var allowed := false
			for key in entry["dialogue"]:
				var translated := _tr(str(key))
				assert_bool(not translated.is_empty() and translated != str(key)).override_failure_message(
					"Vanilla dialogue key not localized: " + str(key)).is_true()
				if speech_text == translated:
					allowed = true
			assert_bool(allowed).override_failure_message(
				"%s should speak an original vanilla rescue line, got: %s" % [type_id, speech_text]).is_true()
		for action_name in entry["actions"]:
			assert_object(ui.find_child(str(action_name), true, false)).override_failure_message(
				"%s rescue dialog missing action %s" % [type_id, str(action_name)]).is_not_null()
		# Existing pre-spawned regular counterpart is replaced so the rescued NPC is unique.
		await get_tree().process_frame
		assert_int(_count_npcs(town_id)).override_failure_message(
			"Rescued %s should leave exactly one %s in the world" % [type_id, town_id]).is_equal(1)
		await _close_ui(ui)

	assert_bool(bool(world.SavedGoblin)).is_true()
	assert_bool(bool(world.SavedWizard)).is_true()
	assert_bool(bool(world.SavedMech)).is_true()
	assert_bool(bool(world.SavedMechanic)).is_true()
	assert_bool(bool(world.SavedStylist)).is_true()
	assert_bool(bool(world.SavedAngler)).is_true()
	assert_bool(bool(world.SavedGolfer)).is_true()

	# Vanilla saved* flags prevent any further bound spawn and persist in world_state.json.
	assert_bool(bool(world.TryRollBoundTownNpcSpawn("BoundGoblin", 0))).is_false()
	assert_bool(FileAccess.file_exists(_state_path())).override_failure_message(
		"Rescue should persist world progress to world_state.json").is_true()
	if FileAccess.file_exists(_state_path()):
		var state_text := FileAccess.get_file_as_string(_state_path())
		for field in ["SavedGoblin", "SavedWizard", "SavedMech", "SavedStylist", "SavedAngler", "SavedGolfer"]:
			assert_bool(state_text.contains("\"%s\":true" % field)).override_failure_message(
				"world_state.json missing %s=true" % field).is_true()
	await Helper.dispose_world(self, world)

	# Reload the same world: saved flags load true and no bound NPC can spawn again.
	var reload: Array = await _spawn_world(false)
	var world2: Node = reload[0]
	assert_bool(bool(world2.SavedGoblin)).is_true()
	assert_bool(bool(world2.SavedWizard)).is_true()
	assert_bool(bool(world2.SavedMech)).is_true()
	assert_bool(bool(world2.SavedStylist)).is_true()
	assert_bool(bool(world2.SavedAngler)).is_true()
	assert_bool(bool(world2.SavedGolfer)).is_true()
	assert_bool(bool(world2.TryRollBoundTownNpcSpawn("BoundGoblin", 0))).is_false()
	assert_bool(bool(world2.CanSpawnBoundTownNpcAt("WebbedStylist",
		world2.GetBoundTownNpcSpawnSite("WebbedStylist")))).is_false()
	await Helper.dispose_world(self, world2)
	if FileAccess.file_exists(_state_path()):
		DirAccess.remove_absolute(_state_path())

func test_bound_npc_encounter_timer_proximity_and_roll_override() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var site: Vector3 = world.GetBoundTownNpcSpawnSite("WebbedStylist")
	world.BoundNpcSpawnRollOverrideForTest = 0
	# SpawnTimer is stopped by the test harness: the encounter timer must not advance.
	await get_tree().create_timer(0.9).timeout
	assert_bool(bool(world.HasBoundTownNpc("WebbedStylist"))).override_failure_message(
		"Bound NPC encounters must not spawn while the world SpawnTimer is stopped").is_false()
	# Walking to the Spider Cave site with the spawn clock running lets the 1/8 roll spawn
	# Webbed Stylist at the authentic anchor; wait_time prevents the enemy spawn callback.
	player.global_position = site
	world.SpawnManager.SpawnTimer.wait_time = 100.0
	world.SpawnManager.SpawnTimer.start()
	for _i in range(120):
		await get_tree().process_frame
		if bool(world.HasBoundTownNpc("WebbedStylist")):
			break
	assert_bool(bool(world.HasBoundTownNpc("WebbedStylist"))).override_failure_message(
		"Encounter timer should spawn Webbed Stylist near the Spider Cave site").is_true()
	var npc = _find_npc("WebbedStylist")
	assert_object(npc).is_not_null()
	if npc != null:
		assert_str(str(npc.get_node("Hd2dSprite").SpriteName)).is_equal("NPC_354")
		npc.set_physics_process(false)
		npc.queue_free()
	world.SpawnManager.SpawnTimer.stop()
	world.BoundNpcSpawnRollOverrideForTest = -1
	await Helper.dispose_world(self, world)
