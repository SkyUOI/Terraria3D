extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const INFO_ITEMS := [
	"CopperWatch", "WeatherRadio", "Sextant", "FishermansGuide", "Compass", "DepthMeter",
	"Radar", "TallyCounter", "MetalDetector", "LifeformAnalyzer", "Stopwatch", "DPSMeter",
]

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
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(605.0)
	world.DayCycleNode.SetMoonPhaseForTest(2)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.WorldEvents.SetWindForTest(0.0, 0.0)
	world.WorldEvents.SetNumCloudsForTest(0, 0)
	world.WorldEvents.SetCloudBackgroundForTest(0.0, 0.0)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, ui]

func _tr(key: String) -> String:
	return str(TranslationServer.translate(key))

func _formatted(key: String, value) -> String:
	return _tr(key).replace("{0}", str(value))

func _push_motion(pos: Vector2) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	get_tree().root.push_input(motion, true)

func test_info_accessory_displays_scans_toggle_and_hover() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	player.ClearMainInventory()
	ui.RefreshInfoHudForTest()
	assert_int(int(ui.ActiveInfoDisplayCount)).is_equal(0)
	assert_int(int(ui.VisibleInfoDisplayCount)).is_equal(0)

	# Watch tiers: Copper hour-only, Silver half-hour, Gold exact minute.
	player.GiveItem("CopperWatch", 1)
	ui.RefreshInfoHudForTest()
	assert_int(int(ui.ActiveInfoDisplayCount)).is_equal(1)
	assert_str(ui.InfoRowText(0)).is_equal("10:00 " + _tr("Main.GameUI.TimeAtMorning"))
	assert_bool(str(ui.InfoRowIconPath(0)).ends_with("InfoIcon_0.png")).is_true()
	assert_str(ui.InfoRowLabel(0)).is_equal(_tr("Legacy.LegacyInterface.95"))
	player.GiveItem("SilverWatch", 1)
	ui.RefreshInfoHudForTest()
	assert_str(ui.InfoRowText(0)).is_equal("10:00 " + _tr("Main.GameUI.TimeAtMorning"))
	world.DayCycleNode.SetMinutes(635.0)
	ui.RefreshInfoHudForTest()
	assert_str(ui.InfoRowText(0)).is_equal("10:30 " + _tr("Main.GameUI.TimeAtMorning"))
	player.GiveItem("GoldWatch", 1)
	ui.RefreshInfoHudForTest()
	assert_str(ui.InfoRowText(0)).is_equal("10:35 " + _tr("Main.GameUI.TimeAtMorning"))
	player.ClearMainInventory()

	# All 12 individual info accessories carried in inventory (vanilla UpdateEquips path).
	for item_id in INFO_ITEMS:
		player.GiveItem(item_id, 1)
	world.DayCycleNode.SetMinutes(600.0)
	player.global_position = Vector3(2.0, player.global_position.y, player.global_position.z)
	ui.RefreshInfoHudForTest()
	assert_int(int(ui.ActiveInfoDisplayCount)).is_equal(12).override_failure_message(
		"expected 12 info displays, got %d" % int(ui.ActiveInfoDisplayCount))
	assert_int(int(ui.VisibleInfoDisplayCount)).is_equal(12)
	assert_bool(str(ui.InfoRowText(0)).begins_with("10:00 ")).is_true()

	# Weather display follows WorldEvents rain state.
	world.WorldEvents.SetRain(true)
	ui.RefreshInfoHudForTest()
	assert_str(ui.InfoRowText(1)).is_equal(_tr("Main.GameUI.Rain"))
	world.WorldEvents.SetRain(false)
	ui.RefreshInfoHudForTest()
	assert_str(ui.InfoRowText(1)).is_equal(_tr("Main.GameUI.Clear"))
	world.WorldEvents.SetCloudBackgroundForTest(100.0, 0.5)
	ui.RefreshInfoHudForTest()
	assert_str(ui.InfoRowText(1)).override_failure_message(
		"Weather Radio should show Overcast when cloud background active").is_equal(
			_tr("Main.GameUI.Overcast"))
	world.WorldEvents.SetRain(true)
	ui.RefreshInfoHudForTest()
	assert_str(ui.InfoRowText(1)).override_failure_message(
		"Rain should still take priority over Overcast").is_equal(_tr("Main.GameUI.Rain"))
	world.WorldEvents.SetRain(false)
	world.WorldEvents.SetCloudBackgroundForTest(0.0, 0.0)
	ui.RefreshInfoHudForTest()
	assert_str(ui.InfoRowText(1)).is_equal(_tr("Main.GameUI.Clear"))

	# Moon phase icon switches to InfoIcon_8 during a night Blood Moon.
	assert_str(ui.InfoRowText(2)).is_equal(_tr("Main.GameUI.FullMoon"))
	assert_bool(str(ui.InfoRowIconPath(2)).ends_with("InfoIcon_7.png")).is_true()
	world.WorldEvents.StartBloodMoon()
	ui.RefreshInfoHudForTest()
	assert_bool(str(ui.InfoRowIconPath(2)).ends_with("InfoIcon_8.png")).is_true()
	world.WorldEvents.EndBloodMoon()
	world.DayCycleNode.SetMinutes(600.0)
	ui.RefreshInfoHudForTest()
	assert_bool(str(ui.InfoRowIconPath(2)).ends_with("InfoIcon_7.png")).is_true()

	# Inventory open: horizontal icon row, hover name tooltip, click toggles hideInfo.
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	await get_tree().process_frame
	ui.RefreshInfoHudForTest()
	assert_int(int(ui.VisibleInfoDisplayCount)).is_equal(12)
	var row0 := ui.find_child("InfoRow_0", true, false) as Control
	assert_object(row0).is_not_null()
	if row0 != null:
		assert_bool(row0.visible).is_true()
		assert_bool(row0.get_node("Text").visible).is_false()
		_push_motion(row0.get_global_rect().get_center())
		await get_tree().process_frame
		await get_tree().process_frame
		ui.RefreshInfoHudForTest()
		assert_bool(ui.InfoTooltipVisible).override_failure_message(
			"info icon hover tooltip should appear").is_true()
		assert_str(ui.InfoTooltipText).is_equal(_tr("Legacy.LegacyInterface.95"))
		var click := InputEventMouseButton.new()
		click.button_index = MOUSE_BUTTON_LEFT
		click.pressed = true
		row0.gui_input.emit(click)
		await get_tree().process_frame
		assert_bool(player.IsInfoHidden(0)).is_true()
		ui.RefreshInfoHudForTest()
		assert_bool(ui.InfoRowHidden(0)).is_true()
	ui.SetPlayerInventoryOpen(false)
	await get_tree().process_frame
	ui.RefreshInfoHudForTest()
	assert_int(int(ui.VisibleInfoDisplayCount)).is_equal(11)
	assert_bool(player.IsInfoHidden(0)).is_true()
	# Re-open and click the same icon again to unhide.
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	await get_tree().process_frame
	ui.RefreshInfoHudForTest()
	var row0b := ui.find_child("InfoRow_0", true, false) as Control
	if row0b != null:
		var click2 := InputEventMouseButton.new()
		click2.button_index = MOUSE_BUTTON_LEFT
		click2.pressed = true
		row0b.gui_input.emit(click2)
		await get_tree().process_frame
		assert_bool(player.IsInfoHidden(0)).is_false()
	ui.SetPlayerInventoryOpen(false)
	await get_tree().process_frame
	ui.RefreshInfoHudForTest()
	assert_int(int(ui.VisibleInfoDisplayCount)).is_equal(12)

	# Fisherman's Pocket Guide shows current pole+bait fishing power.
	player.GiveItem("GoldenFishingRod", 1)
	player.GiveItem("MasterBait", 1)
	ui.RefreshInfoHudForTest()
	var expected_power: int = int(world.Fishing.CurrentFishingLevel(player))
	assert_bool(expected_power > 0).is_true()
	assert_str(ui.InfoRowText(3)).is_equal(_formatted("Main.GameUI.FishingPower", expected_power))

	# Metal Detector: real voxel scan finds placed Gold Ore and clears when removed.
	var local_player: Vector3 = world.Terrain.to_local(player.global_position)
	var local_center: Vector3i = Vector3i(local_player.floor() + Vector3(0.0, 8.0, 0.0))
	var terrain_tool = world.Terrain.get_voxel_tool()
	for dx in range(-1, 2):
		for dy in range(-1, 2):
			for dz in range(-1, 2):
				terrain_tool.set_voxel(local_center + Vector3i(dx, dy, dz), 0)
	terrain_tool.set_voxel(local_center, world.GetBlockModel("GoldOre"))
	var scan_center: Vector3 = world.Terrain.to_global(Vector3(local_center.x + 0.5, local_center.y + 0.5, local_center.z + 0.5))
	assert_str(player.ScanInfoTreasureForTest(scan_center, 1, 1)).is_equal("GoldOre")
	player.InfoTreasureOverrideForTest = "GoldOre"
	ui.RefreshInfoHudForTest()
	assert_str(ui.InfoRowText(4)).is_equal(_formatted("Main.GameUI.OreDetected", _tr("Items.ItemName.GoldOre")))
	player.InfoTreasureOverrideForTest = ""
	terrain_tool.set_voxel(local_center, 0)
	assert_str(player.ScanInfoTreasureForTest(scan_center, 1, 1)).is_equal("")
	ui.RefreshInfoHudForTest()
	assert_bool(str(ui.InfoRowText(4)).length() > 0).is_true()

	# Radar creature count and rare creature detection on real spawned enemies.
	assert_bool(str(ui.InfoRowText(5)).contains(_tr("Main.GameUI.NoRareCreatures"))).is_true()
	assert_bool(str(ui.InfoRowText(6)).contains(_tr("Main.GameUI.NoEnemiesNearby"))).is_true()
	world.SpawnManager.SpawnMinion("GreenSlime", player.global_position + Vector3(2.0, 0.5, 0.0))
	await get_tree().process_frame
	await get_tree().process_frame
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node):
			node.set_physics_process(false)
	ui.RefreshInfoHudForTest()
	assert_bool(str(ui.InfoRowText(6)).contains(_tr("Main.GameUI.OneEnemyNearby"))).override_failure_message(
		"radar text was " + str(ui.InfoRowText(6))).is_true()
	world.SpawnManager.SpawnMinion("Tim", player.global_position + Vector3(3.0, 0.5, 0.0))
	await get_tree().process_frame
	await get_tree().process_frame
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node):
			node.set_physics_process(false)
	ui.RefreshInfoHudForTest()
	assert_str(ui.InfoRowText(5)).is_equal(_tr("NPCs.NPCName.Tim"))
	assert_bool(str(ui.InfoRowText(6)).contains(_formatted("Main.GameUI.EnemiesNearby", 2))).override_failure_message(
		"radar expected 2 enemies, got " + str(ui.InfoRowText(6))).is_true()

	# DPS meter tracks damage recorded by the player attack hook.
	player.RecordInfoDamageForTest(123)
	ui.RefreshInfoHudForTest()
	assert_str(ui.InfoRowText(8)).is_equal(_formatted("Main.GameUI.DPS", 123))

	# Tally Counter uses the last player-hit creature and its banner kill count.
	world.SpawnManager.SpawnMinion("GreenSlime", player.global_position + Vector3(1.5, 0.5, 0.0))
	await get_tree().process_frame
	await get_tree().process_frame
	var victim: Node = null
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and str(node.TypeId) == "GreenSlime" and not node.IsDead:
			victim = node
			break
	assert_object(victim).is_not_null()
	if victim != null:
		victim.TakeDamage(9999, Vector3.ZERO, 0.0, 0)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_str(player.LastInfoCreatureHitTypeId).is_equal("GreenSlime")
	assert_int(int(player.BannerKills("GreenSlimeBanner"))).is_equal(1)
	ui.RefreshInfoHudForTest()
	assert_str(ui.InfoRowText(7)).is_equal("%s: 1" % _tr("NPCs.NPCName.GreenSlime"))

	# Stopwatch speed conversion (vanilla 216000/42240 px/tick scaling).
	player.velocity = Vector3(4.5, 0.0, 0.0)
	ui.RefreshInfoHudForTest()
	var expected_mph: int = int(round(4.5 * (32.0 / 60.0) * (216000.0 / 42240.0)))
	assert_str(ui.InfoRowText(9)).is_equal(_formatted("Main.GameUI.Speed", expected_mph))
	player.velocity = Vector3.ZERO

	# Compass position relative to world center.
	var player_local: Vector3 = world.Terrain.to_local(player.global_position)
	var offset: int = int(round(player_local.x))
	if offset > 0:
		assert_str(ui.InfoRowText(10)).is_equal(_formatted("Main.GameUI.CompassEast", offset))
	elif offset < 0:
		assert_str(ui.InfoRowText(10)).is_equal(_formatted("Main.GameUI.CompassWest", -offset))
	else:
		assert_str(ui.InfoRowText(10)).is_equal(_tr("Main.GameUI.CompassCenter"))

	# Depth meter: moving 20 world units down goes underground (20 blocks = 40 feet deeper).
	player.global_position += Vector3(0.0, -20.0, 0.0)
	ui.RefreshInfoHudForTest()
	assert_bool(str(ui.InfoRowText(11)).ends_with(_tr("Main.GameUI.LayerUnderground"))).override_failure_message(
		"depth text was " + str(ui.InfoRowText(11))).is_true()
	assert_bool(str(ui.InfoRowText(11)).length() > _tr("Main.GameUI.LayerUnderground").length()).is_true()

	# Combined Cell Phone activates all 12 displays while carried.
	player.ClearMainInventory()
	player.SetInfoHidden(0, false)
	player.GiveItem("CellPhone", 1)
	ui.RefreshInfoHudForTest()
	assert_int(int(ui.ActiveInfoDisplayCount)).is_equal(12)

	player.ClearMainInventory()
	await Helper.dispose_world(self, world)
