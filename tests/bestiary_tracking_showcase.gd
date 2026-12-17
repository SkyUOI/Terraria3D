extends SceneTree

# Rendered Vulkan showcase for vanilla Bestiary unlock tracking/progress:
# 01: Fresh world: 0% Collected, locked Icon_Locked silhouettes, ??? name/category/stats,
#     empty progress bar and hidden kill counter.
# 02: GreenSlime after 50 kills (stage 4): real sprite/name, revealed stats, kill counter
#     "50" and ItemDropBestiaryInfoElement drop rows with real item icons + stack/rates.
# 03: Town NPC chat unlock and 100% Collected after unlocking every registry entry.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var ui: Control
var cam: Camera3D
var floor_x := 0
var floor_y := 0
var floor_z := 0
var floor_top := Vector3.ZERO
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

func setup_world() -> bool:
	var loaded = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		loaded.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(loaded)
	current_scene = loaded
	scene = loaded
	player = loaded.get_node("Player")
	ui = loaded.get_node("MainGameUI")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	if Time.get_ticks_msec() - start_ms > 24000:
		push_error("Bestiary tracking showcase timed out waiting for player.")
		return false
	scene.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		npc.visible = false
		if npc.has_node("Ai"):
			npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
	for enemy in get_nodes_in_group("enemy"):
		enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	scene.SetWorldDifficulty("Classic")
	scene.DayCycleNode.TimeFrozen = true
	scene.DayCycleNode.SetMinutes(1200.0)
	loaded.WorldEvents.AutoWeatherEnabled = false
	loaded.WorldEvents.set_process(false)
	loaded.WorldEvents.SetRain(false)
	ui.visible = true

	cam = Camera3D.new()
	cam.fov = 50.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true

	var terrain = scene.Terrain
	var p_local: Vector3 = terrain.to_local(player.global_position)
	floor_x = int(floor(p_local.x))
	floor_y = int(floor(p_local.y)) + 40
	floor_z = int(floor(p_local.z)) - 6
	player.global_position = terrain.to_global(Vector3(floor_x, floor_y + 2.85, floor_z + 3))
	await create_timer(4.0).timeout
	for _i in range(20):
		await process_frame
	var tool = terrain.get_voxel_tool()
	var snow: int = int(scene.GetBlockModel("Snow"))
	tool.value = snow
	tool.do_box(Vector3i(floor_x - 38, floor_y - 3, floor_z - 24), Vector3i(floor_x + 38, floor_y, floor_z + 24))
	tool.value = 0
	tool.do_box(Vector3i(floor_x - 38, floor_y + 1, floor_z - 24), Vector3i(floor_x + 38, floor_y + 24, floor_z + 24))
	await create_timer(2.5).timeout
	for _i in range(24):
		await process_frame
	floor_top = terrain.to_global(Vector3(floor_x, floor_y + 1, floor_z))
	player.global_position = floor_top + Vector3(0.0, 0.93, 2.6)
	player.velocity = Vector3.ZERO
	player.rotation_degrees = Vector3(0, 180, 0)
	player.SetThirdPersonView(true)
	player.PlayerModel.visible = false
	player.set_physics_process(false)
	player.ClearMainInventory()

	var fill := OmniLight3D.new()
	fill.light_color = Color(1.0, 0.9, 0.88)
	fill.light_energy = 3.0
	fill.omni_range = 30.0
	fill.shadow_enabled = false
	scene.add_child(fill)
	fill.global_position = floor_top + Vector3(0.0, 7.0, -4.0)

	cam.global_position = floor_top + Vector3(0.0, 3.0, -12.0)
	cam.look_at(floor_top + Vector3(0.0, 2.0, 0.0), Vector3.UP)
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	var book_btn = ui.find_child("BestiaryButton", true, false)
	if book_btn != null:
		book_btn.emit_signal("pressed")
	await process_frame
	await process_frame
	return true

func set_search(text: String) -> void:
	var search = ui.find_child("BestiarySearch", true, false)
	if search != null:
		search.text = text
		search.emit_signal("text_changed", text)
	await process_frame
	await process_frame

func press_node(name: String) -> void:
	var node = ui.find_child(name, true, false)
	if node != null:
		node.emit_signal("pressed")
		await process_frame
		await process_frame

func run() -> void:
	if not await setup_world():
		quit(1)
		return

	# 01. Fresh world is 0% with locked silhouettes and ??? details.
	await shot("01_fresh_world_locked_0_percent")

	# 02. GreenSlime at 50 kills (stage 4) shows sprite/name, stats, counter and drop rows.
	for _i in range(50):
		scene.WorldEvents.RecordBestiaryKill("GreenSlime")
	await set_search("GreenSlime")
	await press_node("Entry_GreenSlime")
	await shot("02_greenslime_50_kills_stats_counter_drops")

	# 03. Chat unlock + full completion to 100% Collected.
	scene.WorldEvents.RecordTownNpcChat("Guide")
	for node in ui.find_children("Entry_*", "", true, false):
		var key := str(node.get_meta("bestiary_key", ""))
		if key.is_empty() or key == "GreenSlime" or key == "Guide":
			continue
		if int(node.get_meta("bestiary_category", 0)) == 1:
			scene.WorldEvents.RecordTownNpcChat(key)
		else:
			for _i in range(50):
				scene.WorldEvents.RecordBestiaryKill(key)
	await set_search("Guide")
	await press_node("Entry_Guide")
	await shot("03_full_100_percent_guide_chat_unlock")

	print("Bestiary tracking showcase complete.")
	scene.queue_free()
	await create_timer(0.3).timeout
	quit(0)
