extends SceneTree

# Rendered Vulkan showcase for the complete Celestial Pillar faction rosters:
# Solar, Vortex, Nebula and Stardust variants using authentic vanilla sprites.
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
	await create_timer(0.4).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(name + ".png"))

func clear_roster() -> void:
	for group in ["boss", "boss_minion", "boss_part", "boss_projectile", "lunar_enemy"]:
		for node in get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await process_frame
	await physics_frame
	await physics_frame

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
		push_error("Celestial roster showcase timed out waiting for player.")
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

	cam = Camera3D.new()
	cam.fov = 50.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	await process_frame

	var roster := [
		["SolarPillar", "01_solar_roster", ["SolarDrakanian", "SolarSolenian", "SolarCorite", "SolarCrawltipede", "SolarSroller", "SolarDrakomireRider", "SolarDrakomire"]],
		["VortexPillar", "02_vortex_roster", ["Vortexian", "VortexHornet", "VortexRifleman", "VortexHornetQueen", "VortexLarva"]],
		["NebulaPillar", "03_nebula_roster", ["NebulaPredictor", "NebulaBeast", "NebulaHeadcrab", "NebulaBrain"]],
		["StardustPillar", "04_stardust_roster", ["StardustStargazer", "StardustTwinklePopper", "StardustFlowInvader", "StardustMilkywayWeaver", "StardustCellBig", "StardustCellSmall", "StardustTwinkle"]],
	]
	var base: Vector3 = player.global_position + Vector3(0.0, 36.0, -8.0)
	var slots := [
		Vector3(-8.0, -3.0, 1.5), Vector3(-2.7, -3.0, 1.5), Vector3(2.7, -3.0, 1.5), Vector3(8.0, -3.0, 1.5),
		Vector3(-5.3, -5.0, 2.2), Vector3(0.0, -5.0, 2.2), Vector3(5.3, -5.0, 2.2),
	]

	for faction in roster:
		await clear_roster()
		var pillar_type: String = faction[0]
		var shot_name: String = faction[1]
		var types: Array = faction[2]
		var pillar = scene.SpawnManager.SpawnBossAt(pillar_type, base + Vector3(0.0, 2.0, 0.0))
		await physics_frame
		await physics_frame
		if pillar != null:
			pillar.global_position = base + Vector3(0.0, 2.0, 0.0)
			pillar.set_physics_process(false)
			pillar.DepletePillarShield(36)
		for i in types.size():
			var pos: Vector3 = base + slots[i % slots.size()]
			var lunar = scene.SpawnManager.SpawnLunarEnemy(types[i], pos, pillar_type)
			if lunar != null:
				lunar.set_physics_process(false)
				lunar.global_position = pos
		await process_frame
		await physics_frame
		for enemy in get_nodes_in_group("lunar_enemy"):
			if is_instance_valid(enemy):
				enemy.set_physics_process(false)
		cam.global_position = base + Vector3(0.0, 0.2, 19.0)
		cam.look_at(base + Vector3(0.0, -0.4, 0.0), Vector3.UP)
		await shot(shot_name)

	await clear_roster()
	print("Celestial roster showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
