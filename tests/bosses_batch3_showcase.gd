extends SceneTree

# Rendered verification for Boss Batch 3 (14 Event Bosses & Celestial Pillars) in the real game scene.
var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var cam: Camera3D
var stage: Vector3

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	for _i in range(4):
		await process_frame
	await create_timer(0.25).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func freeze_entities() -> void:
	for group in ["boss", "boss_minion", "boss_part", "boss_projectile"]:
		for node in get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.set_physics_process(false)
				if node is CharacterBody3D:
					node.velocity = Vector3.ZERO

func clear_entities() -> void:
	for group in ["boss", "boss_minion", "boss_part", "boss_projectile", "summon_minion", "dropped_item", "enemy"]:
		for node in get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await process_frame
	await physics_frame

func set_camera(pos: Vector3, target: Vector3, fov: float = 56.0) -> void:
	if cam != null and is_instance_valid(cam):
		cam.queue_free()
	cam = Camera3D.new()
	cam.name = "BossBatch3ShowcaseCamera"
	cam.fov = fov
	cam.far = 320.0
	cam.near = 0.05
	scene.add_child(cam)
	cam.global_position = pos
	cam.look_at(target, Vector3.UP)
	cam.make_current()

func spawn_group(entries: Array) -> Array:
	var spawned := []
	for e in entries:
		var boss = scene.SpawnManager.SpawnBossAt(e[0], e[1])
		spawned.append([e[0], boss, e[1]])
	await physics_frame
	await physics_frame
	freeze_entities()
	for s in spawned:
		if s[1] != null and is_instance_valid(s[1]):
			s[1].global_position = s[2]
			var holder = s[1].get_node_or_null("Model/Model3D")
			if holder != null:
				holder.set_process(false)
				holder.rotation_degrees = Vector3(0.0, 24.0, 0.0)
	await physics_frame
	return spawned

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
	scene.get_node("SpawnManager/SpawnTimer").stop()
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
	player.visible = false
	scene.SetWorldDifficulty("Classic")
	scene.DayCycleNode.TimeFrozen = true
	scene.DayCycleNode.SetMinutes(600.0)
	scene.WorldEvents.AutoWeatherEnabled = false
	scene.WorldEvents.set_process(false)
	scene.WorldEvents.SetRain(false)
	if scene.get("MainGameUi") != null:
		scene.MainGameUi.hide()
	await process_frame
	await process_frame
	stage = player.global_position + Vector3(0.0, 26.0, -12.0)

	# 01. Pumpkin Moon & Frost Moon (5 event bosses)
	var moon = await spawn_group([
		["MourningWood", stage + Vector3(-11.0, 0.0, 0.0)],
		["Pumpking", stage + Vector3(-5.5, 0.4, 0.0)],
		["Everscream", stage + Vector3(0.0, 0.0, 0.0)],
		["IceQueen", stage + Vector3(5.5, 0.4, 0.0)],
		["SantaNK1", stage + Vector3(11.0, 0.0, 0.0)],
	])
	set_camera(stage + Vector3(0.0, 2.2, 22.0), stage + Vector3(0.0, 0.0, 0.0), 54.0)
	await shot("01_moon_bosses")
	print("boss_b3 moon count=%d" % moon.size())
	await clear_entities()

	# 02. Invasions & Old One's Army (MartianSaucer, PirateShip, Betsy, DarkMage, Ogre)
	var inv = await spawn_group([
		["MartianSaucer", stage + Vector3(-12.0, 1.0, 0.0)],
		["PirateShip", stage + Vector3(-5.5, 0.0, 0.0)],
		["Betsy", stage + Vector3(1.5, 0.8, 0.0)],
		["DarkMage", stage + Vector3(7.5, 0.0, 0.0)],
		["Ogre", stage + Vector3(12.2, 0.0, 0.0)],
	])
	set_camera(stage + Vector3(0.0, 2.4, 24.0), stage + Vector3(0.0, 0.2, 0.0), 54.0)
	await shot("02_invasion_dd2_bosses")
	print("boss_b3 invasion_dd2 count=%d" % inv.size())
	await clear_entities()

	# 03. All 4 Celestial Pillars with shield auras
	var pillars = await spawn_group([
		["SolarPillar", stage + Vector3(-10.5, 0.0, 0.0)],
		["VortexPillar", stage + Vector3(-3.5, 0.0, 0.0)],
		["NebulaPillar", stage + Vector3(3.5, 0.0, 0.0)],
		["StardustPillar", stage + Vector3(10.5, 0.0, 0.0)],
	])
	set_camera(stage + Vector3(0.0, 2.0, 22.0), stage + Vector3(0.0, 0.0, 0.0), 54.0)
	await shot("03_celestial_pillars")
	print("boss_b3 pillars count=%d" % pillars.size())
	await clear_entities()

	scene.queue_free()
	await create_timer(0.3).timeout
	preload("res://tests/gdunit/WorldCleanup.cs").new().Drain()
	await process_frame
	print("Boss Batch 3 showcase passed")
	quit()
