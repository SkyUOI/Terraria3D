extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-TOWN-TAXCOLLECTOR-TAXES-BATCH:
# - Tax Collector hourly accumulation (50 copper per taxable resident, 60 in-game minute
#   tick, 25 gold cap), Collect action label Ui(89), coin payout with mood adjustment,
#   got-money / no-money LegacyDialog lines, tax_collector.json persistence and test hooks.

func _state_path() -> String:
	return ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")

func _tax_path() -> String:
	return ProjectSettings.globalize_path("user://Worlds/Test/tax_collector.json")

func _delete_test_files() -> void:
	for path in [_state_path(), _tax_path()]:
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
	world.ResetTaxForTest()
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

func _press_collect(ui: Control) -> bool:
	var button = ui.find_child("Collect", true, false)
	if button == null or not button.is_visible_in_tree():
		return false
	button.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	return true

func test_tax_collector_accumulation_cap_collection_dialog_and_persistence() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	var residents := int(world.TaxCollectorTaxableResidents)
	assert_int(residents).override_failure_message(
		"Taxable resident town NPC count should be positive").is_greater_equal(1)
	assert_int(int(world.TaxMoney)).is_equal(0)
	assert_bool(absf(float(world.TaxTimerMinutes)) < 0.0001).is_true()

	# 59.5 minutes does not trigger the hourly collection; 0.75 more completes one tick.
	world.AddTaxMinutesForTest(59.5)
	assert_int(int(world.TaxMoney)).is_equal(0)
	assert_bool(absf(float(world.TaxTimerMinutes) - 59.5) < 0.001).is_true()
	world.AddTaxMinutesForTest(0.75)
	var per_tick := mini(250000, 50 * residents)
	assert_int(int(world.TaxMoney)).override_failure_message(
		"One hourly tax tick should add 50 copper per taxable resident").is_equal(per_tick)
	assert_bool(absf(float(world.TaxTimerMinutes) - 0.25) < 0.001).is_true()

	# Long accumulation caps at Item.buyPrice(0, 25) = 250000 copper (25 gold).
	world.AddTaxMinutesForTest(60.0 * 300.0)
	assert_int(int(world.TaxMoney)).override_failure_message(
		"Tax balance should cap at 25 gold (250000 copper)").is_equal(250000)

	var angler := _find_npc("TaxCollector")
	assert_object(angler).override_failure_message("Missing TaxCollector NPC").is_not_null()
	if angler == null:
		await Helper.dispose_world(self, world)
		return
	assert_str(str(angler.GivenName)).is_equal(_tr("Town.TaxCollectorNames.McKinly"))
	world.SetTaxMoneyForTest(150000)
	assert_int(int(world.TaxMoney)).is_equal(150000)
	_park_all_npcs_far(player)
	await _close_ui(ui)
	var talked := await _talk_to(ui, player, "TaxCollector")
	assert_object(talked).override_failure_message("Could not talk to TaxCollector").is_not_null()
	if talked == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(ui.IsTalking).is_true()
	assert_str(str(ui.find_child("NpcName", true, false).text)).is_equal(_tr("Town.TaxCollectorNames.McKinly"))
	var portrait = ui.find_child("Portrait", true, false)
	assert_object(portrait.texture).is_not_null()
	if portrait.texture != null:
		assert_str(portrait.texture.resource_path.get_file()).is_equal("Portrait_TaxCollector.png")
	assert_str(str(ui.find_child("Speech", true, false).text)).is_equal(_tr("Main.Terraria3D.Town.TaxCollectorGreeting"))
	var shop_btn = ui.find_child("Shop", true, false)
	assert_bool(shop_btn == null or not shop_btn.is_visible_in_tree()).override_failure_message(
		"TaxCollector must not expose a Shop action").is_true()
	var collect_btn = ui.find_child("Collect", true, false)
	assert_object(collect_btn).override_failure_message("TaxCollector missing Collect action").is_not_null()
	if collect_btn != null:
		assert_bool(collect_btn.is_visible_in_tree()).is_true()
		var collect_label := _tr("Legacy.LegacyInterface.89")
		assert_bool(not collect_label.is_empty() and collect_label != "Legacy.LegacyInterface.89").is_true()
		assert_bool(str(collect_btn.text).begins_with(collect_label)).override_failure_message(
			"Collect label mismatch: " + str(collect_btn.text)).is_true()

	# First click pays pending tax (converted by mood) and clears the balance.
	player.ClearMainInventory()
	player.SetCoinPurseCopper(0)
	assert_bool(await _press_collect(ui)).is_true()
	var paid := int(player.TotalCopperCoins)
	assert_bool(paid > 0).override_failure_message("Collecting taxes should add coins to purse").is_true()
	assert_int(int(world.TaxMoney)).is_equal(0)
	var got_lines: Array = []
	for i in range(380, 384):
		got_lines.append(_tr("Legacy.LegacyDialog.%d" % i))
	var got_speech := str(ui.find_child("Speech", true, false).text)
	assert_bool(got_lines.has(got_speech)).override_failure_message(
		"Unexpected TaxCollector payment dialogue: " + got_speech).is_true()
	assert_bool(FileAccess.file_exists(_tax_path())).override_failure_message(
		"tax_collector.json should be persisted after collecting").is_true()

	# Second click with empty balance pays nothing and shows a no-money line.
	assert_bool(await _press_collect(ui)).is_true()
	assert_int(int(player.TotalCopperCoins)).is_equal(paid)
	var empty_lines: Array = []
	for i in range(390, 401):
		empty_lines.append(_tr("Legacy.LegacyDialog.%d" % i))
	var empty_speech := str(ui.find_child("Speech", true, false).text)
	assert_bool(empty_lines.has(empty_speech)).override_failure_message(
		"Unexpected TaxCollector empty dialogue: " + empty_speech).is_true()
	await _close_ui(ui)
	await Helper.dispose_world(self, world)
	_delete_test_files()
