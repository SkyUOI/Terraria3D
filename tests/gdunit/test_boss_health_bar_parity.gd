extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for UI-BOSS-BAR-TEXT-VANILLA-PARITY:
# BigProgressBarHelper.DrawHealthText uses FontAssets.ItemStack (1:1 line height 24),
# area center (260,35) with ±5 anchors at (255, 260, 265) and line top y=24.
# DrawFancyBar draws the boss head at top-left (4,20).
# TwinsBigProgressBar sums the health of both living twins (NPC 125 + 126).

func _spawn_world() -> Array:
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


func _clear_bosses() -> void:
	for group in ["boss", "boss_minion", "boss_part", "boss_projectile", "dropped_item"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame


func _spawn_boss(world: Node, player: CharacterBody3D, type_id: String, offset: Vector3) -> Node:
	var boss = world.SpawnManager.SpawnBossAt(type_id, player.global_position + offset)
	if boss != null:
		await get_tree().physics_frame
		await get_tree().physics_frame
		if is_instance_valid(boss):
			boss.set_physics_process(false)
	return boss


func _bar(world: Node) -> Control:
	return world.get_node("MainGameUI").find_child("BossHealthBar", true, false)


func test_health_text_uses_item_stack_font_and_vanilla_anchors() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _clear_bosses()
	var eye := await _spawn_boss(world, player, "EyeOfCthulhu", Vector3(0.0, 4.0, -9.0))
	assert_object(eye).override_failure_message("EyeOfCthulhu failed to spawn").is_not_null()
	if eye == null:
		return
	eye.Health.MaxHealth = 2800
	eye.Health.CurrentHealth = 700
	await get_tree().process_frame
	await get_tree().process_frame
	var bar := _bar(world)
	assert_object(bar).override_failure_message("BossHealthBar missing").is_not_null()
	if bar == null:
		return
	assert_bool(bar.visible).is_true()
	var current: Label = bar.find_child("Current", true, false)
	var separator: Label = bar.find_child("Separator", true, false)
	var maximum: Label = bar.find_child("Maximum", true, false)
	assert_object(current).is_not_null()
	assert_object(separator).is_not_null()
	assert_object(maximum).is_not_null()
	if current == null or separator == null or maximum == null:
		return
	assert_str(current.text).override_failure_message("Boss current health text").is_equal("700")
	assert_str(separator.text).override_failure_message("Boss separator text").is_equal("/")
	assert_str(maximum.text).override_failure_message("Boss max health text").is_equal("2800")
	assert_int(bar.FillWidth).override_failure_message("Boss bar fill width").is_equal(114)

	var hud_scale: float = bar.get_global_transform().get_scale().x
	for label in [current, separator, maximum]:
		var font = label.get_theme_font("font")
		assert_bool(font is FontFile).override_failure_message("Boss bar text must use Item_Stack bitmap font").is_true()
		if font is FontFile:
			assert_str(str(font.get_font_name())).override_failure_message("Boss bar font family").is_equal("Item_Stack")
		assert_int(label.get_theme_font_size("font_size")).override_failure_message("Item_Stack native size 16").is_equal(16)
		assert_int(label.get_theme_constant("outline_size")).override_failure_message("2px black border").is_equal(2)
		assert_bool(label.get_theme_color("font_color").is_equal_approx(Color.WHITE)).is_true()
		assert_bool(label.get_theme_color("font_outline_color").is_equal_approx(Color.BLACK)).is_true()
		assert_float(label.size.y).is_equal_approx(24.0, 0.05)
		assert_float(label.global_position.y).is_equal_approx(bar.global_position.y + 24.0 * hud_scale, 0.05)

	# Vanilla anchors: area.Center.X=260, current right edge=255, separator center=260,
	# max left edge=265, with area top at relative y=24.
	assert_vector(current.position).is_equal(Vector2(135, 24))
	assert_vector(separator.position).is_equal(Vector2(244, 24))
	assert_vector(maximum.position).is_equal(Vector2(265, 24))
	assert_float(current.global_position.x + current.size.x * hud_scale).is_equal_approx(
		bar.global_position.x + 255.0 * hud_scale, 0.05)
	assert_float(separator.global_position.x + separator.size.x * 0.5 * hud_scale).is_equal_approx(
		bar.global_position.x + 260.0 * hud_scale, 0.05)
	assert_float(maximum.global_position.x).is_equal_approx(bar.global_position.x + 265.0 * hud_scale, 0.05)
	# DrawHealthText origin uses int center.X/y line top: head icon top-left (4,20).
	assert_vector(Vector2(bar.HeadIconTopLeftX, bar.HeadIconTopLeftY)).is_equal(Vector2(4, 20))
	eye.queue_free()
	await get_tree().process_frame


func test_twins_combined_health_matches_vanilla_progress_bar() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _clear_bosses()
	var rein := await _spawn_boss(world, player, "Retinazer", Vector3(-2.0, 4.0, -9.0))
	var spaz := await _spawn_boss(world, player, "Spazmatism", Vector3(2.0, 4.0, -9.0))
	assert_object(rein).is_not_null()
	assert_object(spaz).is_not_null()
	if rein == null or spaz == null:
		return
	rein.Health.MaxHealth = 14000
	rein.Health.CurrentHealth = 5000
	spaz.Health.MaxHealth = 16000
	spaz.Health.CurrentHealth = 9000
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(rein.DisplayHealthMax).override_failure_message("Twins max must sum both eyes").is_equal(30000)
	assert_int(rein.DisplayHealthCurrent).override_failure_message("Twins current must sum both eyes").is_equal(14000)
	assert_int(spaz.DisplayHealthMax).is_equal(30000)
	assert_int(spaz.DisplayHealthCurrent).is_equal(14000)
	var bar := _bar(world)
	assert_bool(bar.visible).is_true()
	var current: Label = bar.find_child("Current", true, false)
	var maximum: Label = bar.find_child("Maximum", true, false)
	assert_str(current.text).is_equal("14000")
	assert_str(maximum.text).is_equal("30000")
	assert_int(bar.FillWidth).override_failure_message("Twins fill 456*14000/30000 rounded even").is_equal(212)

	# When one twin dies, the remaining bar shows only the surviving twin's health.
	spaz.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(rein.DisplayHealthMax).override_failure_message("Single twin max").is_equal(14000)
	assert_int(rein.DisplayHealthCurrent).override_failure_message("Single twin current").is_equal(5000)
	await get_tree().process_frame
	assert_str(current.text).is_equal("5000")
	assert_str(maximum.text).is_equal("14000")
	assert_int(bar.FillWidth).is_equal(162)
