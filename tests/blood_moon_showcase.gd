extends SceneTree

# Rendered Vulkan showcase for vanilla Blood Moon parity:
# 01: Blood Moon night sky with The Groom and The Bride (NPC_53 / NPC_536).
# 02: Hardmode rare Clown (NPC_109) under the crimson Blood Moon sky.
# 03: Dawn ends Blood Moon and restores the normal sky.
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

func freeze_spawned(types: Array) -> void:
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy) and str(enemy.TypeId) in types:
			enemy.set_physics_process(false)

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
	world.DayCycleNode.SetMinutes(100.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	await process_frame
	await process_frame

	var events = world.WorldEvents
	events.StartBloodMoon()
	var forward := -player.global_basis.z
	var right := player.global_basis.x
	world.SpawnManager.MaxSpawns = 100
	world.SpawnManager.SpawnMinion("TheGroom", player.global_position + forward * 5.0 - right * 1.6)
	world.SpawnManager.SpawnMinion("TheBride", player.global_position + forward * 5.2 + right * 1.7)
	freeze_spawned(["TheGroom", "TheBride"])
	await create_timer(0.65).timeout
	await shot("01_blood_moon_groom_bride")

	world.SpawnManager.SpawnMinion("Clown", player.global_position + forward * 6.8 + Vector3.UP * 0.4)
	freeze_spawned(["Clown"])
	await create_timer(0.4).timeout
	await shot("02_blood_moon_clown")

	world.DayCycleNode.SetMinutes(600.0)
	events.EndBloodMoon()
	await create_timer(0.55).timeout
	await shot("03_dawn_cleared")

	print("Blood Moon showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
