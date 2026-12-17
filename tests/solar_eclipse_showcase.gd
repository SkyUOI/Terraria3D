extends SceneTree

# Rendered Vulkan showcase for vanilla Solar Eclipse parity:
# 01: Eclipse started during daytime: dark sky overlay, status feed announcement.
# 02: Eclipse enemy roster: Mothron + Eyezor + Swamp Thing/Frankenstein near player.
# 03: Night falls and the eclipse ends: overlay fades, status feed end message.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func run() -> void:
	var world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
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
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	world.WorldEvents.HardmodeOverrideForTest = 1
	await process_frame
	await process_frame

	var events = world.WorldEvents
	events.EclipseSpawnTypeOverrideForTest = "Mothron"
	events.StartEclipse()
	await create_timer(0.65).timeout
	await shot("01_eclipse_started_dark_sky")

	var forward := -player.global_basis.z
	var right := player.global_basis.x
	world.SpawnManager.SpawnMinion("Mothron", player.global_position + forward * 7.0 + Vector3.UP * 2.2)
	world.SpawnManager.SpawnMinion("Eyezor", player.global_position + forward * 5.0 + right * 2.2)
	world.SpawnManager.SpawnMinion("SwampThing", player.global_position + forward * 5.0 - right * 2.2)
	world.SpawnManager.SpawnMinion("Frankenstein", player.global_position + forward * 6.2 + right * 0.6)
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy) and str(enemy.TypeId) in ["Mothron", "Eyezor", "SwampThing", "Frankenstein"]:
			enemy.set_physics_process(false)
	await create_timer(0.35).timeout
	await shot("02_eclipse_mothron_and_enemies")

	world.DayCycleNode.SetMinutes(100.0)
	await create_timer(0.8).timeout
	await shot("03_eclipse_ended_night")

	print("Solar Eclipse showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
