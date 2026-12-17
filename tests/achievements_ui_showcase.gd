extends SceneTree

# Rendered Vulkan showcase for the vanilla-style Achievements UI:
# 01: Main menu Achievements screen with vanilla title tab, 4 category toggles,
#     sorted list (unlocked first then alphabetical), 64x64 icon strip/borders,
#     sliced Achievement_InnerPanelTop/Bottom strips and vanilla Back button.
# 02: Category filter toggled off (Slayer) with hover tooltip on Collector.
# 03: Hovered achievement card highlighting.
# 04: In-game Settings -> Achievements compact page using the same vanilla cards.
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
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func seed_achievements(ids: Array) -> void:
	var path := ProjectSettings.globalize_path("user://achievements.json")
	FileAccess.open(path, FileAccess.WRITE).store_string(JSON.stringify({"Unlocked": ids}))

func move_mouse(point: Vector2) -> void:
	Input.warp_mouse(point)
	var motion := InputEventMouseMotion.new()
	motion.position = point
	motion.global_position = point
	root.push_input(motion, true)
	await process_frame
	await process_frame

func run() -> void:
	seed_achievements(["TIMBER", "EYE_ON_YOU", "WALK_THE_PLANK", "DEFEAT_DREADNAUTILUS"])
	var menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	root.add_child(menu)
	current_scene = menu
	await process_frame
	await process_frame
	menu.get_node("Mask").hide()
	await process_frame
	var ach_button: Button = menu.get_node("MainButtons/Achievements")
	ach_button.emit_signal("pressed")
	await process_frame
	await process_frame
	await shot("01_main_achievements_list")

	var view: Node = menu.find_child("AchievementsView", true, false)
	if view != null:
		var slayer := view.find_child("CategoryToggle_0", true, false) as TextureButton
		if slayer != null:
			slayer.emit_signal("pressed")
		var collector := view.find_child("CategoryToggle_1", true, false) as TextureButton
		if collector != null:
			await move_mouse(collector.get_global_rect().get_center())
		await shot("02_main_achievements_filter_tooltip")
		if slayer != null:
			slayer.emit_signal("pressed")
		var eye := view.find_child("Achievement_EYE_ON_YOU", true, false) as Control
		if eye != null:
			await move_mouse(eye.get_global_rect().get_center())
		await shot("03_main_achievements_hover")
		var back := view.find_child("AchievementBackButton", true, false) as Button
		if back != null:
			back.emit_signal("pressed")
		await process_frame
	menu.queue_free()
	await create_timer(0.5).timeout

	# In-game Settings -> Achievements compact page.
	var world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	if Time.get_ticks_msec() - start_ms > 45000:
		push_error("Achievements showcase timed out waiting for player.")
		quit(1)
		return
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	for npc in get_nodes_in_group("npc"):
		npc.set_physics_process(false)
	var ui = world.get_node("MainGameUI")
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await process_frame
	var settings_btn = ui.find_child("VanillaSettingsButton", true, false)
	if settings_btn != null:
		settings_btn.emit_signal("pressed")
	await process_frame
	await process_frame
	var category5 = ui.find_child("Category_5", true, false)
	if category5 != null:
		category5.emit_signal("pressed")
	await process_frame
	await process_frame
	await shot("04_ingame_settings_achievements")

	print("Achievements UI showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
