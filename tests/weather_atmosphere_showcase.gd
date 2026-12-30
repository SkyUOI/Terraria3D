extends SceneTree

# Rendered Vulkan showcase for vanilla weather atmosphere:
# 01: Sandstorm: translucent sandy screen tint + Dust.png frame 268 particles blowing
#     across the camera, status feed SandstormStarted message, HUD visible.
# 02: Windy Day: Dust.png frame 76 gust particles in daylight, WindyDay feed message.
# 03: Thunderstorm: rain + lightning bolt/flash overlay from vanilla NewLightning timing,
#     thunderstorm status feed, HUD visible.
# 04: Blizzard: snow-biome rain with white Dust.png 76 snow particles + cold blue-white tint.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var ui: Control
var events
var start_ms := 0

func _initialize() -> void:
	start_ms = Time.get_ticks_msec()
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(3):
		await process_frame
	await create_timer(0.2).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func run() -> void:
	scene = load("res://src/main.tscn").instantiate()
	root.add_child(scene)
	current_scene = scene
	player = scene.get_node("Player")
	ui = scene.get_node("MainGameUI")
	events = scene.WorldEvents
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	if Time.get_ticks_msec() - start_ms > 60000:
		push_error("Weather showcase timed out waiting for player.")
		quit(1)
		return
	scene.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		npc.visible = false
		npc.set_physics_process(false)
	for enemy in get_nodes_in_group("enemy"):
		enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	scene.SetWorldDifficulty("Classic")
	scene.DayCycleNode.TimeFrozen = true
	scene.DayCycleNode.SetMinutes(600.0)
	events.AutoWeatherEnabled = false
	events.SetRain(false)
	events.SetWindForTest(0.0, 0.0)
	ui.visible = true
	await create_timer(0.4).timeout

	# 01. Sandstorm with high intended severity so the tint/particles are obvious.
	events.SetSandstormZoneForTest(true)
	events.SetWindForTest(0.8, 0.8)
	for _i in range(20):
		events.StartSandstorm()
		if float(events.SandstormIntendedSeverity) >= 1.0:
			break
	events.AdvanceWeatherAtmosphere(12.0)
	await create_timer(0.6).timeout
	await shot("01_sandstorm_dust_overlay")

	# 02. Windy Day gust dust in daylight.
	events.StopSandstorm()
	events.SetSandstormZoneForTest(false)
	events.SetWindForTest(0.0, 0.0)
	events.AdvanceWeatherAtmosphere(10.0)
	events.SetWindForTest(0.62, 0.62)
	await create_timer(0.6).timeout
	await shot("02_windy_day_gusts")

	# 03. Thunderstorm lightning bolt + flash + delayed thunder.
	events.SetWindForTest(0.65, 0.65)
	events.SetRain(true)
	events.TriggerLightningForTest(true)
	await create_timer(0.35).timeout
	events.SetLightningFlashForTest(1.0, true)
	events.set_process(false)
	await shot("03_thunderstorm_lightning")
	events.set_process(true)

	events.SetLightningFlashForTest(0.0, false)
	events.SetWindForTest(0.55, 0.55)
	events.SetBlizzardForTest(true)
	events.SetRain(true)
	await create_timer(0.65).timeout
	await shot("04_blizzard_snow")
	events.SetBlizzardForTest(false)
	events.SetRain(false)

	# 05. Overcast cloudBG background layers (Background_112/113) with cloudBGAlpha=1.
	events.SetCloudBackgroundForTest(100.0, 1.0)
	events.SetWindForTest(0.6, 0.6)
	await create_timer(0.6).timeout
	var sky_cam := Camera3D.new()
	scene.add_child(sky_cam)
	sky_cam.global_position = player.global_position + Vector3(0.0, 1.6, 0.0)
	sky_cam.rotation_degrees = Vector3(28.0, 0.0, 0.0)
	sky_cam.fov = 75.0
	sky_cam.current = true
	await shot("05_overcast_cloud_bg")
	sky_cam.queue_free()
	var follow = player.get_node_or_null("FollowPlayer")
	if follow is Camera3D:
		follow.current = true
	events.SetCloudBackgroundForTest(0.0, 0.0)
	events.SetWindForTest(0.0, 0.0)

	print("Weather atmosphere showcase complete.")
	events.SetRain(false)
	scene.queue_free()
	await create_timer(0.3).timeout
	quit(0)
