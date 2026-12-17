extends SceneTree

# Rendered Vulkan showcase for vanilla Goblin Army parity:
# 01: Goblin Army invasion just started (HUD title/Extra_9 icon, 0% cleared, wave enemies).
# 02: Mid-invasion after kills/AdvanceInvasion (50% progress, goblins + hardmode summoner/sorcerer).
# 03: Invasion cleared at 100% (HUD progress and defeated status).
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
	await process_frame
	await process_frame

	var events = world.WorldEvents
	events.StartInvasion("GoblinArmy")
	await create_timer(0.35).timeout
	await shot("01_goblin_army_started")

	events.RecordEnemyKill("GoblinPeon")
	events.RecordEnemyKill("GoblinPeon")
	events.RecordEnemyKill("GoblinSummoner")
	events.AdvanceInvasion(50)
	var forward := -player.global_basis.z
	var right := player.global_basis.x
	world.SpawnManager.SpawnMinion("GoblinSorcerer", player.global_position + forward * 4.5 + right * 1.6)
	world.SpawnManager.SpawnMinion("GoblinSummoner", player.global_position + forward * 5.5 - right * 1.8)
	await create_timer(0.5).timeout
	await shot("02_goblin_army_mid_progress")

	events.AdvanceInvasion(100)
	await create_timer(0.45).timeout
	await shot("03_goblin_army_defeated")

	print("Goblin Army showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
