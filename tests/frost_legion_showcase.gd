extends SceneTree

# Rendered Vulkan showcase for EVENT-FROST-LEGION:
# 01: Snow Globe used -> Frost Legion HUD (LegacyInterface.87 + Extra_7, Cleared 0%),
#     Snowman Gangsta 143 / Mister Stabby 144 / Snow Balla 145 on a snow field.
# 02: Mid-invasion (Cleared 45%) with horizontal and aimed Projectile_109 snowballs.
# 03: Invasion defeated (LegacyMisc.4 status) and Santa Claus arriving in town.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var ui: Control
var events
var cam: Camera3D
var floor_top := Vector3.ZERO

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(5):
		await process_frame
	await create_timer(0.45).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func fit_camera_z(base_z: float) -> float:
	var viewport_size: Vector2 = root.size
	var aspect := viewport_size.x / maxf(viewport_size.y, 1.0)
	return base_z * maxf(1.0, 1.70 / aspect)

func setup_world() -> void:
	var world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	events = world.WorldEvents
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
	events.AutoWeatherEnabled = false
	events.SetRain(false)
	events.set_process(false)
	world.XMasSeasonOverrideForTest = 0
	ui.visible = true

	cam = Camera3D.new()
	cam.fov = 56.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true

	var terrain = world.Terrain
	var p_local: Vector3 = terrain.to_local(player.global_position)
	var floor_x := int(floor(p_local.x))
	var floor_y := int(floor(p_local.y)) + 40
	var floor_z := int(floor(p_local.z)) - 4
	player.global_position = terrain.to_global(Vector3(floor_x, floor_y + 2.85, floor_z + 3))
	await create_timer(4.0).timeout
	for _i in range(20):
		await process_frame
	var tool = terrain.get_voxel_tool()
	tool.value = int(scene.GetBlockModel("Snow"))
	tool.do_box(Vector3i(floor_x - 20, floor_y - 3, floor_z - 16), Vector3i(floor_x + 20, floor_y, floor_z + 16))
	tool.value = 0
	tool.do_box(Vector3i(floor_x - 20, floor_y + 1, floor_z - 16), Vector3i(floor_x + 20, floor_y + 18, floor_z + 16))
	await create_timer(2.5).timeout
	for _i in range(24):
		await process_frame
	floor_top = terrain.to_global(Vector3(floor_x, floor_y + 1, floor_z))
	player.global_position = floor_top + Vector3(0.0, 0.93, -5.5)
	player.velocity = Vector3.ZERO
	player.visible = false

	var fill := OmniLight3D.new()
	fill.light_color = Color(0.82, 0.92, 1.0)
	fill.light_energy = 2.8
	fill.omni_range = 26.0
	fill.shadow_enabled = false
	scene.add_child(fill)
	fill.global_position = floor_top + Vector3(0.0, 5.0, -3.0)

	cam.global_position = floor_top + Vector3(0.0, 2.35, fit_camera_z(-7.2))
	cam.look_at(floor_top + Vector3(0.0, 1.25, 0.4), Vector3.UP)
	await create_timer(2.0).timeout
	for _i in range(20):
		await process_frame

func spawn_frost(npc_id: int, x: float, z: float) -> Node3D:
	var enemy = events.SpawnFrostEnemyForTest(npc_id, floor_top + Vector3(x, 4.0, z))
	if enemy == null:
		push_error("Failed to spawn Frost Legion enemy %d" % npc_id)
		return null
	enemy.set_physics_process(false)
	var sprite = enemy.get_node("Hd2dSprite")
	var root_y: float = floor_top.y - float(sprite.BottomOffsetY) + 0.02
	enemy.global_position = Vector3(floor_top.x + x, root_y, floor_top.z + z)
	enemy.velocity = Vector3.ZERO
	return enemy

func run() -> void:
	await setup_world()

	# 01: Use a Snow Globe and line up all three Frost Legion enemies.
	player.ClearMainInventory()
	player.GiveItem("SnowGlobe", 2)
	player.SelectItemById("SnowGlobe")
	player.UseSelectedItem()
	await process_frame
	await process_frame
	var gangsta = spawn_frost(143, -2.45, 0.15)
	var stabby = spawn_frost(144, 0.0, -0.15)
	var balla = spawn_frost(145, 2.45, 0.15)
	await create_timer(0.7).timeout
	await shot("01_frost_legion_started")

	# 02: Mid-invasion 45% cleared with Projectile_109 snowballs in flight.
	for _i in range(54):
		events.NotifyFrostEnemyKilled(143)
	await create_timer(0.35).timeout
	if gangsta != null:
		gangsta.ForceAttackNowForTest()
	if balla != null:
		balla.ForceAimedAttackNowForTest()
	await process_frame
	for proj in get_nodes_in_group("frost_projectile"):
		if is_instance_valid(proj):
			proj.set_physics_process(false)
			proj.global_position += proj.Velocity * 0.32
	await shot("02_frost_legion_mid_snowballs")

	# 03: Complete the invasion and show Santa Claus arriving in town.
	for _i in range(66):
		events.NotifyFrostEnemyKilled(144)
	await process_frame
	await process_frame
	scene.XMasSeasonOverrideForTest = 1
	scene.MarkFrostLegionDefeated()
	var santa = scene.TrySpawnSantaClausIfEligible()
	if santa != null:
		if santa.has_node("Ai"):
			santa.get_node("Ai").set_physics_process(false)
		santa.set_physics_process(false)
		santa.visible = true
		var sprite = santa.get_node("Hd2dSprite")
		var root_y: float = floor_top.y - float(sprite.BottomOffsetY) + 0.02
		santa.global_position = Vector3(floor_top.x, root_y, floor_top.z + 0.1)
		santa.velocity = Vector3.ZERO
	await create_timer(0.6).timeout
	await shot("03_frost_legion_defeated_santa")

	print("Frost Legion showcase complete: size=%d active='%s' downed=%s santa=%s progress=%d" % [
		int(events.FrostLegionInvasionSize), str(events.ActiveInvasion),
		str(scene.IsFrostLegionDefeated()), str(santa != null),
		int(events.InvasionProgress)])
	scene.queue_free()
	await create_timer(0.3).timeout
	quit(0)
