extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for UI-COIN-AMMO-TITLE-VANILLA-PARITY:
# Vanilla Main.DrawInventory draws coin/ammo titles with:
#   ratio = MeasureString("Coins"/"Ammo") / MeasureString(localized)
#   scale = 0.75 * ratio
#   position = (496, 84 + (enH - enH*ratio)/2) / (532, ...)
# so rendered localized width always equals 0.75 * English label width.

func _logical_rect(ui: Control, node: Control) -> Rect2:
	var hud := ui.find_child("VanillaHudRoot", true, false) as Control
	var scale := hud.scale.x
	return Rect2(node.get_global_transform().origin / scale, node.size)

func test_coin_and_ammo_titles_use_vanilla_width_normalization() -> void:
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
	assert_bool(await Helper.wait_for_player_floor(self, player)).is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	player.set_physics_process(false)
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame

	for spec in [
		{"node": "CoinTitle", "matcher": "Coins", "x": 496.0},
		{"node": "AmmoTitle", "matcher": "Ammo", "x": 532.0},
	]:
		var label := ui.find_child(str(spec["node"]), true, false) as Label
		assert_object(label).override_failure_message("Missing " + str(spec["node"])).is_not_null()
		if label == null:
			continue
		var key := "Legacy.LegacyInterface." + ("26" if str(spec["node"]) == "CoinTitle" else "27")
		var raw := str(TranslationServer.translate(key))
		assert_str(label.text).override_failure_message(str(spec["node"]) + " not localized").is_equal(raw)
		var font := label.get_theme_font("font")
		assert_object(font).override_failure_message("Missing theme font for " + str(spec["node"])).is_not_null()
		if font == null:
			continue
		var english := font.get_string_size(str(spec["matcher"]), HORIZONTAL_ALIGNMENT_LEFT, -1, 18)
		var localized := font.get_string_size(label.text, HORIZONTAL_ALIGNMENT_LEFT, -1, 18)
		var ratio := english.x / localized.x
		var expected_scale := 0.75 * ratio
		assert_float(label.scale.x).override_failure_message(str(spec["node"]) + " scale x").is_equal_approx(expected_scale, 0.001)
		assert_float(label.scale.y).override_failure_message(str(spec["node"]) + " scale y").is_equal_approx(expected_scale, 0.001)
		assert_float(localized.x * label.scale.x).override_failure_message(
			str(spec["node"]) + " rendered width should be 0.75 * English width").is_equal_approx(0.75 * english.x, 1.0)
		var expected_y := 84.0 + (english.y - english.y * ratio) * 0.5
		var rect := _logical_rect(ui, label)
		assert_bool(rect.position.distance_to(Vector2(float(spec["x"]), expected_y)) < 0.85).override_failure_message(
			"%s position %s != (%s, %s)" % [str(spec["node"]), str(rect.position), str(spec["x"]), str(expected_y)]).is_true()

	ui.SetPlayerInventoryOpen(false)
	await get_tree().process_frame
	await Helper.dispose_world(self, world)
