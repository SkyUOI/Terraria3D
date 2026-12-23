extends SceneTree

# Rendered Vulkan showcase for UI-MINIMAP-CORNER-FRAME-VANILLA-PARITY:
# 01: inventory open, Default MinimapFrame corner with Reset hover overlay and mode bar.
# 02: hover MapMode_0 (fullscreen map toggle) showing vanilla Map_4 hover texture at alpha 255.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control
var map: Control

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

func _move_mouse(pos: Vector2) -> void:
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	Input.warp_mouse(pos)
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	Input.parse_input_event(motion)
	root.push_input(motion, true)
	await process_frame
	await process_frame

func _hover_node(node: Control) -> void:
	if node == null:
		return
	await _move_mouse(node.get_global_rect().get_center())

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
	player.HealthMax = 400
	player.Health = 400
	player.ManaMax = 200
	player.Mana = 200
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	ui.visible = true
	await create_timer(1.5).timeout
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await process_frame
	map = ui.find_child("MinimapWidget", true, false)
	var reset: Control = (map.find_child("Reset", true, false) as Control) if map != null else null
	await _hover_node(reset)
	await shot("01_minimap_corner_reset_hover")
	var mode0: Control = (map.find_child("MapMode_0", true, false) as Control) if map != null else null
	await _hover_node(mode0)
	await shot("02_minimap_mode_bar_hover")
	var hover_ok: bool = map != null and absf(float(map.ModeButtonAlphaForTest(0)) - 1.0) < 0.01
	print("Minimap corner parity showcase complete: map=%s hover_mode0=%s" % [str(map != null), str(hover_ok)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if map != null and hover_ok else 1)
