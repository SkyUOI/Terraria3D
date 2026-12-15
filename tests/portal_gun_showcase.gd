extends SceneTree

# Rendered Vulkan showcase for COM-08 Portal Gun:
# authentic 4-frame Projectile_602 orange/blue portals on stone panels, animated halos and
# colored lights, Vortex-armored player, and the Portal Gun icon selected on the hotbar.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var cam: Camera3D
var start_ms := 0

func _initialize() -> void:
	start_ms = Time.get_ticks_msec()
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(5):
		await process_frame
	await create_timer(0.42).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func build_portal_panel(center_world: Vector3) -> Vector3i:
	var local = scene.Terrain.to_local(center_world)
	var center := Vector3i(int(floor(local.x)), int(floor(local.y)), int(floor(local.z)))
	var tool = scene.Terrain.get_voxel_tool()
	var stone: int = int(scene.GetBlockModel("Stone"))
	for dx in range(-1, 2):
		for dy in range(-2, 3):
			tool.set_voxel(Vector3i(center.x + dx, center.y + dy, center.z), stone)
	return center

func run() -> void:
	var world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	scene = world
	player = world.get_node("Player")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	if Time.get_ticks_msec() - start_ms > 20000:
		push_error("Portal Gun showcase timed out waiting for player.")
		world.queue_free()
		quit(1)
		return
	scene.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		npc.visible = false
		npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
	for enemy in get_nodes_in_group("enemy"):
		enemy.queue_free()
	player.Health = 100000
	player.set_physics_process(false)
	scene.SetWorldDifficulty("Classic")

	for piece in ["VortexHelmet", "VortexBreastplate", "VortexLeggings"]:
		player.GiveItem(piece, 1)
		player.EquipSelectedArmor(piece)
	player.ClearMainInventory()
	player.GiveItem("PortalGun", 1)
	player.SelectItemById("PortalGun")
	player.RefreshAppearance()
	player.SetThirdPersonView(true)
	await process_frame

	var stage: Vector3 = player.global_position + Vector3(0.0, 22.0, -8.0)
	player.global_position = stage
	player.velocity = Vector3.ZERO
	for _i in range(30):
		await physics_frame
	await process_frame

	var left_center = build_portal_panel(stage + Vector3(-3.0, 1.0, -1.6))
	var right_center = build_portal_panel(stage + Vector3(3.0, 1.0, -1.6))
	for _i in range(120):
		await physics_frame
		await process_frame
	var normal := Vector3(0.0, 0.0, 1.0)
	scene.Network.RequestPortalPlacement(left_center, normal, 0)
	scene.Network.RequestPortalPlacement(right_center, normal, 1)
	for _i in range(12):
		await physics_frame
	await process_frame

	cam = Camera3D.new()
	cam.fov = 50.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	cam.global_position = stage + Vector3(0.0, 2.7, 7.8)
	cam.look_at(stage + Vector3(0.0, 1.55, -1.0), Vector3.UP)
	await shot("01_portal_pair")

	cam.global_position = stage + Vector3(0.0, 2.3, 5.2)
	cam.look_at(stage + Vector3(0.0, 1.55, -1.4), Vector3.UP)
	await shot("02_portal_closeup")

	print("Portal Gun showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
