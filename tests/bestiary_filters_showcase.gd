extends SceneTree

# Rendered Vulkan showcase for the vanilla Bestiary filtering options grid:
# 01: Filter popup opened above details with Icon_Tags_Shadow filter buttons
#     and Filters (0) label.
# 02: Boss filter active (bright picked panel) filtering the entry grid to bosses.
# 03: Boss + Enemy union active showing active styling and combined results.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.3).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func press(ui: Node, name: String) -> void:
	var button = ui.find_child(name, true, false)
	if button != null:
		button.emit_signal("pressed")
	await process_frame
	await process_frame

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
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	var ui = world.get_node("MainGameUI")
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await process_frame
	await press(ui, "BestiaryButton")

	# Unlock all entries so icons, progress and the Unlocked filter are available.
	for node in ui.find_children("Entry_*", "", true, false):
		var key := str(node.get_meta("bestiary_key", ""))
		if key.is_empty():
			continue
		var category := int(node.get_meta("bestiary_category", 0))
		if category == 1:
			world.WorldEvents.RecordTownNpcChat(key)
		else:
			for _i in range(50):
				world.WorldEvents.RecordBestiaryKill(key)
	await press(ui, "BestiarySortButton")
	await press(ui, "BestiaryFilterButton")
	await shot("01_bestiary_filter_grid_open")

	await press(ui, "BestiaryFilter_boss")
	await shot("02_bestiary_filter_boss")
	await press(ui, "BestiaryFilter_enemy")
	await shot("03_bestiary_filter_boss_enemy_union")

	print("Bestiary filters showcase complete.")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
