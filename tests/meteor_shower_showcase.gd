extends SceneTree

# Rendered Vulkan showcase for vanilla Meteor Shower parity:
# 01: Journey World Events panel with the Meteor Shower shortcut button.
# 02: Night meteor shower: Projectile_1078 3-frame falling meteors in the sky and
#     the vanilla "A meteor shower is happening!" status message.
# 03: Meteorite ore drops on the ground at dawn after shower impacts (forced drop roll stage).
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
	await create_timer(2.5).timeout

	var ui = world.get_node("MainGameUI")
	var menu = ui.JourneyPowersMenu
	ui.ToggleJourneyMenu()
	await process_frame
	menu.OpenCategory("weather")
	await process_frame
	await shot("01_journey_meteor_shower_button")
	ui.ToggleJourneyMenu()
	await process_frame

	var events = world.WorldEvents
	var cam := player.get_node("FollowPlayer") as Camera3D
	var original_cam_rot: Vector3 = cam.rotation
	world.DayCycleNode.SetMinutes(1200.0)
	events.StartMeteorShower()
	# Showcase sky camera above the forest canopy looking across the falling meteors.
	var player_local: Vector3 = world.Terrain.to_local(player.global_position)
	var sky_cam := Camera3D.new()
	sky_cam.fov = 72.0
	sky_cam.near = 0.05
	root.add_child(sky_cam)
	sky_cam.current = true
	sky_cam.global_position = world.Terrain.to_global(player_local + Vector3(0.0, 56.0, 14.0))
	sky_cam.look_at(world.Terrain.to_global(player_local + Vector3(0.0, 48.0, -24.0)), Vector3.UP)
	await create_timer(1.15).timeout
	await shot("02_meteor_shower_night_sky")

	# Force the 1/16 drop roll for a short window so one impact leaves Meteorite ore,
	# then frame that drop from the normal player camera.
	events.MeteorShowerDropRollOverrideForTest = 0.0
	var target_drops := int(events.MeteorShowerDropsSpawned) + 1
	var deadline := Time.get_ticks_msec() + 8000
	while Time.get_ticks_msec() < deadline and int(events.MeteorShowerDropsSpawned) < target_drops:
		await process_frame
	events.MeteorShowerDropRollOverrideForTest = -1.0
	# Let dawn clear the remaining falling stars so the ore drops read clearly on grass.
	world.DayCycleNode.SetMinutes(600.0)
	await create_timer(0.45).timeout
	sky_cam.current = false
	cam.current = true
	var drops := get_nodes_in_group("dropped_item")
	if drops.size() > 0:
		var drop = drops[0]
		var drop_pos: Vector3 = drop.global_position
		player.global_position = drop_pos + Vector3(3.2, 2.0, 3.2)
		await create_timer(1.0).timeout
		cam.rotation = original_cam_rot
		cam.look_at(drop_pos + Vector3.UP * 0.65, Vector3.UP)
		await create_timer(0.35).timeout
	await shot("03_meteor_shower_impacts_and_ore")

	print("Meteor Shower showcase complete: impacts=%d drops=%d active=%d" % [
		int(events.MeteorShowerImpacts), int(events.MeteorShowerDropsSpawned),
		int(events.MeteorShowerActiveStars)])
	events.StopMeteorShower()
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
