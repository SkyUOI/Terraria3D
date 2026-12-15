extends SceneTree

# Rendered Vulkan showcase for the Celestial Pillars, their faction enemies,
# and the vanilla lunar shield BossBar (NPC_517/422/507/493 + head icons 27-30).
# Run via .godot/continuation/capture-game.sh at 1536x900, 1280x720, 1024x768.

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
	await create_timer(0.45).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(name + ".png"))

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
		push_error("Celestial showcase timed out waiting for player.")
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
	cam.fov = 55.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true
	await process_frame

	# Spawn the four vanilla pillars through the Lunatic Cultist progression trigger.
	scene.MarkBossDefeated("LunaticCultist")
	scene.RefreshCelestialPillars()
	await process_frame
	await physics_frame
	await physics_frame
	scene.SpawnManager.ClearPendingBossSpawn()

	var pillar_positions := {
		"SolarPillar": Vector3(-6.2, 3.0, -6.0),
		"VortexPillar": Vector3(-6.8, 3.2, -10.4),
		"NebulaPillar": Vector3(6.8, 3.2, -10.4),
		"StardustPillar": Vector3(6.2, 3.0, -6.0),
	}
	for node in get_nodes_in_group("boss"):
		if node is CharacterBody3D and pillar_positions.has(node.TypeId):
			node.global_position = player.global_position + pillar_positions[node.TypeId]
			node.set_physics_process(false)
			node.velocity = Vector3.ZERO

	# Partial shield on the nearest Solar Pillar so the lunar shield bar and numbers are readable.
	var pillars_by_type := {}
	for node in get_nodes_in_group("boss"):
		if is_instance_valid(node) and pillar_positions.has(node.TypeId):
			pillars_by_type[node.TypeId] = node
	if pillars_by_type.has("SolarPillar"):
		pillars_by_type["SolarPillar"].DepletePillarShield(36)

	# Place one authentic faction enemy beside each pillar.
	var enemy_offsets := {
		"SolarPillar": Vector3(2.7, -0.4, 0.4),
		"VortexPillar": Vector3(2.4, -0.4, -0.2),
		"NebulaPillar": Vector3(-2.4, -0.4, -0.2),
		"StardustPillar": Vector3(-2.7, -0.4, 0.4),
	}
	for type_id in pillars_by_type.keys():
		var pillar = pillars_by_type[type_id]
		var lunar_enemy = scene.SpawnManager.SpawnLunarEnemyForPillar(pillar)
		if lunar_enemy != null:
			lunar_enemy.set_physics_process(false)
			lunar_enemy.global_position = pillar.global_position + enemy_offsets[type_id]
	await process_frame
	await process_frame

	cam.global_position = player.global_position + Vector3(0.0, 3.7, 5.2)
	cam.look_at(player.global_position + Vector3(0.0, 3.6, -7.4), Vector3.UP)
	await shot("01_celestial_pillars")

	# Close-up on the Solar Pillar and Solar Solenian with its partial shield bar.
	if pillars_by_type.has("SolarPillar"):
		var solar = pillars_by_type["SolarPillar"]
		cam.global_position = solar.global_position + Vector3(4.6, 1.6, 8.6)
		cam.look_at(solar.global_position + Vector3(0.4, -0.4, 0.0), Vector3.UP)
		await shot("02_solar_pillar_shield")

	print("Celestial showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
