extends SceneTree

# Rendered Vulkan showcase for UI-DRESSER-PANEL-POSITION-PARITY:
# 01: Dresser clothes window anchored at vanilla x=(screenWidth-510)/2, y=screenHeight/2+60.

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
	var panel_ok := false
	if opened and ui.DresserOpen:
		var panel := ui.find_child("DresserPanel", true, false) as NinePatchRect
		if panel != null:
			var vp := Vector2(root.size)
			var expected := Vector2(floorf((vp.x - 510.0) * 0.5), floorf(vp.y * 0.5 + 60.0))
			panel_ok = panel.position.is_equal_approx(expected) and panel.size.is_equal_approx(Vector2(510, 248))
	await shot("01_dresser_panel_vanilla_position")
	print("Dresser panel position showcase complete: placed=%s open=%s position=%s" % [
		str(placed), str(opened), str(panel_ok)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if placed and opened and panel_ok else 1)
