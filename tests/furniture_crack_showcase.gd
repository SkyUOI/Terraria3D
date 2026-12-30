extends SceneTree

# Rendered showcase for MINING-FURNITURE-CRACK-FEEDBACK:
# 01: ObsidianVase after two CopperPickaxe hits showing vanilla TileCracks stage 2 overlay.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D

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
	var ui = world.get_node("MainGameUI")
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
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	ui.visible = false
	await create_timer(0.6).timeout

	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var cell := Vector3i(base.x + 3, base.y + 40, base.z + 4)
	var tool = world.Terrain.get_voxel_tool()
	for _i in range(240):
		if tool.is_area_editable(AABB(Vector3(cell.x - 4, cell.y - 3, cell.z - 4), Vector3(12, 10, 10))):
			break
		await physics_frame
	for x in range(cell.x - 4, cell.x + 5):
		for y in range(cell.y - 3, cell.y + 7):
			for z in range(cell.z - 4, cell.z + 5):
				tool.set_voxel(Vector3i(x, y, z), 0)
	var stone := int(world.GetBlockModel("Stone"))
	for dx in range(-1, 2):
		for dy in range(-2, 0):
			tool.set_voxel(cell + Vector3i(dx, dy, 0), stone)
	tool = null

	player.ClearMainInventory()
	player.GiveItem("GoldenTable", 1)
	player.SelectItemById("GoldenTable")
	if not player.PlaceSelectedBlockAt(cell):
		print("Furniture crack showcase setup failed at ", cell)
		quit(1)
		return
	await process_frame
	var vase: Node3D = null
	for node in get_nodes_in_group("floor_models"):
		if is_instance_valid(node) and str(node.FurnitureId) == "GoldenTable" and node.VoxelPos == cell:
			vase = node
			break
	if vase != null:
		player.HitVoxelWithTool(cell, "CopperPickaxe")
		player.HitVoxelWithTool(cell, "CopperPickaxe")
		var center: Vector3 = vase.ModelBounds.get_center() + Vector3(0.0, 0.2, 0.0)
		var cam := Camera3D.new()
		cam.fov = 38.0
		cam.near = 0.05
		world.add_child(cam)
		cam.global_position = center + Vector3(1.8, 0.9, 2.7)
		cam.look_at(center, Vector3.UP)
		var follow_cam := player.get_node_or_null("FollowPlayer") as Camera3D
		if follow_cam != null:
			follow_cam.current = false
		cam.current = true
		var fill := OmniLight3D.new()
		fill.light_color = Color(0.96, 0.97, 1.0)
		fill.light_energy = 2.2
		fill.omni_range = 8.0
		fill.shadow_enabled = false
		world.add_child(fill)
		fill.global_position = center + Vector3(1.2, 1.6, 2.0)
		await shot("01_golden_table_cracks_stage2")
	print("Furniture crack showcase complete")
	quit(0)
