extends SceneTree

# Rendered Vulkan showcase for COM-07 endgame weapons:
# Vortex-armored player holding SDMG / Celebration Mk2 / Terrarian icons on the hotbar,
# staged real SDMG bullets, Projectile_714 rocket in flight, Celebration explosion burst,
# and Terrarian's authentic Projectile_603 yoyo.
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

func spawn_dummy(pos: Vector3) -> Node:
	var enemy = scene.SpawnManager.SpawnLunarEnemy("VortexHornet", pos, "VortexPillar")
	if enemy != null:
		enemy.set_physics_process(false)
		enemy.Health.MaxHealth = 100000
		enemy.Health.CurrentHealth = 100000
		enemy.global_position = pos
	return enemy

func newest_projectile(before_ids: Array) -> Node:
	var found: Node = null
	for proj in get_nodes_in_group("ranged_projectile"):
		if is_instance_valid(proj) and not proj.is_queued_for_deletion() and not before_ids.has(proj.get_instance_id()):
			found = proj
	return found

func collect_ids(group: String) -> Array:
	var ids := []
	for n in get_nodes_in_group(group):
		if is_instance_valid(n):
			ids.append(n.get_instance_id())
	return ids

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
		push_error("Endgame weapons showcase timed out waiting for player.")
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

	# Equip full Vortex armor (ranged theme), then stock hotbar 1-3 with the three weapons.
	for piece in ["VortexHelmet", "VortexBreastplate", "VortexLeggings"]:
		player.GiveItem(piece, 1)
		player.EquipSelectedArmor(piece)
	player.ClearMainInventory()
	player.GiveItem("SDMG", 1)
	player.GiveItem("Celeb2", 1)
	player.GiveItem("Terrarian", 1)
	player.GiveItem("MusketBall", 50)
	player.GiveItem("RocketI", 20)
	player.SelectItemById("SDMG")
	player.RefreshAppearance()
	player.SetThirdPersonView(true)
	await process_frame

	var stage: Vector3 = player.global_position + Vector3(0.0, 22.0, -8.0)
	player.global_position = stage
	player.velocity = Vector3.ZERO
	await physics_frame
	await process_frame
	# Make the player's firing camera look level along -Z.
	var player_cam: Camera3D = root.get_camera_3d()
	if player_cam != null:
		player_cam.rotation = Vector3(0.0, player_cam.rotation.y, 0.0)
	await process_frame

	var left_target = spawn_dummy(stage + Vector3(-2.7, 0.5, -5.2))
	var right_target = spawn_dummy(stage + Vector3(2.9, 0.5, -5.2))

	# 1. Fire three real SDMG bullets, freeze them into a visible trail.
	player.SelectItemById("SDMG")
	var bullets := []
	for i in range(3):
		var before := collect_ids("ranged_projectile")
		player.UseSelectedItem()
		await process_frame
		await process_frame
		var bullet = newest_projectile(before)
		if bullet != null:
			bullet.set_physics_process(false)
			bullet.global_position = stage + Vector3(-1.9 + i * 0.45, 1.9 - i * 0.16, -2.7 - i * 1.05)
			bullets.append(bullet)
		await create_timer(0.12).timeout

	# 2. Fire a real Celebration Mk2 rocket and freeze it mid-flight.
	player.SelectItemById("Celeb2")
	var before_rocket := collect_ids("ranged_projectile")
	player.UseSelectedItem()
	await process_frame
	await process_frame
	var rocket_flight = newest_projectile(before_rocket)
	if rocket_flight != null:
		rocket_flight.set_physics_process(false)
		rocket_flight.global_position = stage + Vector3(2.2, 2.0, -3.0)
	await create_timer(0.15).timeout

	# 3. Fire a real Terrarian yoyo and freeze it reaching toward the left enemy.
	player.SelectItemById("Terrarian")
	var before_yoyo := collect_ids("yoyo_projectile")
	player.UseSelectedItem()
	await process_frame
	await process_frame
	var yoyo: Node = null
	for node in get_nodes_in_group("yoyo_projectile"):
		if is_instance_valid(node) and not before_yoyo.has(node.get_instance_id()):
			yoyo = node
	if yoyo != null:
		yoyo.set_physics_process(false)
		yoyo.global_position = stage + Vector3(-2.25, 1.45, -3.7)

	cam = Camera3D.new()
	cam.fov = 50.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	cam.global_position = stage + Vector3(0.0, 2.7, 8.6)
	cam.look_at(stage + Vector3(0.0, 1.6, -2.0), Vector3.UP)
	await shot("01_endgame_weapons")

	# 4. Fire a second rocket and immediately detonate it on the right enemy for an AoE burst.
	player.SelectItemById("Celeb2")
	await create_timer(0.12).timeout
	var before_blast := collect_ids("ranged_projectile")
	player.UseSelectedItem()
	await process_frame
	await process_frame
	var blast_rocket = newest_projectile(before_blast)
	if blast_rocket != null:
		blast_rocket.set_physics_process(false)
		blast_rocket.DetonateAt(right_target.global_position + Vector3(0.0, 0.7, 0.0) if right_target != null else stage + Vector3(2.9, 1.2, -5.2))
	cam.global_position = stage + Vector3(0.0, 2.4, 6.4)
	cam.look_at(stage + Vector3(0.0, 1.5, -2.2), Vector3.UP)
	await fast_shot("02_rocket_explosion")

	print("Endgame weapons showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
