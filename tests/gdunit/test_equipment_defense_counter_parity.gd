extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for UI-EQUIPMENT-DEFENSE-COUNTER-VANILLA-PARITY:
# Main.DrawDefenseCounter / Main.DoUpdate_AnimateDiscoRGB.

func _spawn_world() -> Array:
	if DisplayServer.get_name() == "headless":
		get_tree().root.size = Vector2i(1536, 900)
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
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
	return [world, player]


func _color_near(actual: Color, expected: Color, tolerance: float = 0.01) -> bool:
	return absf(actual.r - expected.r) <= tolerance and absf(actual.g - expected.g) <= tolerance \
		and absf(actual.b - expected.b) <= tolerance and absf(actual.a - expected.a) <= tolerance


func test_defense_counter_layout_frames_animation_text_and_tooltip() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = world.get_node("MainGameUI")
	player.ClearMainInventory()
	for armor_id in ["IronHelmet", "IronChainmail", "IronGreaves"]:
		player.GiveItem(armor_id, 1)
		assert_bool(player.EquipSelectedArmor(armor_id)).override_failure_message(
			"EquipSelectedArmor failed for " + armor_id).is_true()
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	await get_tree().process_frame
	ui.set_process(false)

	var badge: Control = ui.find_child("DefenseBadge", true, false)
	assert_object(badge).override_failure_message("DefenseBadge missing").is_not_null()
	if badge == null:
		return
	var defense := int(player.EffectiveDefense)
	assert_int(defense).override_failure_message(
		"Iron set (2+3+2 + 2 set bonus) must give 9 defense").is_equal(9)
	var classic_reduction := int(ceil(defense * 0.5))
	var expert_reduction := int(ceil(defense * 0.75))
	var master_reduction := defense
	var equip7: Control = ui.find_child("EquipSlot_7", true, false)
	assert_object(equip7).is_not_null()
	assert_bool(badge.get_parent() == equip7.get_parent()).override_failure_message(
		"DefenseBadge must live on ArmorPage with equip slots").is_true()
	assert_vector(badge.size).override_failure_message("Vanilla hitbox is 52x48").is_equal(Vector2(52, 48))
	assert_int(int(badge.mouse_filter)).is_equal(int(Control.MOUSE_FILTER_STOP))

	# Main.DrawDefenseCounter: center = (inventoryX - 118, inventoryY + 26).
	var expected_center := Vector2(equip7.position.x - 10.0 - 47.0 - 47.0 - 14.0,
		equip7.position.y + 52.0 * 0.5)
	var actual_center: Vector2 = badge.position + badge.size * 0.5
	assert_vector(actual_center).override_failure_message(
		"Defense counter center mismatch: %s != %s" % [str(actual_center), str(expected_center)]).is_equal(expected_center)
	assert_vector(badge.ScaledFrameRect.position).override_failure_message(
		"Badge frame top-left").is_equal_approx(Vector2(3.9, 3.6), Vector2(0.01, 0.01))
	assert_vector(badge.ScaledFrameRect.size).override_failure_message(
		"Badge frame size 52x48 * 0.85").is_equal_approx(Vector2(44.2, 40.8), Vector2(0.01, 0.01))

	var label: Label = badge.find_child("Defense", true, false)
	assert_object(label).is_not_null()
	assert_str(label.text).override_failure_message("Defense text is raw statDefense").is_equal(str(defense))
	assert_int(label.get_theme_font_size("font_size")).is_equal(18)
	assert_int(label.get_theme_constant("outline_size")).is_equal(2)
	var font = label.get_theme_font("font")
	assert_bool(font is FontVariation and font.base_font is FontFile).is_true()
	if font is FontVariation and font.base_font is FontFile:
		assert_str(str(font.base_font.get_font_name())).override_failure_message(
			"Defense counter uses Mouse_Text").is_equal("Mouse_Text")
	assert_vector(label.scale).override_failure_message("inventoryScale 0.85").is_equal_approx(
		Vector2(0.85, 0.85), Vector2(0.001, 0.001))
	assert_vector(label.pivot_offset).is_equal(Vector2(26, 24))
	assert_vector(label.position).is_equal_approx(Vector2(0, 2.0 * 0.85), Vector2(0.001, 0.001))
	assert_vector(badge.TextVisualCenter).is_equal_approx(Vector2(26, 25.7), Vector2(0.01, 0.01))
	assert_vector(badge.TextScale).is_equal_approx(Vector2(0.85, 0.85), Vector2(0.001, 0.001))

	var def_word := str(TranslationServer.translate("Legacy.LegacyInterface.10"))
	var reduction_fmt := str(TranslationServer.translate("Main.UI.DefenseDamageReduction"))
	var expert_word := str(TranslationServer.translate("Main.UI.Expert"))
	var master_word := str(TranslationServer.translate("Main.UI.Master"))
	var legendary_word := str(TranslationServer.translate("Main.UI.Legendary"))

	# Classic: base column 0, no overlay, ceil(9 * 0.5) = 5, no tier line.
	world.SetWorldDifficulty("Classic")
	ui.SetDefenseCounterTimeForTest(0.75)
	assert_int(int(badge.BaseColumn)).is_equal(0)
	assert_float(float(badge.OverlayModulate.a)).override_failure_message(
		"Classic defense counter has no overlay").is_equal(0.0)
	assert_int(int(badge.DamageReduction)).is_equal(classic_reduction)
	assert_float(float(badge.PulseMultiplier)).is_equal_approx(1.0, 0.001)
	var classic_expected := str(defense) + " " + def_word + "\n" + reduction_fmt.replace("{0}", str(classic_reduction))
	assert_str(str(badge.DefenseTooltip)).override_failure_message(
		"Classic tooltip mismatch: %s" % str(badge.DefenseTooltip)).is_equal(classic_expected)

	# Expert: base column 1 + DiscoRGB overlay; 0.75s = 45 60Hz ticks -> (199,255,0),
	# pulse = 1; reduction ceil(9 * 0.75) = 7; Main.UI.Expert tier line.
	world.SetWorldDifficulty("Expert")
	ui.SetDefenseCounterTimeForTest(0.75)
	assert_int(int(badge.BaseColumn)).is_equal(1)
	assert_int(int(badge.OverlayColumn)).is_equal(1)
	assert_bool(_color_near(badge.OverlayModulate, Color(199.0 / 255.0, 1.0, 0.0, 1.0))).override_failure_message(
		"Expert DiscoRGB overlay at 0.75s: %s" % str(badge.OverlayModulate)).is_true()
	assert_int(int(badge.DamageReduction)).is_equal(expert_reduction)
	var expert_expected := str(defense) + " " + def_word + "\n" + reduction_fmt.replace("{0}", str(expert_reduction)) + "\n" + expert_word
	assert_str(str(badge.DefenseTooltip)).is_equal(expert_expected)

	# Pulse at t=0 is 0.4, multiplying RGB and alpha of the overlay.
	ui.SetDefenseCounterTimeForTest(0.0)
	assert_bool(_color_near(badge.OverlayModulate, Color(0.4, 0.0, 0.0, 0.4))).override_failure_message(
		"Expert overlay pulse at t=0: %s" % str(badge.OverlayModulate)).is_true()

	# Master: base column 2, orange pulse (255, g, 0), ceil(9 * 1) = 9, Main.UI.Master.
	world.SetWorldDifficulty("Master")
	ui.SetDefenseCounterTimeForTest(0.75)
	var wave := sin(0.75 / 6.0 * TAU)
	var master_g := (wave * 0.5 + 0.5) * 120.0 / 255.0
	assert_int(int(badge.BaseColumn)).is_equal(2)
	assert_bool(_color_near(badge.OverlayModulate, Color(1.0, master_g, 0.0, 1.0))).override_failure_message(
		"Master overlay at 0.75s: %s expected g=%s" % [str(badge.OverlayModulate), str(master_g)]).is_true()
	assert_int(int(badge.DamageReduction)).is_equal(master_reduction)
	var master_expected := str(defense) + " " + def_word + "\n" + reduction_fmt.replace("{0}", str(master_reduction)) + "\n" + master_word
	assert_str(str(badge.DefenseTooltip)).is_equal(master_expected)

	# Legendary: base column 2, LimeGreen lerp pulse, Main.UI.Legendary.
	world.SetWorldDifficulty("Legendary")
	ui.SetDefenseCounterTimeForTest(0.75)
	var lime := Color(50.0 / 255.0, 205.0 / 255.0, 50.0 / 255.0, 1.0)
	var legendary_expected_color := lime.lerp(lime * 0.8, wave)
	assert_int(int(badge.BaseColumn)).is_equal(2)
	assert_bool(_color_near(badge.OverlayModulate, legendary_expected_color)).override_failure_message(
		"Legendary overlay at 0.75s: %s vs %s" % [str(badge.OverlayModulate), str(legendary_expected_color)]).is_true()
	var legendary_expected := str(defense) + " " + def_word + "\n" + reduction_fmt.replace("{0}", str(master_reduction)) + "\n" + legendary_word
	assert_str(str(badge.DefenseTooltip)).is_equal(legendary_expected)

	# Hover over the 52x48 vanilla hitbox shows the defense tooltip lines.
	world.SetWorldDifficulty("Expert")
	ui.SetDefenseCounterTimeForTest(0.75)
	ui.set_process(true)
	await get_tree().process_frame
	badge.emit_signal("mouse_entered")
	var motion := InputEventMouseMotion.new()
	motion.position = badge.size * 0.5
	motion.global_position = badge.get_global_rect().get_center()
	badge.emit_signal("gui_input", motion)
	await get_tree().process_frame
	await get_tree().process_frame
	var tooltip: Control = ui.find_child("Tooltip", true, false)
	var tip_text: Label = ui.find_child("TooltipText", true, false)
	assert_bool(tooltip.visible).override_failure_message(
		"Defense counter hover must show tooltip").is_true()
	assert_str(tip_text.text).override_failure_message(
		"Defense tooltip text mismatch: %s" % tip_text.text).is_equal(expert_expected)
	world.SetWorldDifficulty("Classic")
