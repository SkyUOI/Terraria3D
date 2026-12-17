extends SceneTree

# Rendered Vulkan showcase for vanilla achievement unlock popups:
# 01: FIRST_KILL unlock popup (vanilla 64x64 icon + Achievement_Borders, dark blue
#     translucent panel, bottom-center anchor) with Achievements.Completed status feed line.
# 02: Second simultaneous unlock (WALK_THE_PLANK from Pirate Invasion) stacked 50px
#     above the first popup like InGameNotificationsTracker.
# 03: Hovered popup highlight (backdrop alpha 0.5 -> 0.75, white title).
# 04: Clicking a popup opens the in-game Settings -> Achievements page.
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
	for _i in range(4):
		await process_frame
	await create_timer(0.15).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func move_mouse(point: Vector2) -> void:
	Input.warp_mouse(point)
	var motion := InputEventMouseMotion.new()
	motion.position = point
	motion.global_position = point
	root.push_input(motion, true)
	await process_frame
	await process_frame

func run() -> void:
	var path := ProjectSettings.globalize_path("user://achievements.json")
	FileAccess.open(path, FileAccess.WRITE).store_string(JSON.stringify({"Unlocked": []}))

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
		push_error("Achievement popup showcase timed out waiting for player.")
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
	scene.DayCycleNode.SetMinutes(1200.0)
	events.AutoWeatherEnabled = false
	events.set_process(false)
	events.SetRain(false)
	ui.visible = true
	await create_timer(0.5).timeout

	# 01. FIRST_KILL via real enemy death.
	scene.SpawnManager.SpawnMinion("GreenSlime", player.global_position + Vector3(3.0, 1.0, 0.0))
	await process_frame
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy) and str(enemy.TypeId) == "GreenSlime":
			enemy.Health.Kill()
			break
	await create_timer(0.55).timeout
	await shot("01_first_kill_popup")

	# 02. Second unlock while first popup is alive: WALK_THE_PLANK stacks above it.
	events.StartPirateInvasion()
	var guard := 0
	while bool(events.PirateInvasionActive) and guard < 600:
		events.NotifyPirateEnemyKilled(212)
		guard += 1
	await create_timer(0.6).timeout
	await shot("02_walk_the_plank_stacked")

	# 03. Hover highlight on the lower popup.
	var first := ui.find_child("AchievementPopup_FIRST_KILL", true, false) as Control
	var second := ui.find_child("AchievementPopup_WALK_THE_PLANK", true, false) as Control
	if first != null:
		await move_mouse(first.get_global_rect().get_center())
	await shot("03_popup_hover")

	# 04. Click the upper popup to open Settings -> Achievements.
	if second != null:
		var click := InputEventMouseButton.new()
		click.button_index = MOUSE_BUTTON_LEFT
		click.pressed = true
		click.position = second.get_global_rect().get_center()
		second.emit_signal("gui_input", click)
	await create_timer(0.4).timeout
	await shot("04_popup_click_achievements_page")

	print("Achievement popup showcase complete.")
	scene.queue_free()
	await create_timer(0.3).timeout
	quit(0)
