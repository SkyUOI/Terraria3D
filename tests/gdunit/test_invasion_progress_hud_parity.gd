extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for UI-INVASION-PROGRESS-HUD-VANILLA-PARITY:
# Vanilla Main.DrawInvasionProgress alpha/scale curve, icon/title/color table,
# 200x45 wave panel, Dynamic title panel and MagicPixel/ColorBar progress bar.

const SPECS := [
	# icon, texture, title_key, r, g, b, progress, max, wave, has_wave
	[1, "Extra_8", "Legacy.LegacyInterface.83", 64, 109, 164, 500, 675, 14, true],
	[2, "Extra_12", "Legacy.LegacyInterface.84", 112, 86, 114, 100, 250, 10, true],
	[3, "Extra_79", "Main.DungeonDefenders2.InvasionProgressTitle", 88, 0, 160, 45, 100, 3, true],
	[4, "Extra_9", "Legacy.LegacyInterface.88", 94, 72, 131, 9, 100, 0, false],
	[5, "Extra_7", "Legacy.LegacyInterface.87", 173, 135, 140, 40, 100, 0, false],
	[6, "Extra_11", "Legacy.LegacyInterface.86", 148, 122, 72, 30, 100, 0, false],
	[7, "Extra_10", "Legacy.LegacyInterface.85", 165, 160, 155, 35, 100, 0, false],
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
	world.WorldEvents.SetRain(false)
	world.WorldEvents.set_process(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, ui]


func _close(actual: float, expected: float, message: String, epsilon: float = 0.01) -> void:
	assert_bool(absf(actual - expected) <= epsilon).override_failure_message(
		"%s: expected %.4f, got %.4f" % [message, expected, actual]).is_true()


func _vec_close(actual: Vector2, expected: Vector2, message: String, epsilon: float = 0.5) -> void:
	_close(actual.x, expected.x, message + ".x", epsilon)
	_close(actual.y, expected.y, message + ".y", epsilon)


func _color_close(actual: Color, expected: Color, message: String, epsilon: float = 0.01) -> void:
	_close(actual.r, expected.r, message + ".r", epsilon)
	_close(actual.g, expected.g, message + ".g", epsilon)
	_close(actual.b, expected.b, message + ".b", epsilon)
	_close(actual.a, expected.a, message + ".a", epsilon)


func _rect_center(rect: Rect2) -> Vector2:
	return rect.position + rect.size * 0.5


func test_invasion_progress_icons_layout_scale_colors_and_bar() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var ui: Control = holder[2]
	var hud: Control = ui.find_child("VanillaHudRoot", true, false)
	assert_object(hud).is_not_null()
	if hud == null:
		await Helper.dispose_world(self, world)
		return
	ui.set_process(false)
	var w: float = hud.size.x
	var h: float = hud.size.y

	for name in ["Extra_8", "Extra_12", "Extra_7", "Extra_9", "Extra_10", "Extra_11", "Extra_79"]:
		assert_bool(ResourceLoader.exists("res://resources/images/%s.png" % name)).override_failure_message(
			"Missing vanilla invasion icon texture " + name).is_true()

	var layer: Control = ui.find_child("InvasionProgressHud", true, false)
	var title_panel: Control = ui.find_child("InvasionTitlePanel", true, false)
	var wave_panel: Control = ui.find_child("InvasionWavePanel", true, false)
	var title_back: Control = ui.find_child("TitleBack", true, false)
	var wave_back: Control = ui.find_child("WaveBack", true, false)
	var title_icon: Control = ui.find_child("InvasionIcon", true, false)
	var title_label: Label = ui.find_child("InvasionTitle", true, false)
	var wave_label: Label = ui.find_child("WaveLabel", true, false)
	var wave_bar: Control = ui.find_child("WaveBar", true, false)
	var fill: Control = ui.find_child("WaveBarFill", true, false)
	var tip: Control = ui.find_child("WaveBarTip", true, false)
	var remainder: Control = ui.find_child("WaveBarRemainder", true, false)
	for node in [layer, title_panel, wave_panel, title_back, wave_back, title_icon, title_label,
			wave_label, wave_bar, fill, tip, remainder]:
		assert_object(node).is_not_null()
	if layer == null or title_panel == null or wave_panel == null or title_label == null:
		await Helper.dispose_world(self, world)
		return

	# Wave background color: new Color(63,65,151,255) * 0.785f.
	var expected_wave_color := Color(63.0 / 255.0 * 0.785, 65.0 / 255.0 * 0.785,
		151.0 / 255.0 * 0.785, 0.785)
	_color_close((wave_back as CanvasItem).self_modulate, expected_wave_color, "WaveBack vanilla color")
	_color_close((fill as ColorRect).color, Color(1.0, 241.0 / 255.0, 51.0 / 255.0, 1.0), "fill color")
	_color_close((tip as ColorRect).color, Color(1.0, 165.0 / 255.0, 0.0, 127.0 / 255.0), "orange tip color")
	_color_close((remainder as ColorRect).color, Color.BLACK, "black remainder color")
	assert_vector(wave_bar.position).is_equal(Vector2(11, 22.5))
	assert_vector(wave_bar.size).is_equal(Vector2(178, 16))
	assert_int(title_label.get_theme_font_size("font_size")).is_equal(18)
	assert_int(wave_label.get_theme_font_size("font_size")).is_equal(18)
	assert_vector(title_label.scale).is_equal(Vector2(0.9, 0.9))

	for spec in SPECS:
		var icon: int = int(spec[0])
		var texture: String = str(spec[1])
		var title_key: String = str(spec[2])
		var r: int = int(spec[3])
		var g: int = int(spec[4])
		var b: int = int(spec[5])
		var progress: int = int(spec[6])
		var max_value: int = int(spec[7])
		var wave: int = int(spec[8])
		var has_wave: bool = bool(spec[9])
		var frac: float = float(progress) / float(max_value)
		var pct: int = int(float(progress) * 100.0 / float(max_value))
		ui.SetInvasionProgressPresentationForTest(icon, progress, max_value, wave, 1.0)
		await get_tree().process_frame

		assert_int(int(ui.InvasionProgressIconIndexForTest)).is_equal(icon)
		assert_bool(bool(layer.visible)).is_true()
		_close(float(layer.modulate.a), 1.0, "alpha=1 layer modulate")
		assert_bool(str(ui.InvasionProgressIconTexture).ends_with(texture + ".png")).override_failure_message(
			"icon %d expected %s got %s" % [icon, texture, str(ui.InvasionProgressIconTexture)]).is_true()
		assert_str(str(ui.InvasionProgressTitleText)).is_equal(
			str(TranslationServer.translate(title_key)))
		var expected_wave_text: String
		if has_wave:
			expected_wave_text = str(TranslationServer.translate("Main.Game.WaveMessage")).format([wave, "%d%%" % pct])
		else:
			expected_wave_text = str(TranslationServer.translate("Main.Game.WaveCleared")).format(["%d%%" % pct])
		assert_str(str(ui.InvasionProgressWaveText)).is_equal(expected_wave_text)
		_close(float(ui.InvasionProgressFraction), frac, "fraction icon %d" % icon, 0.001)

		# Title/icon background tint = new Color(r,g,b) * 0.5f.
		_color_close((title_back as CanvasItem).self_modulate,
			Color(r / 255.0 * 0.5, g / 255.0 * 0.5, b / 255.0 * 0.5, 0.5),
			"TitleBack tint icon %d" % icon)

		# Vanilla 200x45 wave panel centered at (W-120, H-40).
		_vec_close(wave_panel.scale, Vector2.ONE, "wave panel scale at alpha 1")
		_vec_close(wave_panel.size, Vector2(200, 45), "wave panel base size")
		_vec_close(wave_panel.get_rect().size, Vector2(200, 45), "wave panel rect size")
		_vec_close(_rect_center(ui.InvasionWavePanelRectForTest), Vector2(w - 120, h - 40),
			"wave panel center", 1.0)

		# MagicPixel bar: base left 16.5, width 169, y 26.5, height 8.
		var fill_w: float = 169.0 * frac
		_vec_close(fill.position, Vector2(16.5, 26.5), "fill position", 0.05)
		_vec_close(fill.size, Vector2(fill_w, 8.0), "fill size", 0.05)
		_vec_close(remainder.position, Vector2(16.5 + fill_w, 26.5), "remainder position", 0.05)
		_vec_close(remainder.size, Vector2(169.0 * (1.0 - frac), 8.0), "remainder size", 0.05)
		_vec_close(tip.position, Vector2(16.5 + fill_w - 2.0, 26.5), "tip position", 0.05)
		_vec_close(tip.size, Vector2(2.0, 8.0), "tip size")
		var wave_anchor_y: float = 30.5 if has_wave else 26.5
		_close(wave_label.position.y, wave_anchor_y - 24.0 - 5.0, "wave label bottom anchor icon %d" % icon, 0.05)

		# Dynamic title panel: base size (MeasureText.X + 44, MeasureText.Y + 6),
		# centered at (W - num13, H - 80), num13 = 120 + max(0, textWidth - 200).
		var native: Vector2 = ui.InvasionTitleNativeSizeForTest
		var base_w: float = native.x + 44.0
		var base_h: float = native.y + 6.0
		var num13: float = 120.0 + maxf(0.0, native.x - 200.0)
		_vec_close(title_panel.size, Vector2(base_w, base_h), "title panel base size")
		_vec_close(_rect_center(ui.InvasionTitlePanelRectForTest), Vector2(w - num13, h - 80),
			"title panel center icon %d" % icon, 1.0)
		_vec_close(title_icon.size, Vector2(25.6, 25.6), "icon draw size 32*0.8")
		_vec_close(title_icon.position, Vector2(8.0, base_h * 0.5 - 12.8), "icon position")
		_close(title_label.position.x + title_label.size.x * title_label.scale.x, base_w - 22.0,
			"title label right anchor", 0.05)
		_close(title_label.position.y, base_h * 0.5 - native.y * 0.4 * 0.9, "title label y anchor", 0.05)

	# Alpha curve num = 0.5 + alpha * 0.5: objects scale around fixed anchors.
	ui.SetInvasionProgressPresentationForTest(5, 40, 100, 0, 0.4)
	await get_tree().process_frame
	var num := 0.5 + 0.4 * 0.5
	_close(float(layer.modulate.a), 0.4, "layer alpha 0.4")
	_vec_close(wave_panel.scale, Vector2(num, num), "wave panel scale at alpha 0.4", 0.001)
	_vec_close(ui.InvasionWavePanelRectForTest.size, Vector2(200.0 * num, 45.0 * num),
		"wave panel visual size at alpha 0.4", 0.1)
	_vec_close(_rect_center(ui.InvasionWavePanelRectForTest), Vector2(w - 120, h - 40),
		"wave panel center stays fixed on scale", 1.0)
	_vec_close(ui.InvasionTitlePanelRectForTest.size, title_panel.size * num,
		"title panel visual size at alpha 0.4", 0.1)
	_vec_close(title_panel.scale, Vector2(num, num), "title panel scale at alpha 0.4", 0.001)
	# Scaling the panel does not alter local bar geometry (it is drawn in base pixels).
	_vec_close(fill.position, Vector2(16.5, 26.5), "fill local geometry unaffected by panel scale", 0.05)
	_vec_close(fill.size, Vector2(169.0 * 0.4, 8.0), "fill local width at 40%", 0.05)

	ui.SetInvasionProgressPresentationForTest(5, 40, 100, 0, 0.0)
	await get_tree().process_frame
	assert_bool(bool(layer.visible)).is_false()

	# Real event path: Frost Legion starts with icon 5 (Extra_7, Legacy 87, Cleared 0%).
	ui.set_process(true)
	var events = world.WorldEvents
	events.StartFrostLegion()
	for _i in range(25):
		await get_tree().process_frame
	assert_bool(bool(ui.InvasionProgressHudVisible)).override_failure_message(
		"Frost Legion should show invasion progress HUD").is_true()
	assert_int(int(ui.InvasionProgressIconIndexForTest)).is_equal(5)
	assert_bool(str(ui.InvasionProgressIconTexture).ends_with("Extra_7.png")).is_true()
	assert_str(str(ui.InvasionProgressTitleText)).is_equal(
		str(TranslationServer.translate("Legacy.LegacyInterface.87")))
	assert_bool(str(ui.InvasionProgressWaveText).contains("0%")).is_true()
	assert_bool(float(ui.InvasionProgressAlphaForTest) > 0.9).is_true()
	for _i in range(140):
		events.NotifyFrostEnemyKilled(143)
	for _i in range(25):
		await get_tree().process_frame
	assert_bool(bool(ui.InvasionProgressHudVisible)).override_failure_message(
		"Frost Legion HUD should hide after completion fade").is_false()

	await Helper.dispose_world(self, world)
