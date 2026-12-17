extends SceneTree

# Rendered Vulkan showcase for vanilla Lantern Night:
# 01: Night sky filled with Extra_134 3-variant floating sky lanterns (parallax depth,
#     orange glow/flicker, sway) after a boss-first-kill scheduled lantern night.
# 02: Wind drift variant with wind speed active (lanterns shift with wind).
# 03: Dawn fading lanterns out + status feed announcing the end of the lantern night.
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
	if Time.get_ticks_msec() - start_ms > 24000:
		push_error("Lantern Night showcase timed out waiting for player.")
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

	events.NotifyFirstBossDefeat()
	scene.DayCycleNode.SetMinutes(1260.0)
	await create_timer(1.1).timeout
	await shot("01_lantern_night_sky")

	events.SetWindForTest(0.55, 0.55)
	await create_timer(1.2).timeout
	await shot("02_lantern_night_wind_drift")

	events.SetWindForTest(0.0, 0.0)
	scene.DayCycleNode.SetMinutes(360.0)
	await create_timer(0.9).timeout
	await shot("03_lantern_night_dawn_fade")

	print("Lantern Night showcase complete.")
	scene.queue_free()
	await create_timer(0.3).timeout
	quit(0)
