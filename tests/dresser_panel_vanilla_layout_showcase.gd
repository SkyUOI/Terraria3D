extends SceneTree

# Rendered Vulkan showcase for UI-DRESSER-PANEL-VANILLA-LAYOUT-COLORS:
# 01: 462x163 vanilla clothes window with preview box, six colour targets,
#     three Hue/ColorBar sliders and Change/Cancel MouseText.
# 02: live colour edit with the preview and Change enabled.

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
	var anchor: Vector3i = Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(3, 3, 0)
	var tool = world.Terrain.get_voxel_tool()
	for x in range(-1, 2):
		for y in range(-1, 2):
			tool.set_voxel(anchor + Vector3i(x, y, 0), 0)
		tool.set_voxel(anchor + Vector3i(x, -1, 0), world.GetBlockModel("Stone"))
	player.ClearMainInventory()
	player.GiveItem("GoldenDresser", 1)
	player.SelectItemById("GoldenDresser")
	var placed: bool = player.PlaceSelectedBlockAt(anchor)
	var box: Node3D = null
	if placed:
		box = get_nodes_in_group("storage_chests").back()
	var opened := false
	if box != null:
		player.global_position = box.global_position + Vector3(0, 0.5, 1.0)
		var camera := Camera3D.new()
		world.add_child(camera)
		camera.global_position = box.global_position + Vector3(0.7, 0.7, 2.0)
		camera.look_at(box.global_position + Vector3.UP * 0.22)
		camera.make_current()
		await process_frame
		await process_frame
		var lower: Vector2 = camera.unproject_position(box.global_position + Vector3.UP * 0.22)
		opened = player.TryToggleFixture(lower)
		await process_frame
		await process_frame
	var layout_ok := false
	if opened and ui.DresserOpen:
		var panel := ui.find_child("DresserPanel", true, false) as NinePatchRect
		var bar0 := ui.find_child("DresserBar0", true, false) as HSlider
		var bar1 := ui.find_child("DresserBar1", true, false) as HSlider
		var bar2 := ui.find_child("DresserBar2", true, false) as HSlider
		var save := ui.find_child("DresserSave", true, false) as Button
		var expected := Vector2(floorf((root.size.x - 462.0) * 0.5), floorf(root.size.y * 0.5 + 60.0))
		layout_ok = panel != null and panel.size.is_equal_approx(Vector2(462, 163)) \
			and panel.position.is_equal_approx(expected) \
			and bar0 != null and bar1 != null and bar2 != null \
			and bar0.position.is_equal_approx(Vector2(22, 16)) \
			and bar1.position.is_equal_approx(Vector2(22, 42)) \
			and bar2.position.is_equal_approx(Vector2(22, 68)) \
			and save != null and save.disabled
	await shot("01_dresser_vanilla_clothes_window")
	var edited := false
	if opened and ui.DresserOpen:
		(ui.find_child("DresserUndershirt", true, false) as Button).pressed.emit()
		(ui.find_child("DresserBar0", true, false) as HSlider).value = 0.55
		(ui.find_child("DresserBar1", true, false) as HSlider).value = 0.72
		(ui.find_child("DresserBar2", true, false) as HSlider).value = 0.58
		var save := ui.find_child("DresserSave", true, false) as Button
		edited = save != null and not save.disabled
	await shot("02_dresser_vanilla_colors_edited")
	print("Dresser vanilla layout showcase complete: placed=%s open=%s layout=%s edited=%s" % [
		str(placed), str(opened), str(layout_ok), str(edited)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if placed and opened and layout_ok and edited else 1)
