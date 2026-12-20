extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-TOWN-DRYAD-STARDEW-ANIMATION-BATCH:
# - Clicking Dryad Purify consumes Joja Cola and starts the vanilla 480-tick Dryad state:
#   NPC_20 frames 19/20 alternating every 6 ticks until tick 240 (idle frame 0 afterwards),
#   EmoteBubble 87 at tick 60 for 60 ticks, EmoteBubble 3 at tick 150 for 90 ticks.
# - Projectile 995 Stardew portal appears at tick 128 (OutCircleScale 0..60 grow, hold,
#   60-tick shrink to tick 548), loops Extra_249 star frames every 4 ticks, and at tick 650
#   drops JunimoPetItem (Stardrop).
# - While the 480-tick state is active, reopening Dryad dialog with another Joja Cola hides
#   Purify (vanilla CanDryadPlayStardewAnimation checks npc.ai[0] != 24f) and shows Status.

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

func test_dryad_stardew_480_tick_animation_emotes_portal_and_stardrop() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	_park_all_npcs_far(player)
	player.ClearMainInventory()
	player.GiveItem("JojaCola", 1)
	player.SelectHotbarSlot(0)
	await _close_ui(ui)

	var talked := await _talk_to(ui, player, "Dryad")
	assert_object(talked).override_failure_message("Could not talk to Dryad").is_not_null()
	if talked == null:
		await Helper.dispose_world(self, world)
		return
	var purify_btn = ui.find_child("Purify", true, false)
	assert_object(purify_btn).override_failure_message("Missing Dryad Purify action").is_not_null()
	if purify_btn == null:
		await Helper.dispose_world(self, world)
		return
	# Trigger synchronously so manual-advance starts at tick 0 without realtime drift.
	purify_btn.emit_signal("pressed")
	var dryad := _find_npc("Dryad")
	assert_object(dryad).is_not_null()
	var controller = dryad.find_child("DryadStardewAnimation", true, false)
	var portal = world.find_child("StardewValleyPortal", true, false)
	assert_object(controller).override_failure_message("Missing DryadStardewAnimation controller").is_not_null()
	assert_object(portal).override_failure_message("Missing StardewValleyPortal node").is_not_null()
	if controller == null or portal == null:
		await Helper.dispose_world(self, world)
		return
	controller.ManualAdvanceMode = true
	portal.ManualAdvanceMode = true
	assert_bool(bool(controller.IsActive)).is_true()
	assert_bool(bool(portal.IsActive)).is_true()
	assert_int(int(controller.ElapsedTicks)).is_equal(0)
	assert_int(int(portal.ElapsedTicks)).is_equal(0)
	assert_int(int(player.CountInventoryItem("JojaCola"))).is_equal(0)
	assert_str(str(ui.find_child("Speech", true, false).text)).is_equal(_tr("Game.StardewTalk.PlayerGivesCola"))
	assert_bool(portal.get_parent().get_tree().get_nodes_in_group("stardew_portal_animation").size() >= 1).is_true()

	# Dryad 480-tick timeline: frames 19/20, emote 87 at 60, emote 3 at 150, idle at 240.
	controller.AdvanceTicksForTest(59)
	assert_int(int(controller.ElapsedTicks)).is_equal(59)
	assert_int(int(controller.CurrentFrame)).is_equal(20)
	assert_int(int(controller.SpawnedEmoteCount)).is_equal(0)
	controller.AdvanceTicksForTest(1)
	assert_int(int(controller.ElapsedTicks)).is_equal(60)
	assert_int(int(controller.CurrentFrame)).is_equal(19)
	assert_int(int(controller.SpawnedEmoteCount)).is_equal(1)
	assert_bool(bool(controller.Emote87Active)).override_failure_message(
		"Emote 87 should start at tick 60").is_true()
	assert_int(int(controller.ActiveBubbleCount)).is_equal(1)
	assert_object(controller.find_child("StardewEmoteBubble_87", true, false)).is_not_null()
	controller.AdvanceTicksForTest(59)
	assert_bool(bool(controller.Emote87Active)).is_true()
	controller.AdvanceTicksForTest(1)
	assert_bool(bool(controller.Emote87Active)).override_failure_message(
		"Emote 87 should expire after 60 ticks").is_false()
	assert_int(int(controller.ActiveBubbleCount)).is_equal(0)
	controller.AdvanceTicksForTest(30)
	assert_int(int(controller.ElapsedTicks)).is_equal(150)
	assert_int(int(controller.SpawnedEmoteCount)).is_equal(2)
	assert_bool(bool(controller.Emote3Active)).override_failure_message(
		"Emote 3 should start at tick 150").is_true()
	assert_object(controller.find_child("StardewEmoteBubble_3", true, false)).is_not_null()

	# Reopening Dryad during the animation with another cola must hide Purify and show Status.
	await _close_ui(ui)
	player.GiveItem("JojaCola", 1)
	player.SelectHotbarSlot(0)
	talked = await _talk_to(ui, player, "Dryad")
	assert_object(talked).is_not_null()
	if talked != null:
		assert_str(str(ui.find_child("Speech", true, false).text)).is_equal(
			_tr("Game.StardewTalk.PlayerHasColaButIsNotHoldingIt"))
		assert_bool(ui.find_child("Status", true, false) != null and
			ui.find_child("Status", true, false).is_visible_in_tree()).is_true()
		var hidden_purify = ui.find_child("Purify", true, false)
		assert_bool(hidden_purify == null or not hidden_purify.is_visible_in_tree()).override_failure_message(
			"Dryad ai[0]==24 animation must hide Stardew Purify until 480 ticks finish").is_true()
	await _close_ui(ui)

	controller.AdvanceTicksForTest(89)
	assert_int(int(controller.ElapsedTicks)).is_equal(239)
	assert_int(int(controller.CurrentFrame)).is_equal(20)
	assert_bool(bool(controller.Emote3Active)).is_true()
	controller.AdvanceTicksForTest(1)
	assert_int(int(controller.ElapsedTicks)).is_equal(240)
	assert_int(int(controller.CurrentFrame)).is_equal(0)
	assert_bool(bool(controller.Emote3Active)).override_failure_message(
		"Emote 3 should expire at tick 240").is_false()
	assert_bool(bool(controller.IsActive)).is_true()
	controller.AdvanceTicksForTest(240)
	assert_int(int(controller.ElapsedTicks)).is_equal(480)
	assert_bool(bool(controller.IsActive)).override_failure_message(
		"Dryad animation should finish at tick 480").is_false()
	assert_int(int(controller.CurrentFrame)).is_equal(0)

	# Portal 995 timeline: 128 appear, 60 grow, hold, 60 shrink to 548, item at 650.
	assert_bool(bool(portal.PortalVisible)).is_false()
	portal.AdvanceTicksForTest(128)
	assert_int(int(portal.ElapsedTicks)).is_equal(128)
	assert_bool(bool(portal.PortalVisible)).is_true()
	assert_bool(absf(float(portal.CurrentScale)) < 0.001).is_true()
	portal.AdvanceTicksForTest(30)
	assert_int(int(portal.ElapsedTicks)).is_equal(158)
	assert_bool(absf(float(portal.CurrentScale) - 0.8660254) < 0.01).override_failure_message(
		"Portal grow mid-scale mismatch: %f" % float(portal.CurrentScale)).is_true()
	assert_int(int(portal.StarFrame)).is_equal(7)
	portal.AdvanceTicksForTest(30)
	assert_int(int(portal.ElapsedTicks)).is_equal(188)
	assert_bool(absf(float(portal.CurrentScale) - 1.0) < 0.001).is_true()
	portal.AdvanceTicksForTest(120)
	assert_int(int(portal.ElapsedTicks)).is_equal(308)
	assert_bool(bool(portal.PortalVisible)).is_true()
	assert_int(int(portal.StarFrame)).is_equal(5)
	portal.AdvanceTicksForTest(180)
	assert_int(int(portal.ElapsedTicks)).is_equal(488)
	assert_bool(absf(float(portal.CurrentScale) - 1.0) < 0.001).is_true()
	portal.AdvanceTicksForTest(30)
	assert_int(int(portal.ElapsedTicks)).is_equal(518)
	assert_bool(absf(float(portal.CurrentScale) - 0.1339746) < 0.01).override_failure_message(
		"Portal shrink mid-scale mismatch: %f" % float(portal.CurrentScale)).is_true()
	portal.AdvanceTicksForTest(30)
	assert_int(int(portal.ElapsedTicks)).is_equal(548)
	assert_bool(bool(portal.PortalVisible)).is_true()
	assert_bool(absf(float(portal.CurrentScale)) < 0.001).is_true()
	portal.AdvanceTicksForTest(1)
	assert_int(int(portal.ElapsedTicks)).is_equal(549)
	assert_bool(bool(portal.PortalVisible)).override_failure_message(
		"Portal should hide after tick 548").is_false()
	portal.AdvanceTicksForTest(101)
	assert_int(int(portal.ElapsedTicks)).is_equal(650)
	assert_bool(bool(portal.SpawnedStardrop)).override_failure_message(
		"Portal must drop JunimoPetItem at tick 650").is_true()
	assert_bool(bool(portal.IsActive)).is_false()
	assert_object(portal.SpawnedItem).is_not_null()
	var dropped_item: Node = null
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and str(node.ItemId) == "JunimoPetItem":
			dropped_item = node
			break
	assert_object(dropped_item).override_failure_message(
		"Spawned JunimoPetItem dropped_item node missing").is_not_null()

	player.ClearMainInventory()
	await _close_ui(ui)
	await Helper.dispose_world(self, world)
