extends SceneTree

# Rendered showcase for MINING-LIFECRYSTAL-BOULDER-PROJECTILE:
# Breaking a placed LifeCrystalBoulder spawns Projectile 1014 (Projectile_1014
# 10-frame billboard, 32x34 per frame) rolling along the corridor floor.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var cam: Camera3D

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.25).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func run() -> void:
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	var ui = world.get_node("MainGameUI")
	var viewer = world.get_node("Player/VoxelViewer")
	viewer.view_distance = 32
	viewer.view_distance_vertical_ratio = 0.8
	var grounded := 0
	for _i in range(1200):
		await physics_frame
		grounded = grounded + 1 if player.is_on_floor() else 0
		if grounded >= 20:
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
	ui.visible = false
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.set_process(false)
	player.visible = false
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	for _i in range(30):
		await physics_frame

	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := base + Vector3i(-6, 16, -4)
	var editable := false
	for _i in range(240):
		if tool.is_area_editable(AABB(Vector3(origin.x - 12, origin.y - 4, origin.z - 6), Vector3(26, 16, 12))):
			editable = true
			break
		await physics_frame
	for x in range(origin.x - 10, origin.x + 14):
		for y in range(origin.y - 3, origin.y + 8):
			for z in range(origin.z - 4, origin.z + 5):
				tool.set_voxel(Vector3i(x, y, z), 0)
	var stone := int(world.GetBlockModel("Stone"))
	for x in range(origin.x - 4, origin.x + 22):
		for z in range(origin.z - 2, origin.z + 7):
			tool.set_voxel(Vector3i(x, origin.y - 1, z), stone)
	for y in range(origin.y, origin.y + 2):
		tool.set_voxel(Vector3i(origin.x - 1, y, origin.z), stone)
		tool.set_voxel(Vector3i(origin.x + 10, y, origin.z), stone)
	# Simple stone backdrop so the projectile reads cleanly against the corridor.
	for x in range(origin.x - 4, origin.x + 22):
		for y in range(origin.y, origin.y + 7):
			tool.set_voxel(Vector3i(x, y, origin.z - 2), stone)
	tool = null
	if not editable:
		print("LifeCrystalBoulder showcase failed: stage area not editable")
		quit(1)
		return
	await create_timer(5.0).timeout
	for _i in range(45):
		await physics_frame

	player.ClearMainInventory()
	player.GiveItem("LifeCrystalBoulder", 1)
	if not player.SelectItemById("LifeCrystalBoulder") or not player.PlaceSelectedBlockAt(origin):
		print("LifeCrystalBoulder showcase failed: placement")
		quit(1)
		return
	await physics_frame
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	if not player.SelectItemById("Picksaw") or not player.HitVoxelWithTool(origin, "Picksaw"):
		print("LifeCrystalBoulder showcase failed: break")
		quit(1)
		return
	await physics_frame
	await physics_frame

	var projectile: Node3D = null
	for node in get_nodes_in_group("life_crystal_boulder"):
		if is_instance_valid(node):
			projectile = node
			break
	if projectile == null:
		print("LifeCrystalBoulder showcase failed: projectile missing")
		quit(1)
		return
	for _i in range(34):
		await physics_frame
	projectile.set_physics_process(false)

	var look_target: Vector3 = projectile.global_position
	cam = Camera3D.new()
	cam.fov = 42.0
	cam.keep_aspect = Camera3D.KEEP_WIDTH
	cam.near = 0.05
	world.add_child(cam)
	cam.global_position = look_target + Vector3(-0.5, 1.1, 5.0)
	cam.look_at(look_target + Vector3(0.0, -0.05, 0.0), Vector3.UP)
	cam.make_current()
	var fill := OmniLight3D.new()
	fill.light_color = Color(0.96, 0.97, 1.0)
	fill.light_energy = 2.6
	fill.omni_range = 18.0
	fill.shadow_enabled = false
	world.add_child(fill)
	fill.global_position = look_target + Vector3(0.0, 3.0, 3.0)
	world.Lighting.RebuildNow()
	for _i in range(45):
		await physics_frame
	await create_timer(1.0).timeout
	await shot("01_life_crystal_boulder_rolling")
	print("LifeCrystalBoulder projectile showcase complete local=%s" % str(world.Terrain.to_local(projectile.global_position)))
	quit(0)
