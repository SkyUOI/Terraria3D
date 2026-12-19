extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-TOWN-DYETRADER-EXOTIC-PLANT-EXCHANGE-BATCH:
# - Vanilla NPCInteractions.DyeTraderRarePlant condition (DyeTrader && hardMode),
#   button label Lang.inter[107], first carried StrangePlant1-4 consumed in slot order,
#   reward = 6 of one random Player.GetDyeTraderReward dye (hardmode pool of 22 in classic HM),
#   and random Town.DyeTraderSpecialText.HasPlant/NoPlant lines with placeholders replaced.

const DYES := [
	"RedAcidDye", "BlueAcidDye", "MushroomDye", "AcidDye", "PurpleOozeDye",
	"ReflectiveDye", "ReflectiveGoldDye", "ReflectiveSilverDye", "ReflectiveObsidianDye",
	"ReflectiveCopperDye", "ReflectiveMetalDye", "NegativeDye", "MirageDye", "ShadowDye",
	"TwilightDye", "HadesDye", "GrimDye", "BurningHadesDye", "ShadowflameHadesDye",
	"PhaseDye", "ShiftingSandsDye", "GelDye",
]

func _world_state_path() -> String:
	return ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")

func _delete_test_files() -> void:
	var path := _world_state_path()
	if FileAccess.file_exists(path):
		DirAccess.remove_absolute(path)

func _spawn_world() -> Array:
	_delete_test_files()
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

func _format_line(key: String, npc: Node, world: Node) -> String:
	var world_name := str(world.WorldName)
	if world_name.is_empty():
		world_name = "Terraria"
	return _tr(key).replace("{DyeTrader}", str(npc.GivenName)).replace("{WorldName}", world_name)

func _press_action(ui: Control, name: String) -> bool:
	var button = ui.find_child(name, true, false)
	if button == null or not button.is_visible_in_tree():
		return false
	button.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	return true

func _dye_counts(player: CharacterBody3D) -> Dictionary:
	var counts := {}
	for id in DYES:
		counts[id] = int(player.CountInventoryItem(id))
	return counts

func _total(counts: Dictionary) -> int:
	var sum := 0
	for key in counts:
		sum += int(counts[key])
	return sum

func test_dyetrader_hardmode_gate_slot_order_exchange_rewards_and_dialogs() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	assert_bool(world.IsHardmode).override_failure_message("Fresh test world should start pre-Hardmode").is_false()
	var trader := _find_npc("DyeTrader")
	assert_object(trader).override_failure_message("Missing DyeTrader NPC").is_not_null()
	if trader == null:
		await Helper.dispose_world(self, world)
		return
	assert_str(str(trader.GivenName)).is_equal(_tr("Town.DyeTraderNames.Abdosir"))
	assert_bool(not _tr("Legacy.LegacyInterface.107").is_empty() and _tr("Legacy.LegacyInterface.107") != "Legacy.LegacyInterface.107").override_failure_message(
		"Missing Lang.inter[107] translation").is_true()
	for key in ["Town.DyeTraderSpecialText.HasPlant_0", "Town.DyeTraderSpecialText.HasPlant_1",
		"Town.DyeTraderSpecialText.HasPlant_2", "Town.DyeTraderSpecialText.NoPlant_0",
		"Town.DyeTraderSpecialText.NoPlant_1", "Town.DyeTraderSpecialText.NoPlant_2"]:
		assert_bool(_tr(key) != key).override_failure_message("Missing translation: " + key).is_true()

	_park_all_npcs_far(player)
	await _close_ui(ui)
	# Pre-Hardmode: vanilla DyeTraderRarePlant condition is false, no Strange Plants button.
	var talked := await _talk_to(ui, player, "DyeTrader")
	assert_object(talked).override_failure_message("Could not talk to DyeTrader pre-Hardmode").is_not_null()
	if talked == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(ui.IsTalking).is_true()
	assert_str(str(ui.find_child("NpcName", true, false).text)).is_equal(_tr("Town.DyeTraderNames.Abdosir"))
	var portrait = ui.find_child("Portrait", true, false)
	assert_object(portrait.texture).is_not_null()
	if portrait.texture != null:
		assert_str(portrait.texture.resource_path.get_file()).is_equal("Portrait_DyeTrader.png")
	assert_str(str(ui.find_child("Speech", true, false).text)).is_equal(_tr("Main.Terraria3D.Town.DyeTraderGreeting"))
	var shop_btn = ui.find_child("Shop", true, false)
	assert_bool(shop_btn != null and shop_btn.is_visible_in_tree()).is_true()
	var plants_btn = ui.find_child("StrangePlants", true, false)
	assert_bool(plants_btn == null or not plants_btn.is_visible_in_tree()).override_failure_message(
		"Strange Plants action must only exist in Hardmode").is_true()

	await _close_ui(ui)
	world.SetHardmodeForTest(true)
	assert_bool(world.IsHardmode).is_true()
	talked = await _talk_to(ui, player, "DyeTrader")
	assert_object(talked).override_failure_message("Could not talk to DyeTrader in Hardmode").is_not_null()
	if talked == null:
		await Helper.dispose_world(self, world)
		return
	plants_btn = ui.find_child("StrangePlants", true, false)
	assert_object(plants_btn).override_failure_message("Hardmode DyeTrader missing Strange Plants action").is_not_null()
	if plants_btn != null:
		assert_bool(plants_btn.is_visible_in_tree()).is_true()
		assert_str(str(plants_btn.text)).is_equal(_tr("Legacy.LegacyInterface.107"))

	var no_plant_lines: Array = []
	for i in range(3):
		no_plant_lines.append(_format_line("Town.DyeTraderSpecialText.NoPlant_%d" % i, trader, world))
	var has_plant_lines: Array = []
	for i in range(3):
		has_plant_lines.append(_format_line("Town.DyeTraderSpecialText.HasPlant_%d" % i, trader, world))

	# No exotic plant: no reward, random NoPlant line.
	player.ClearMainInventory()
	var before := _dye_counts(player)
	assert_bool(await _press_action(ui, "StrangePlants")).is_true()
	assert_bool(no_plant_lines.has(str(ui.find_child("Speech", true, false).text))).override_failure_message(
		"Unexpected DyeTrader no-plant dialogue: " + str(ui.find_child("Speech", true, false).text)).is_true()
	assert_int(_total(_dye_counts(player))).is_equal(_total(before))

	# Slot-order FindItem parity: StrangePlant4 in slot 0 is consumed before StrangePlant2 in slot 1.
	player.ClearMainInventory()
	player.GiveItem("StrangePlant4", 2)
	player.GiveItem("StrangePlant2", 1)
	assert_int(int(player.CountInventoryItem("StrangePlant4"))).is_equal(2)
	assert_int(int(player.CountInventoryItem("StrangePlant2"))).is_equal(1)
	var hardmode_pool_lines_checked := false
	for click in range(2):
		before = _dye_counts(player)
		assert_bool(await _press_action(ui, "StrangePlants")).is_true()
		var after := _dye_counts(player)
		var total_before := _total(before)
		var total_after := _total(after)
		assert_int(total_after - total_before).override_failure_message(
			"DyeTrader exchange should grant exactly 6 reward dyes").is_equal(6)
		var gained := []
		for id in DYES:
			if int(after[id]) > int(before[id]):
				gained.append([id, int(after[id]) - int(before[id])])
		assert_int(gained.size()).override_failure_message(
			"Reward roll should pick a single dye item type").is_equal(1)
		if gained.size() == 1:
			assert_int(int(gained[0][1])).is_equal(6)
			assert_bool(DYES.has(str(gained[0][0]))).is_true()
		assert_bool(has_plant_lines.has(str(ui.find_child("Speech", true, false).text))).override_failure_message(
			"Unexpected DyeTrader has-plant dialogue: " + str(ui.find_child("Speech", true, false).text)).is_true()
		if click == 0:
			assert_int(int(player.CountInventoryItem("StrangePlant4"))).is_equal(1)
			assert_int(int(player.CountInventoryItem("StrangePlant2"))).is_equal(1)
		else:
			assert_int(int(player.CountInventoryItem("StrangePlant4"))).is_equal(0)
			assert_int(int(player.CountInventoryItem("StrangePlant2"))).is_equal(1)
		hardmode_pool_lines_checked = true
	assert_bool(hardmode_pool_lines_checked).is_true()

	# Third click consumes StrangePlant2; fourth click has no plant and pays nothing.
	before = _dye_counts(player)
	assert_bool(await _press_action(ui, "StrangePlants")).is_true()
	assert_int(int(player.CountInventoryItem("StrangePlant2"))).is_equal(0)
	assert_int(_total(_dye_counts(player)) - _total(before)).is_equal(6)
	before = _dye_counts(player)
	assert_bool(await _press_action(ui, "StrangePlants")).is_true()
	assert_int(_total(_dye_counts(player))).is_equal(_total(before))
	assert_bool(no_plant_lines.has(str(ui.find_child("Speech", true, false).text))).is_true()

	await _close_ui(ui)
	await Helper.dispose_world(self, world)
	_delete_test_files()
