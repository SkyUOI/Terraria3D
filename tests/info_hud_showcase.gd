extends SceneTree

# Rendered Vulkan showcase for COM-INFO-GADGETS-HUD-BATCH:
# 01 all 12 informational accessory displays visible under the minimap.
# 02 inventory open: horizontal InfoIcon_0..12 row + hover display-name tooltip.
# 03 click the Time icon while inventory is open -> dimmed hidden state.
# 04 inventory closed -> hidden Time display no longer rendered.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func _push_motion(pos: Vector2) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	root.push_input(motion, true)

func _tr(key: String) -> String:
	return str(TranslationServer.translate(key))

func _formatted(key: String, value) -> String:
	return _tr(key).replace("{0}", str(value))

func run() -> void:
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for enemy in get_nodes_in_group("enemy"):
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
	ui.visible = true
	await create_timer(2.0).timeout
	await process_frame

	# Move right so the compass shows an East offset, and place Gold Ore nearby
	# for the Metal Detector's real voxel scan.
	player.global_position += Vector3(8.0, 0.0, 0.0)
	var local_player: Vector3 = world.Terrain.to_local(player.global_position)
	var ore_cell := Vector3i(local_player.floor() + Vector3(2.0, -1.0, 0.0))
	var terrain_tool = world.Terrain.get_voxel_tool()
	terrain_tool.set_voxel(ore_cell, world.GetBlockModel("GoldOre"))
	terrain_tool = null

	# Carry the 12 individual info accessories plus a fishing rod/bait.
	player.ClearMainInventory()
	var info_items := [
		"CopperWatch", "WeatherRadio", "Sextant", "FishermansGuide", "Compass", "DepthMeter",
		"Radar", "TallyCounter", "MetalDetector", "LifeformAnalyzer", "Stopwatch", "DPSMeter",
	]
	for item_id in info_items:
		player.GiveItem(item_id, 1)
	player.GiveItem("GoldenFishingRod", 1)
	player.GiveItem("MasterBait", 1)
	player.velocity = Vector3(4.5, 0.0, 0.0)

	# Rare creature (Tim) near the player powers Lifeform Analyzer + Radar;
	# keep its sprite hidden so the HUD remains the focus.
	world.SpawnManager.SpawnMinion("Tim", player.global_position + Vector3(4.0, 0.5, 0.0))
	await process_frame
	await process_frame
	for node in get_nodes_in_group("enemy"):
		if is_instance_valid(node):
			node.set_physics_process(false)
			if str(node.TypeId) == "Tim":
				node.visible = false

	# Tally Counter data: last player-hit creature + its banner kill count.
	player.NoteInfoCreatureHitForTest("GreenSlime")
	player.CreditInfoBannerKillForTest("GreenSlime")

	# 01: all 12 rows visible under the minimap (values in the active locale).
	player.velocity = Vector3(4.5, 0.0, 0.0)
	player.RecordInfoDamageForTest(137)
	ui.RefreshInfoHudForTest()
	await shot("01_info_displays_hud")
	var row_texts: Array[String] = []
	for i in range(12):
		row_texts.append(ui.InfoRowText(i))
	var ok_rows: bool = int(ui.ActiveInfoDisplayCount) == 12 and int(ui.VisibleInfoDisplayCount) == 12
	var labels_distinct := {}
	var icons_ok := true
	for i in range(12):
		if row_texts[i].is_empty() or not ui.InfoRowVisible(i) or ui.InfoRowLabel(i).is_empty():
			ok_rows = false
		labels_distinct[ui.InfoRowLabel(i)] = true
		if not str(ui.InfoRowIconPath(i)).contains("InfoIcon_"):
			icons_ok = false
	if labels_distinct.size() != 12:
		ok_rows = false
	print("InfoHUD rows=%d visible=%d texts=%s" % [
		int(ui.ActiveInfoDisplayCount), int(ui.VisibleInfoDisplayCount), str(row_texts)])

	# 02: inventory open -> horizontal icon row + hover tooltip for Time.
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await process_frame
	ui.RefreshInfoHudForTest()
	var row0 := ui.find_child("InfoRow_0", true, false) as Control
	var ok_hover := false
	var tooltip_text := ""
	if row0 != null:
		_push_motion(row0.get_global_rect().get_center())
		await process_frame
		await process_frame
		ui.RefreshInfoHudForTest()
		tooltip_text = str(ui.InfoTooltipText)
		ok_hover = bool(ui.InfoTooltipVisible) and tooltip_text == _tr("Legacy.LegacyInterface.95")
	await shot("02_info_icons_hover_tooltip")
	print("InfoHUD inventory icons=%d hover=%s tooltip=%s" % [
		int(ui.VisibleInfoDisplayCount), str(ok_hover), tooltip_text])

	# 03: click Time icon to toggle hideInfo -> dimmed icon in inventory row.
	var ok_hidden := false
	if row0 != null:
		var click := InputEventMouseButton.new()
		click.button_index = MOUSE_BUTTON_LEFT
		click.pressed = true
		row0.gui_input.emit(click)
		await process_frame
		await process_frame
		ui.RefreshInfoHudForTest()
		ok_hidden = bool(player.IsInfoHidden(0)) and bool(ui.InfoRowHidden(0))
	_push_motion(Vector2(root.get_visible_rect().size.x * 0.5, root.get_visible_rect().size.y * 0.72))
	await shot("03_info_hidden_dimmed_icon")
	print("InfoHUD hidden=%s hidden_flag=%s" % [str(ok_hidden), str(player.IsInfoHidden(0))])

	# 04: close inventory -> Time row is omitted, remaining 11 rows compact upward.
	ui.SetPlayerInventoryOpen(false)
	await process_frame
	await process_frame
	ui.RefreshInfoHudForTest()
	await shot("04_info_hidden_excluded_hud")
	var ok_excluded: bool = int(ui.VisibleInfoDisplayCount) == 11 \
		and int(ui.ActiveInfoDisplayCount) == 12 \
		and ui.InfoRowLabel(0) == _tr("Legacy.LegacyInterface.96")
	print("InfoHUD closed visible=%d active=%d first_row=%s" % [
		int(ui.VisibleInfoDisplayCount), int(ui.ActiveInfoDisplayCount), ui.InfoRowLabel(0)])

	print("Info gadget showcase complete: rows=%s icons=%s hover=%s hidden=%s excluded=%s" % [
		str(ok_rows), str(icons_ok), str(ok_hover), str(ok_hidden), str(ok_excluded)])
	world.queue_free()
	await create_timer(1.0).timeout
	quit(0 if ok_rows and icons_ok and ok_hover and ok_hidden and ok_excluded else 1)
