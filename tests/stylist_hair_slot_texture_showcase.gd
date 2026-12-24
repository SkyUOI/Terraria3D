extends SceneTree

# Rendered Vulkan showcase for UI-STYLIST-HAIR-SLOT-TEXTURE-PARITY:
# 01: Stylist hair window with 15 slots using Inventory_Back14/8 tinted (200,200,200,200).
# 02: HairSlot_3 hovered, showing the vanilla PanelBorder spliced in Color(255,231,69).

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control

const SLOT_BACK := Color(200.0 / 255.0, 200.0 / 255.0, 200.0 / 255.0, 200.0 / 255.0)
const HOVER_GOLD := Color(255.0 / 255.0, 231.0 / 255.0, 69.0 / 255.0, 1.0)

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
	var slots_ok := window_ok
	var selected_ok := window_ok
	var hover_ok := false
	if window_ok:
		var selected_style := int(ui.HairWindowSelectedStyle)
		var selected_count := 0
		for i in range(15):
			var slot := ui.find_child("HairSlot_%d" % i, true, false) as Button
			if slot == null or not slot.is_visible_in_tree():
				slots_ok = false
				continue
			var back := slot.find_child("Back", true, false) as TextureRect
			var preview := slot.find_child("Preview", true, false) as TextureRect
			var hover := slot.find_child("HoverBorder", true, false) as NinePatchRect
			if back == null or preview == null or hover == null:
				slots_ok = false
				continue
			if not back.self_modulate.is_equal_approx(SLOT_BACK):
				slots_ok = false
			if not preview.position.is_equal_approx(Vector2(6, 4)):
				slots_ok = false
			if not hover.size.is_equal_approx(Vector2(52, 52)) or hover.patch_margin_left != 13 or hover.patch_margin_top != 13:
				slots_ok = false
			if not hover.self_modulate.is_equal_approx(HOVER_GOLD):
				slots_ok = false
			var selected := int(ui.HairWindowStyleAt(i)) + 1 == selected_style
			var expected_file := "Inventory_Back14.png" if selected else "Inventory_Back8.png"
			if back.texture == null or str(back.texture.resource_path).get_file() != expected_file:
				selected_ok = false
			if selected:
				selected_count += 1
		if selected_count != 1:
			selected_ok = false
	await shot("01_stylist_hair_window_slots")
	if window_ok:
		var hover_slot := ui.find_child("HairSlot_3", true, false) as Button
		if hover_slot != null:
			var hover_border := hover_slot.find_child("HoverBorder", true, false) as NinePatchRect
			hover_slot.emit_signal("mouse_entered")
			await process_frame
			hover_ok = hover_border != null and hover_border.visible
			await shot("02_stylist_hair_window_hover")
	print("Stylist hair slot texture showcase complete: window=%s slots=%s selected=%s hover=%s" % [
		str(window_ok), str(slots_ok), str(selected_ok), str(hover_ok)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if window_ok and slots_ok and selected_ok and hover_ok else 1)
