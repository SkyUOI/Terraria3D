extends SceneTree

# Rendered Vulkan showcase for vanilla AchievementAdvisor card:
# 01: Expanded inventory with the suggested-achievement card to the right of the
#     10x5 grid above the coins/ammo columns (locked TIMBER icon strip frame +528,
#     Achievement_Borders, dimmed like vanilla).
# 02: Hover state with gold Achievement_Borders_MouseHoverThin border and item-style
#     tooltip carrying the localized achievement name and description.
# 03: Clicking the card opens the in-game Settings -> Achievements page.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var start_ms := 0

func _initialize() -> void:
	start_ms = Time.get_ticks_msec()
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.25).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func run() -> void:
	var path := ProjectSettings.globalize_path("user://achievements.json")
	FileAccess.open(path, FileAccess.WRITE).store_string(JSON.stringify({"Unlocked": []}))

	var world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui = world.get_node("MainGameUI")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	if Time.get_ticks_msec() - start_ms > 24000:
		push_error("Achievement advisor showcase timed out waiting for player.")
		quit(1)
		return
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		npc.visible = false
		npc.set_physics_process(false)
	for enemy in get_nodes_in_group("enemy"):
		enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	ui.visible = true
	ui.SetPlayerInventoryOpen(true)
	await create_timer(0.5).timeout
	await shot("01_inventory_advisor_timber")

	var advisor := ui.find_child("AchievementAdvisor", true, false) as Control
	if advisor != null:
		Input.warp_mouse(advisor.get_global_rect().get_center())
		advisor.emit_signal("mouse_entered")
		var motion := InputEventMouseMotion.new()
		motion.position = advisor.size * 0.5
		motion.global_position = advisor.get_global_rect().get_center()
		advisor.emit_signal("gui_input", motion)
		await create_timer(0.35).timeout
		await shot("02_advisor_hover_tooltip")
		var click := InputEventMouseButton.new()
		click.button_index = MOUSE_BUTTON_LEFT
		click.pressed = true
		click.position = advisor.size * 0.5
		advisor.emit_signal("gui_input", click)
		await create_timer(0.35).timeout
		await shot("03_advisor_click_achievements_page")

	print("Achievement advisor showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
