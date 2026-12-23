extends SceneTree

# Rendered Vulkan showcase for UI-SETTINGS-BUTTON-VANILLA-PARITY:
# 01: inventory open, Settings button resting at DeathText 0.8 scale, anchor (W-110,H-20).
# 02: hovered Settings button at 0.96 scale after vanilla 0.02/frame animation.
# 03: inventory closed - Settings button hidden like DrawInterface_29_SettingsButton.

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
	player.Health = 400
	player.HealthMax = 400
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
	await _move_mouse(Vector2(640, 500))
	await create_timer(0.25).timeout
	var settings := ui.find_child("VanillaSettingsButton", true, false) as Button
	await shot("01_settings_button_rest")
	var rest_scale: float = float(ui.SettingsRenderScaleForTest)
	var rest_fits: bool = settings != null and root.get_visible_rect().encloses(settings.get_global_rect())
	if settings != null:
		await _move_mouse(settings.get_global_rect().get_center())
	await create_timer(0.35).timeout
	await shot("02_settings_button_hover")
	var hover_scale: float = float(ui.SettingsRenderScaleForTest)
	var hover_fits: bool = settings != null and root.get_visible_rect().encloses(settings.get_global_rect())
	await _move_mouse(Vector2(640, 500))
	ui.SetPlayerInventoryOpen(false)
	await process_frame
	await process_frame
	await shot("03_settings_button_inventory_closed")
	var hidden_ok: bool = not bool(ui.SettingsButtonVisibleInTreeForTest)
	var scale_ok: bool = hover_scale > rest_scale + 0.05
	print("Settings button parity showcase complete: rest=%.3f hover=%.3f hidden=%s rest_fit=%s hover_fit=%s" % [
		rest_scale, hover_scale, str(hidden_ok), str(rest_fits), str(hover_fits)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if hidden_ok and scale_ok and rest_fits and hover_fits else 1)
