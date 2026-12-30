extends SceneTree

# Rendered Vulkan showcase for UI-SETTINGS-PANEL-DIMENSIONS-PARITY:
# 01: Settings Audio category with vanilla 710x520 outer panel and 315/305 columns.
# 02: Interface category switched, keeping vanilla column geometry.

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

func _outer_ok() -> bool:
	var panel := ui.find_child("Options", true, false) as NinePatchRect
	if panel == null:
		return false
	if not str(panel.texture.resource_path).ends_with("Inventory_Back13.png"):
		return false
	if panel.patch_margin_left != 10 or panel.patch_margin_top != 10:
		return false
	if not panel.size.is_equal_approx(Vector2(710, 520)):
		return false
	var vp := Vector2(root.size)
	var expected_scale: float = minf(vp.y / 982.0, vp.x / 780.0)
	var expected_pos := ((vp - Vector2(710, 520) * expected_scale) * 0.5).round()
	return panel.scale.is_equal_approx(Vector2.ONE * expected_scale) and panel.position.is_equal_approx(expected_pos)

func _rect_ok(name: String, pos: Vector2, size: Vector2) -> bool:
	var panel := ui.find_child(name, true, false) as NinePatchRect
	if panel == null:
		return false
	if str(panel.texture.resource_path) == "" or not str(panel.texture.resource_path).ends_with("Inventory_Back13.png"):
		return false
	if panel.patch_margin_left != 10 or panel.patch_margin_top != 10:
		return false
	return panel.position.is_equal_approx(pos) and panel.size.is_equal_approx(size)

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
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await process_frame
	await create_timer(0.4).timeout
	var button := ui.find_child("VanillaSettingsButton", true, false) as BaseButton
	if button != null:
		button.emit_signal("pressed")
	await process_frame
	await process_frame
	var outer_ok := _outer_ok()
	var columns_ok := _rect_ok("Categories", Vector2(30, 70), Vector2(315, 420)) and \
		_rect_ok("OptionsPage", Vector2(375, 70), Vector2(305, 420))
	var view := ui.find_child("IngameOptionsView", true, false) as Control
	var title_ok := view != null
	if view != null:
		var r0: Rect2 = view.LeftRowRectForTest(0)
		title_ok = absf(r0.position.x + r0.size.x * 0.5 - 187.5) <= 0.1 and \
			absf(r0.position.y + r0.size.y * 0.5 - 117.5) <= 0.1
	await shot("01_settings_audio_dimensions")
	var category := ui.find_child("Category_1", true, false) as BaseButton
	if category != null:
		category.emit_signal("pressed")
	await process_frame
	await process_frame
	var switched_ok := _rect_ok("OptionsPage", Vector2(375, 70), Vector2(305, 420))
	await shot("02_settings_interface_dimensions")
	print("Settings panel dimensions showcase complete: outer=%s columns=%s title=%s switched=%s" % [
		str(outer_ok), str(columns_ok), str(title_ok), str(switched_ok)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if outer_ok and columns_ok and title_ok and switched_ok else 1)
