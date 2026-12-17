extends SceneTree

# Rendered Vulkan showcase for the vanilla-style Bestiary UI:
# 01: default first page (Town NPCs first, Guide selected), vanilla Slot_* buttons,
#     search/filter/sort bar, range text 1-30, 100% Collected progress bar and
#     Portrait_Front + Stat_HP/Attack/Defense/Knockback detail panels.
# 02: Boss filter page with pagination and boss head icons/stats.
# 03: Search (localized Force Bubble name) with single filtered result and 1000 Life / 0 Attack / 20 Defense / High knockback.
# 04: Sort by Hit Points on page 1 with full grid and details.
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
		push_error("Bestiary showcase timed out waiting for player.")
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
	# This showcase illustrates the fully populated vanilla layout (100% Collected);
	# seed every registry entry through the vanilla kill/chat unlock trackers.
	for node in ui.find_children("Entry_*", "", true, false):
		var key := str(node.get_meta("bestiary_key", ""))
		if key.is_empty():
			continue
		if int(node.get_meta("bestiary_category", 0)) == 1:
			scene.WorldEvents.RecordTownNpcChat(key)
		else:
			for _i in range(50):
				scene.WorldEvents.RecordBestiaryKill(key)
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	var book_btn = ui.find_child("BestiaryButton", true, false)
	if book_btn != null:
		book_btn.emit_signal("pressed")
	await process_frame
	await process_frame
	return true

func press_node(name: String) -> void:
	var node = ui.find_child(name, true, false)
	if node != null:
		node.emit_signal("pressed")
		await process_frame
		await process_frame

func set_search(text: String) -> void:
	var search = ui.find_child("BestiarySearch", true, false)
	if search != null:
		search.text = text
		search.emit_signal("text_changed", text)
	await process_frame
	await process_frame

func run() -> void:
	if not await setup_world():
		quit(1)
		return

	# 01. Default first page with Guide selected.
	await shot("01_bestiary_default_guide")
	await press_node("BestiaryPageForward")
	await shot("02_bestiary_page_2")
	await press_node("BestiaryPageBack")

	# 02. Boss filter (All -> Boss).
	await press_node("BestiaryFilterButton")
	await press_node("Entry_EyeOfCthulhu")
	await shot("03_bestiary_boss_filter")
	# Cycle Boss -> Enemy -> Town -> All.
	await press_node("BestiaryFilterButton")
	await press_node("BestiaryFilterButton")
	await press_node("BestiaryFilterButton")

	# 03. Search for Force Bubble.
	var query := str(TranslationServer.translate("NPCs.NPCName.ForceBubble"))
	await set_search(query)
	await press_node("Entry_ForceBubble")
	await shot("04_bestiary_search_force_bubble")
	await set_search("")

	# 04. Sort by Hit Points on page 1.
	await press_node("BestiarySortButton")
	await press_node("BestiarySortButton")
	await press_node("Entry_Guide")
	await shot("05_bestiary_sort_hp")

	print("Bestiary UI showcase complete.")
	scene.queue_free()
	await create_timer(0.3).timeout
	quit(0)
