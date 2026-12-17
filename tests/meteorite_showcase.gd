extends SceneTree

# Rendered Vulkan showcase for vanilla Meteorite parity:
# 01: Journey World Events panel with the Meteorite shortcut button.
# 02: Meteorite crater generated near the player with the vanilla status message.
# 03: Meteorite and Meteorite Bar item icons in inventory after crafting.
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
	# Wait for initial terrain streaming/meshing to settle before staging edits.
	await create_timer(2.5).timeout

	var ui = world.get_node("MainGameUI")
	var menu = ui.JourneyPowersMenu
	ui.ToggleJourneyMenu()
	await process_frame
	menu.OpenCategory("weather")
	await process_frame
	await shot("01_journey_meteor_button")
	ui.ToggleJourneyMenu()
	await process_frame

	# Trigger a real meteorite crater and frame it from above its rim.
	var original_pos: Vector3 = player.global_position
	var original_rot: Vector3 = player.rotation
	var cam := player.get_node("FollowPlayer") as Camera3D
	var original_cam_rot: Vector3 = cam.rotation
	world.WorldEvents.DropMeteor()
	var center: Vector3i = world.WorldEvents.LastMeteorCenter
	# View the crater from just above its center (inside the cleared blast canopy).
	var stand := Vector3(center.x, center.y + 30.0, center.z + 14.0)
	player.global_position = world.Terrain.to_global(stand)
	var look: Vector3 = world.Terrain.to_global(Vector3(center.x, center.y - 6.0, center.z))
	cam.look_at(look, Vector3.UP)
	await create_timer(1.8).timeout
	await shot("02_meteor_crater")

	# Craft and show the vanilla item icons in the opened inventory.
	player.ClearMainInventory()
	player.GiveItem("Meteorite", 42)
	player.GiveItem("MeteoriteBar", 12)
	player.CraftItem("MeteoriteBar")
	player.global_position = original_pos
	player.rotation = original_rot
	cam.rotation = original_cam_rot
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await create_timer(0.4).timeout
	await shot("03_meteorite_items_crafted")

	print("Meteorite showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
