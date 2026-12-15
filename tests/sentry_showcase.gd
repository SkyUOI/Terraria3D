extends SceneTree

# Rendered Vulkan showcase for COM-06 Moon Lord sentry staves:
# Lunar Portal (Projectile_641 + sweeping beam) and Rainbow Crystal (Projectile_643 +
# Projectile_644 bursts), summoned in Stardust armor with the two staff items on the hotbar.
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

func equip_stardust_and_hold_staves() -> void:
	player.ClearMainInventory()
	for piece in ["StardustHelmet", "StardustBreastplate", "StardustLeggings"]:
		player.GiveItem(piece, 1)
		player.EquipSelectedArmor(piece)
	player.ClearMainInventory()
	player.GiveItem("MoonlordTurretStaff", 1)
	player.GiveItem("RainbowCrystalStaff", 1)
	player.SelectItemById("RainbowCrystalStaff")
	player.RefreshAppearance()
	await process_frame

func spawn_dummy_enemy(pos: Vector3) -> Node:
	var enemy = scene.SpawnManager.SpawnLunarEnemy("VortexHornet", pos, "VortexPillar")
	if enemy != null:
		enemy.set_physics_process(false)
		enemy.Health.MaxHealth = 100000
		enemy.Health.CurrentHealth = 100000
		enemy.global_position = pos
	return enemy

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
		push_error("Sentry showcase timed out waiting for player.")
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
	await equip_stardust_and_hold_staves()
	player.SetThirdPersonView(true)
	await process_frame

	# Stage high above the forest canopy with a clean sky backdrop.
	var stage: Vector3 = player.global_position + Vector3(0.0, 22.0, -8.0)
	player.global_position = stage
	player.velocity = Vector3.ZERO
	var portal_pos := stage + Vector3(-3.0, 1.8, -1.0)
	var crystal_pos := stage + Vector3(3.0, 1.8, -1.0)
	var portal = player.SpawnPlayerSentryAt("MoonlordTurretStaff", 166, portal_pos)
	var crystal = player.SpawnPlayerSentryAt("RainbowCrystalStaff", 216, crystal_pos)
	if portal != null:
		portal.global_position = portal_pos
	if crystal != null:
		crystal.global_position = crystal_pos
	spawn_dummy_enemy(stage + Vector3(-4.3, 0.4, -2.2))
	spawn_dummy_enemy(stage + Vector3(4.3, 0.4, -2.2))

	cam = Camera3D.new()
	cam.fov = 50.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	cam.global_position = stage + Vector3(0.0, 3.0, 8.8)
	cam.look_at(stage + Vector3(0.0, 1.5, -0.7), Vector3.UP)
	await process_frame

	# Wait until both sentry attack effects are alive.
	for _i in range(240):
		if get_nodes_in_group("sentry_laser").size() > 0 and get_nodes_in_group("sentry_bolt").size() > 0:
			break
		await physics_frame
	await shot("01_sentry_staves")

	cam.global_position = stage + Vector3(0.0, 2.7, 5.8)
	cam.look_at(stage + Vector3(0.0, 1.6, -0.8), Vector3.UP)
	for _i in range(180):
		if get_nodes_in_group("sentry_laser").size() > 0 and get_nodes_in_group("sentry_bolt").size() > 0:
			break
		await physics_frame
	await shot("02_sentry_closeup")

	print("Sentry showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
