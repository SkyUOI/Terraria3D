extends SceneTree

# Rendered Vulkan showcase for non-Solar lunar armor set effects:
# Vortex stealth translucency, Nebula booster pickups + buff icons, Stardust Guardian.
# Run via capture-game.sh at 1536x900, 1280x720, 1024x768.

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

func equip_set(pieces: Array) -> void:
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

func freeze_newest_pickup(pos: Vector3) -> void:
	for pickup in get_nodes_in_group("nebula_pickup"):
		if is_instance_valid(pickup) and not pickup.has_meta("showcase_placed"):
			pickup.set_meta("showcase_placed", true)
			pickup.set_physics_process(false)
			pickup.global_position = pos
			return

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
		push_error("Lunar armor effects showcase timed out waiting for player.")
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
	await process_frame

	cam = Camera3D.new()
	cam.fov = 44.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	cam.global_position = player.global_position + Vector3(0.0, 1.55, -6.0)
	cam.look_at(player.global_position + Vector3(0.0, 0.95, 0.0), Vector3.UP)

	# 1. Vortex stealth: fully drained stealth makes the player translucent blue.
	await equip_set(["VortexHelmet", "VortexBreastplate", "VortexLeggings"])
	player.ToggleVortexStealth()
	await create_timer(0.75).timeout
	await process_frame
	await shot("01_vortex_stealth")
	player.ToggleVortexStealth()

	# 2. Nebula boosters: stacking buff icons + visible dropped booster pickups.
	await equip_set(["NebulaHelmet", "NebulaBreastplate", "NebulaLeggings"])
	player.CollectNebulaBooster(0)
	player.CollectNebulaBooster(0)
	player.CollectNebulaBooster(0)
	player.CollectNebulaBooster(1)
	player.CollectNebulaBooster(1)
	player.CollectNebulaBooster(2)
	player.TrySpawnNebulaBooster(player.global_position + Vector3(-1.45, 0.85, 0.0), 0, true)
	freeze_newest_pickup(player.global_position + Vector3(-1.45, 0.85, 0.0))
	await create_timer(0.55).timeout
	player.TrySpawnNebulaBooster(player.global_position + Vector3(1.45, 0.85, 0.0), 2, true)
	freeze_newest_pickup(player.global_position + Vector3(1.45, 0.85, 0.0))
	await process_frame
	await shot("02_nebula_boosters")

	# 3. Stardust Guardian (Projectile_623 19-frame sprite) beside the player.
	for pickup in get_nodes_in_group("nebula_pickup"):
		if is_instance_valid(pickup):
			pickup.queue_free()
	for family in ["NebulaLife", "NebulaMana", "NebulaDamage"]:
		for level in range(1, 4):
			player.RemoveBuff("%s%d" % [family, level])
	await equip_set(["StardustHelmet", "StardustBreastplate", "StardustLeggings"])
	for _i in range(4):
		await process_frame
		await physics_frame
	var guardians := get_nodes_in_group("stardust_guardian")
	if guardians.size() > 0 and is_instance_valid(guardians[0]):
		guardians[0].set_physics_process(false)
		guardians[0].global_position = player.global_position + Vector3(-1.75, 1.0, 0.0)
		var gsprite = guardians[0].get_node_or_null("GuardianSprite")
		if gsprite != null:
			gsprite.ShowFrame(2)
	await shot("03_stardust_guardian")

	print("Lunar armor effects showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
