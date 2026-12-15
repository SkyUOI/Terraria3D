extends SceneTree

# Rendered Vulkan showcase for the non-Solar lunar armor sets:
# Vortex, Nebula and Stardust full sets on the third-person player composite.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var cam: Camera3D
var start_ms := 0

func _initialize() -> void:
	start_ms = Time.get_ticks_msec()
	call_deferred("run")

func shot(name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(5):
		await process_frame
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(name + ".png"))

func equip_and_show(set_name: String, pieces: Array, file_name: String) -> void:
	player.ClearMainInventory()
	for piece in pieces:
		player.GiveItem(piece, 1)
		player.EquipSelectedArmor(piece)
	player.ClearMainInventory()
	for piece in pieces:
		player.GiveItem(piece, 1)
	player.SelectItemById(pieces[0])
	player.RefreshAppearance()
	await process_frame
	await shot(file_name)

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
		push_error("Lunar armor showcase timed out waiting for player.")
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
	player.SetThirdPersonView(true)
	player.RefreshAppearance()
	await process_frame

	cam = Camera3D.new()
	cam.fov = 40.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	cam.global_position = player.global_position + Vector3(0.0, 1.35, -4.7)
	cam.look_at(player.global_position + Vector3(0.0, 0.95, 0.0), Vector3.UP)
	await process_frame

	await equip_and_show("Vortex", ["VortexHelmet", "VortexBreastplate", "VortexLeggings"], "01_vortex_armor")
	await equip_and_show("Nebula", ["NebulaHelmet", "NebulaBreastplate", "NebulaLeggings"], "02_nebula_armor")
	await equip_and_show("Stardust", ["StardustHelmet", "StardustBreastplate", "StardustLeggings"], "03_stardust_armor")

	print("Lunar armor showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
