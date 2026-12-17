extends SceneTree

# Rendered Vulkan showcase for vanilla Fallen Stars:
# 01: Night sky with falling gold Projectile_12 stars (glow/trail) above the canopy.
# 02: Landed Item_75 animated Fallen Star pickup glowing on the grass.
# 03: Inventory with cropped Fallen Star icon and crafted Mana Crystal icon.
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
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	world.WorldEvents.FallenStarBoostOverrideForTest = 0.0
	world.WorldEvents.SetupFallenStarNight()
	await process_frame
	await process_frame
	await create_timer(2.5).timeout

	var events = world.WorldEvents
	var cam := player.get_node("FollowPlayer") as Camera3D
	var original_pos: Vector3 = player.global_position
	var original_rot: Vector3 = player.rotation
	var original_cam_rot: Vector3 = cam.rotation

	# Showcase sky camera above the forest canopy; stage several falling stars.
	var player_local: Vector3 = world.Terrain.to_local(player.global_position)
	var sky_cam := Camera3D.new()
	sky_cam.fov = 72.0
	sky_cam.near = 0.05
	root.add_child(sky_cam)
	sky_cam.current = true
	sky_cam.global_position = world.Terrain.to_global(player_local + Vector3(0.0, 56.0, 14.0))
	sky_cam.look_at(world.Terrain.to_global(player_local + Vector3(0.0, 46.0, -24.0)), Vector3.UP)
	for _i in range(5):
		events.SpawnFallenStar()
	await create_timer(0.5).timeout
	await shot("01_falling_stars_night_sky")

	# Wait for a star to land, then frame the glowing golden pickup on the grass.
	var deadline := Time.get_ticks_msec() + 7000
	while Time.get_ticks_msec() < deadline and (int(events.FallenStarsLanded) < 1 or get_nodes_in_group("fallen_star_pickup").is_empty()):
		await process_frame
	sky_cam.current = false
	cam.current = true
	var pickups := get_nodes_in_group("fallen_star_pickup")
	if pickups.size() > 0:
		var pickup = pickups[0]
		var pickup_pos: Vector3 = pickup.global_position
		player.global_position = pickup_pos + Vector3(3.4, 1.6, 3.4)
		await create_timer(0.45).timeout
		cam.look_at(pickup_pos + Vector3.UP * 0.45, Vector3.UP)
		await create_timer(0.3).timeout
	await shot("02_fallen_star_pickup_on_grass")

	# Restore the starting view and show inventory icons: cropped Fallen Star (Item_75)
	# and Mana Crystal (Item_109) crafted from 5 Fallen Stars.
	player.global_position = original_pos
	player.rotation = original_rot
	cam.rotation = original_cam_rot
	player.ClearMainInventory()
	player.GiveItem("FallenStar", 12)
	player.CraftItem("ManaCrystal")
	player.SelectItemById("ManaCrystal")
	var ui = world.get_node("MainGameUI")
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await create_timer(0.35).timeout
	await shot("03_fallen_star_and_mana_crystal_inventory")

	print("Fallen Stars showcase complete: spawned=%d landed=%d collected=%d" % [
		int(events.FallenStarsSpawned), int(events.FallenStarsLanded), int(events.FallenStarsCollected)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
