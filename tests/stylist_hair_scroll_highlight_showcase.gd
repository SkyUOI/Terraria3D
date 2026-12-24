extends SceneTree

# Rendered Vulkan showcase for UI-STYLIST-HAIR-SCROLL-AND-BAR-HIGHLIGHT-PARITY:
# 01: vanilla RecLeft/RecRight scroll arrows and hair bars.
# 02: HairHueBar hovered with Slider_Highlight gold overlay and scrolled page.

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

func _find_npc(type_id: String) -> Node:
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc) and str(npc.TypeId) == type_id:
			return npc
	return null

func _open_stylist_hair_window() -> bool:
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc) and npc != _find_npc("Stylist"):
			npc.global_position = player.global_position + Vector3(80.0, 0.0, 0.0)
	var npc := _find_npc("Stylist")
	if npc == null:
		return false
	npc.global_position = player.global_position + Vector3(1.7, 0.0, -2.0)
	if npc.has_node("Ai"):
		npc.get_node("Ai").set_physics_process(false)
	npc.set_physics_process(false)
	npc.velocity = Vector3.ZERO
	await physics_frame
	await physics_frame
	player.SetThirdPersonView(false)
	var camera := root.get_camera_3d()
	camera.look_at(npc.global_position + Vector3.UP * 0.35)
	await process_frame
	await process_frame
	if not ui.TryTalkAt(root.get_visible_rect().size * 0.5):
		return false
	await process_frame
	var hair_btn := ui.find_child("HairStyle", true, false) as BaseButton
	if hair_btn == null:
		return false
	hair_btn.emit_signal("pressed")
	await process_frame
	await process_frame
	return bool(ui.HairWindowOpen)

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
	await process_frame
	await process_frame
	await create_timer(0.4).timeout
	var window_ok := await _open_stylist_hair_window()
	var arrows_ok := window_ok
	var highlights_ok := window_ok
	if window_ok:
		var prev := ui.find_child("HairPrev", true, false) as TextureButton
		var next := ui.find_child("HairNext", true, false) as TextureButton
		arrows_ok = prev != null and next != null \
			and prev.texture_normal != null and str(prev.texture_normal.resource_path).ends_with("RecLeft.png") \
			and next.texture_normal != null and str(next.texture_normal.resource_path).ends_with("RecRight.png") \
			and prev.position.is_equal_approx(Vector2(216, 92)) \
			and next.position.is_equal_approx(Vector2(512, 92)) \
			and not prev.is_visible_in_tree() and next.is_visible_in_tree()
		for bar_name in ["HairHueBar", "HairSaturationBar", "HairLightnessBar"]:
			var bar := ui.find_child(bar_name, true, false) as Control
			var highlight := bar.find_child("Highlight", true, false) as TextureRect if bar != null else null
			if highlight == null or highlight.texture == null \
				or not str(highlight.texture.resource_path).ends_with("Slider_Highlight.png") \
				or not highlight.position.is_equal_approx(Vector2(4, 4)) or highlight.visible:
				highlights_ok = false
	await shot("01_stylist_hair_scroll_buttons")
	if window_ok:
		var next := ui.find_child("HairNext", true, false) as TextureButton
		if next != null:
			next.emit_signal("pressed")
			await process_frame
			await process_frame
		var hue := ui.find_child("HairHueBar", true, false) as Control
		if hue != null:
			hue.emit_signal("mouse_entered")
		await process_frame
	await shot("02_stylist_hair_bar_highlight")
	print("Stylist hair scroll/highlight showcase complete: window=%s arrows=%s highlights=%s" % [
		str(window_ok), str(arrows_ok), str(highlights_ok)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if window_ok and arrows_ok and highlights_ok else 1)
