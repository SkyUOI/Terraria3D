extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for UI-ITEM-TOOLTIP-RARITY-NAME-COLOR-PARITY:
# Vanilla Main.MouseText_DrawItemTooltip_GetItemNameColor colors the first tooltip line
# from Item.rare (white 0, gray -1, blue 1 .. StrongRed 10, purple >=11, quest fish -11
# amber 255,175,0, Master -13 pulsing 255, masterColor*200, 0, and expert items forced
# to -12 Disco RGB). TooltipText keeps the full measured body/geometry; TooltipName
# overlays the first line with the rarity color.

const STATIC_CASES := [
	["OldShoe", Color(130.0 / 255.0, 130.0 / 255.0, 130.0 / 255.0)],
	["MagicMirror", Color(150.0 / 255.0, 150.0 / 255.0, 255.0 / 255.0)],
	["LifeCrystal", Color(150.0 / 255.0, 255.0 / 255.0, 150.0 / 255.0)],
	["NightsEdge", Color(255.0 / 255.0, 200.0 / 255.0, 150.0 / 255.0)],
	["Pwnhammer", Color(255.0 / 255.0, 150.0 / 255.0, 150.0 / 255.0)],
	["Excalibur", Color(255.0 / 255.0, 150.0 / 255.0, 255.0 / 255.0)],
	["UnholyTrident", Color(210.0 / 255.0, 160.0 / 255.0, 255.0 / 255.0)],
	["TerraBlade", Color(255.0 / 255.0, 255.0 / 255.0, 10.0 / 255.0)],
	["SDMG", Color(255.0 / 255.0, 40.0 / 255.0, 100.0 / 255.0)],
	["Batfish", Color(255.0 / 255.0, 175.0 / 255.0, 0.0)],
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
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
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
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	await get_tree().process_frame
	ui.RefreshAllHud()
	await get_tree().process_frame
	return [world, player, ui]

func _push_motion(pos: Vector2) -> void:
	var ev := InputEventMouseMotion.new()
	ev.position = pos
	ev.global_position = pos
	get_tree().root.push_input(ev, true)

func _hover_slot0(ui: Control) -> Control:
	var slot := ui.find_child("InvSlot_0", true, false) as Control
	assert_object(slot).override_failure_message("Missing InvSlot_0").is_not_null()
	_push_motion(slot.get_global_rect().get_center())
	await get_tree().process_frame
	await get_tree().process_frame
	return ui.find_child("Tooltip", true, false) as Control

func _tr_item(item_id: String) -> String:
	return str(TranslationServer.translate("Items.ItemName." + item_id))

func _assert_color(actual: Color, expected: Color, label: String) -> void:
	assert_bool(actual.is_equal_approx(expected)).override_failure_message(
		"%s color %s != %s" % [label, str(actual), str(expected)]).is_true()

func test_item_tooltip_name_uses_vanilla_rarity_colors() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]

	# rare 0: white, no rarity overlay, TooltipText keeps full body and geometry.
	player.ClearMainInventory()
	player.GiveItem("Torch", 1)
	ui.RefreshAllHud()
	await get_tree().process_frame
	var tip := await _hover_slot0(ui) as Control
	assert_object(tip).override_failure_message("Missing tooltip for Torch").is_not_null()
	if tip == null:
		await Helper.dispose_world(self, world)
		return
	var tip_text := tip.find_child("TooltipText", false, false) as Label
	var tip_name := tip.find_child("TooltipName", false, false) as Label
	assert_object(tip_text).override_failure_message("Missing TooltipText").is_not_null()
	assert_object(tip_name).override_failure_message("Missing TooltipName").is_not_null()
	assert_bool(tip_text.text.contains(_tr_item("Torch"))).is_true()
	assert_bool(tip_name.visible).override_failure_message(
		"rare 0 white name must not use the colored overlay").is_false()
	assert_bool(tip_text.position.is_equal_approx(Vector2(14.0, 9.0))).is_true()

	for entry in STATIC_CASES:
		var item_id: String = str(entry[0])
		var expected: Color = entry[1]
		player.ClearMainInventory()
		player.GiveItem(item_id, 1)
		ui.RefreshAllHud()
		await get_tree().process_frame
		tip = await _hover_slot0(ui) as Control
		assert_object(tip).override_failure_message("Missing tooltip for " + item_id).is_not_null()
		if tip == null:
			continue
		tip_text = tip.find_child("TooltipText", false, false) as Label
		tip_name = tip.find_child("TooltipName", false, false) as Label
		assert_bool(tip_name.visible).override_failure_message(
			"%s (rare %s) must show rarity overlay" % [item_id, str(expected)]).is_true()
		assert_str(tip_name.text).override_failure_message(
			"TooltipName must equal first tooltip line for " + item_id).is_equal(_tr_item(item_id))
		assert_bool(tip_name.position.is_equal_approx(Vector2(14.0, 9.0))).override_failure_message(
			"TooltipName must align with TooltipText at (14,9)").is_true()
		# Panel size must remain measured from TooltipText/other lines, not TooltipName.
		var lines_w := 0.0
		var lines_h := 0.0
		for line_name in ["TooltipText", "TooltipBonus", "TooltipPenalty", "TooltipPrice"]:
			var lbl := tip.find_child(line_name, false, false) as Label
			if lbl != null and lbl.visible:
				lines_w = maxf(lines_w, lbl.size.x)
				lines_h += lbl.size.y
		assert_bool(absf(tip.size.x - (lines_w + 28.0)) <= 0.55).override_failure_message(
			"%s panel width changed by overlay" % item_id).is_true()
		assert_bool(absf(tip.size.y - (lines_h + 13.0)) <= 0.55).override_failure_message(
			"%s panel height changed by overlay" % item_id).is_true()
		_assert_color(tip_name.get_theme_color("font_color"), expected, item_id + " name")

	# Master (-13): pulsing orange (red=255, blue=0, green = masterColor*200).
	player.ClearMainInventory()
	player.GiveItem("PirateShipMountItem", 1)
	ui.RefreshAllHud()
	await get_tree().process_frame
	tip = await _hover_slot0(ui) as Control
	tip_name = tip.find_child("TooltipName", false, false) as Label if tip != null else null
	assert_bool(tip_name != null and tip_name.visible).override_failure_message(
		"Master mount item must show pulsing rarity overlay").is_true()
	if tip_name != null:
		var master_a := tip_name.get_theme_color("font_color")
		assert_bool(absf(master_a.r - 1.0) < 0.01 and absf(master_a.b) < 0.01).override_failure_message(
			"Master color must be 255, masterColor*200, 0, got %s" % str(master_a)).is_true()
		assert_bool(master_a.g >= -0.001 and master_a.g <= 200.0 / 255.0 + 0.01).is_true()
		await get_tree().create_timer(0.2).timeout
		await get_tree().process_frame
		var master_b := tip_name.get_theme_color("font_color")
		assert_bool(master_b.g >= -0.001 and master_b.g <= 200.0 / 255.0 + 0.01).is_true()
		assert_bool(not master_a.is_equal_approx(master_b)).override_failure_message(
			"Master name color must pulse over time").is_true()

	# Expert items (hoverItem.expert => rare -12): rainbow Disco color cycle.
	player.ClearMainInventory()
	player.GiveItem("EoCShield", 1)
	ui.RefreshAllHud()
	await get_tree().process_frame
	tip = await _hover_slot0(ui) as Control
	tip_name = tip.find_child("TooltipName", false, false) as Label if tip != null else null
	assert_bool(tip_name != null and tip_name.visible).override_failure_message(
		"Expert item must show rainbow rarity overlay").is_true()
	if tip_name != null:
		var disco_a := tip_name.get_theme_color("font_color")
		assert_bool(not disco_a.is_equal_approx(Color.WHITE)).is_true()
		await get_tree().create_timer(0.2).timeout
		await get_tree().process_frame
		var disco_b := tip_name.get_theme_color("font_color")
		assert_bool(not disco_a.is_equal_approx(disco_b)).override_failure_message(
			"Expert name color must cycle Disco RGB over time").is_true()

	await Helper.dispose_world(self, world)
