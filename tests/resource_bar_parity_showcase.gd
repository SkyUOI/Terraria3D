extends SceneTree

# Rendered Vulkan showcase for UI-FANCYCLASSIC-RESOURCE-BARS-PARITY:
# 01: full 400/400 HP (20 hearts, 2 rows) and 200/200 mana (10 taller Star_A/B/C column).
# 02: 130/400 HP + 55/200 mana with MouseText heart hover at cursor.
# 03: component-level Life Fruit 500 max (20 golden Heart_Fill_B), 280/500 partial and 90/120 mana.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control
var hearts
var stars

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.3).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func _move_mouse(pos: Vector2) -> void:
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	Input.warp_mouse(pos)
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	root.push_input(motion, true)
	await process_frame
	await process_frame

func _heart_global_point(local: Vector2) -> Vector2:
	return hearts.position + local * hearts.scale

func run() -> void:
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	hearts = ui.Hearts
	stars = ui.Stars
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
	player.set_physics_process(false)
	player.SpecialEquip.ClearAccessoriesForTest()
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	ui.visible = true
	await create_timer(1.3).timeout

	player.HealthMax = 400
	player.Health = 400
	player.ManaMax = 200
	player.Mana = 200
	await process_frame
	await process_frame
	await shot("01_full_400hp_200mana")

	player.Health = 130
	player.Mana = 55
	await process_frame
	await process_frame
	await _move_mouse(_heart_global_point(Vector2(14, 15)))
	await shot("02_partial_130hp_55mana_heart_hover")
	var heart_hover_ok: bool = bool(hearts.HoverLabelVisibleForTest) and str(hearts.HoverLabelTextForTest) == "130/400"
	var star_hover_pos: Vector2 = stars.position + Vector2(15, 14) * stars.scale
	await _move_mouse(star_hover_pos)
	await shot("03_partial_star_hover")
	var star_hover_text := str(stars.HoverLabelTextForTest)
	var star_hover_ok: bool = bool(stars.HoverLabelVisibleForTest) and star_hover_text.ends_with("/200") \
		and int(star_hover_text.split("/")[0]) >= 55
	# Component-only Life Fruit preview (gameplay Life Fruit is still not implemented).
	await _move_mouse(Vector2(12, 12))
	ui.set_process(false)
	hearts.SetVitals(280, 500, 500)
	stars.SetMana(90, 120)
	await process_frame
	await _move_mouse(_heart_global_point(Vector2(14, 15)))
	await shot("04_lifefruit_500max_golden")
	var golden_ok: bool = int(hearts.PanelCountForTest) == 20 and int(hearts.LifeFruitCountForTest) == 20 \
		and str(hearts.FillSpriteAtForTest(0)) == "Heart_Fill_B"
	print("Resource bar parity showcase complete: heart_hover=%s star_hover=%s golden=%s" % [
		str(heart_hover_ok), str(star_hover_ok), str(golden_ok)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if heart_hover_ok and star_hover_ok and golden_ok else 1)
