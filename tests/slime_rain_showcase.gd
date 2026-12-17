extends SceneTree

# Rendered Vulkan showcase for vanilla Slime Rain parity:
# 01: Slime Rain active with Sky_Slime_1..4 falling sky slimes and event status message.
# 02: Slime Rain with 150 kills summon King Slime (boss bar/HUD) and status feed.
# 03: Slime Rain ended after King Slime defeat (clear sky, status feed ended message).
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
	world.WorldEvents.SetWindForTest(0.2, 0.2)
	await process_frame
	await process_frame

	world.WorldEvents.StartSlimeRain()
	await create_timer(0.8).timeout
	await shot("01_slime_rain_sky")

	for _i in range(150):
		world.WorldEvents.RecordSlimeRainKill()
	await create_timer(0.5).timeout
	await shot("02_slime_rain_king_slime_summoned")

	world.WorldEvents.NotifyBossKilled("KingSlime")
	for boss in get_nodes_in_group("boss"):
		if str(boss.TypeId) == "KingSlime":
			boss.queue_free()
	await create_timer(0.6).timeout
	await shot("03_slime_rain_ended")

	print("Slime Rain showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
