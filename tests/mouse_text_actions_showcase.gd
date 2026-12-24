extends SceneTree

# Rendered Vulkan showcase for UI-DRESSER-STYLIST-MOUSETEXT-ACTION-PARITY:
# 01: Dresser Change hovered (1.1 scale, Brown MouseText) after editing shirt color.
# 02: Stylist Hair Cancel hovered (1.1 scale, Brown) with priced enabled Hair Buy.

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

func _open_dresser() -> Array:
	var anchor: Vector3i = Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(3, 3, 0)
	var tool = world.Terrain.get_voxel_tool()
	for x in range(-1, 2):
		for y in range(-1, 2):
			tool.set_voxel(anchor + Vector3i(x, y, 0), 0)
		tool.set_voxel(anchor + Vector3i(x, -1, 0), world.GetBlockModel("Stone"))
	player.ClearMainInventory()
	player.GiveItem("GoldenDresser", 1)
	player.SelectItemById("GoldenDresser")
	if not player.PlaceSelectedBlockAt(anchor):
		return [false, null]
	var box: Node3D = get_nodes_in_group("storage_chests").back()
	player.global_position = box.global_position + Vector3(0, 0.5, 1.0)
	var camera := Camera3D.new()
	world.add_child(camera)
	camera.global_position = box.global_position + Vector3(0.7, 0.7, 2.0)
	camera.look_at(box.global_position + Vector3.UP * 0.22)
	camera.make_current()
	await process_frame
	await process_frame
	var lower: Vector2 = camera.unproject_position(box.global_position + Vector3.UP * 0.22)
	var opened: bool = player.TryToggleFixture(lower)
	await process_frame
	await process_frame
	return [opened, camera]

func _open_hair_window() -> bool:
	var stylist: Node = null
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc) and str(npc.TypeId) == "Stylist":
			stylist = npc
		elif is_instance_valid(npc):
			npc.global_position = player.global_position + Vector3(80.0, 0.0, 0.0)
	if stylist == null:
		return false
	stylist.global_position = player.global_position + Vector3(1.7, 0.0, -2.0)
	if stylist.has_node("Ai"):
		stylist.get_node("Ai").set_physics_process(false)
	stylist.set_physics_process(false)
	stylist.velocity = Vector3.ZERO
	await physics_frame
	await physics_frame
	player.SetThirdPersonView(false)
	var camera := root.get_camera_3d()
	camera.look_at(stylist.global_position + Vector3.UP * 0.35)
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
	var main_camera := root.get_camera_3d()
	var spawn_position := player.global_position

	var dresser: Array = await _open_dresser()
	var dresser_ok: bool = bool(dresser[0])
	var dresser_camera: Camera3D = dresser[1]
	var dresser_hover := false
	if dresser_ok and ui.DresserOpen:
		(ui.find_child("DresserBar0", true, false) as HSlider).value = 0.42
		var save := ui.find_child("DresserSave", true, false) as Button
		save.emit_signal("mouse_entered")
		dresser_hover = save != null and not save.disabled and save.scale.is_equal_approx(Vector2(1.1, 1.1)) \
			and save.get_theme_color("font_hover_color").is_equal_approx(Color(165.0 / 255.0, 42.0 / 255.0, 42.0 / 255.0, 1.0))
	await shot("01_dresser_mouse_text_hover")
	if dresser_ok and ui.DresserOpen:
		(ui.find_child("DresserCancel", true, false) as Button).emit_signal("pressed")
		await process_frame
		await process_frame
	if dresser_camera != null:
		dresser_camera.queue_free()
	if main_camera != null:
		main_camera.make_current()
	player.global_position = spawn_position
	await physics_frame
	await physics_frame
	await process_frame

	var hair_ok := await _open_hair_window()
	var hair_hover := false
	if hair_ok and ui.HairWindowOpen:
		(ui.find_child("HairSlot_4", true, false) as Button).emit_signal("pressed")
		await process_frame
		await process_frame
		var cancel := ui.find_child("HairCancel", true, false) as Button
		cancel.emit_signal("mouse_entered")
		hair_hover = cancel != null and cancel.scale.is_equal_approx(Vector2(1.1, 1.1))
	await shot("02_stylist_mouse_text_hover")
	print("MouseText actions showcase complete: dresser=%s hover=%s hair=%s hair_hover=%s" % [
		str(dresser_ok), str(dresser_hover), str(hair_ok), str(hair_hover)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if dresser_ok and dresser_hover and hair_ok and hair_hover else 1)
