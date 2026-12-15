extends SceneTree

# Rendered Vulkan showcase for COM-08 Lunar Flare Book:
# Nebula-armored player, LunarFlareBook selected on the hotbar, three falling Projectile_645
# flares over a stone platform, and their 7-frame teal explosion bursts on impact.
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
	await create_timer(0.4).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func fast_shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	await process_frame
	await process_frame
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func build_platform(center_world: Vector3) -> Vector3:
	var local = scene.Terrain.to_local(center_world)
	var center := Vector3i(int(floor(local.x)), int(floor(local.y)), int(floor(local.z)))
	var tool = scene.Terrain.get_voxel_tool()
	var stone: int = int(scene.GetBlockModel("Stone"))
	for dx in range(-2, 3):
		for dz in range(-2, 3):
			tool.set_voxel(Vector3i(center.x + dx, center.y, center.z + dz), stone)
	return scene.Terrain.to_global(Vector3(center.x + 0.5, center.y + 0.5, center.z + 0.5)) + Vector3.UP * 0.25

func spawn_dummy(pos: Vector3) -> void:
	var enemy = scene.SpawnManager.SpawnLunarEnemy("VortexHornet", pos, "VortexPillar")
	if enemy != null:
		enemy.set_physics_process(false)
		enemy.Health.MaxHealth = 100000
		enemy.Health.CurrentHealth = 100000
		enemy.global_position = pos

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
		push_error("Lunar Flare showcase timed out waiting for player.")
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

	for piece in ["NebulaHelmet", "NebulaBreastplate", "NebulaLeggings"]:
		player.GiveItem(piece, 1)
		player.EquipSelectedArmor(piece)
	player.ClearMainInventory()
	player.GiveItem("LunarFlareBook", 1)
	player.SelectItemById("LunarFlareBook")
	player.RefreshAppearance()
	player.SetThirdPersonView(true)
	player.ManaMax = 100
	player.Mana = 100
	await process_frame

	var stage: Vector3 = player.global_position + Vector3(0.0, 22.0, -8.0)
	player.global_position = stage
	player.velocity = Vector3.ZERO
	for _i in range(30):
		await physics_frame
	await process_frame

	var platform_top = build_platform(stage + Vector3(0.0, -2.2, -4.4))
	for _i in range(20):
		await physics_frame
	spawn_dummy(platform_top + Vector3(-1.2, 0.0, 0.1))
	spawn_dummy(platform_top + Vector3(1.2, 0.0, 0.1))

	# Aim the player's firing camera down at the platform, then cast the real Lunar Flare Book.
	var player_cam: Camera3D = root.get_camera_3d()
	if player_cam != null:
		player_cam.look_at(platform_top + Vector3(0.0, 0.0, 0.0), Vector3.UP)
	await process_frame
	player.UseSelectedItem()
	await process_frame
	var flares := get_nodes_in_group("lunar_flare_projectile")
	if flares.is_empty():
		player.UseSelectedItem()
		await process_frame
		flares = get_nodes_in_group("lunar_flare_projectile")

	cam = Camera3D.new()
	cam.fov = 50.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	cam.global_position = stage + Vector3(0.0, 2.8, 8.4)
	cam.look_at(stage + Vector3(0.0, 0.7, -2.6), Vector3.UP)

	# 1. Freeze the three real flares at staggered falling heights with Projectile_645 frames.
	var heights := [4.4, 5.6, 3.7]
	var frames := [1, 0, 1]
	for i in flares.size():
		var flare = flares[i]
		if is_instance_valid(flare):
			flare.set_physics_process(false)
			flare.global_position = flare.TargetPosition + Vector3(0.0, heights[i % heights.size()], 0.0)
			var sprite = flare.get_node_or_null("FlareSprite")
			if sprite != null:
				sprite.ShowFrame(frames[i % frames.size()])
	await shot("01_lunar_flare_falling")

	# 2. Drop the flares onto the platform and capture the live Projectile_645 burst frames.
	for flare in flares:
		if is_instance_valid(flare):
			flare.global_position = flare.TargetPosition + Vector3(0.0, 0.12, 0.0)
			flare.set_physics_process(true)
	await physics_frame
	await physics_frame
	cam.global_position = stage + Vector3(0.0, 1.4, 5.6)
	cam.look_at(platform_top + Vector3(0.0, 1.2, 0.0), Vector3.UP)
	await create_timer(0.12).timeout
	await fast_shot("02_lunar_flare_impact")

	print("Lunar Flare showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
