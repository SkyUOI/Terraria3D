extends SceneTree

# Rendered Vulkan showcase for WEATHER-VANILLA-PARITY-ROUND3/ROUND5:
# 01: Vanilla NPC 604/605 LadyBug/GoldLadyBug and 356/444/669 Butterfly/GoldButterfly/Stinkbug.
# 02..06: Bestiary detail pages for each critter after sighting.
# 07: All 8 vanilla Butterfly styles (NPC_356 24-frame sheet, 3-frame subranges).
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var ui: Control
var cam: Camera3D
var floor_top := Vector3.ZERO
var spawned: Array = []
var start_ms := 0

const CRITTERS := [
	{"type": "LadyBug", "sheet": 604},
	{"type": "GoldLadyBug", "sheet": 605},
	{"type": "Butterfly", "sheet": 356},
	{"type": "GoldButterfly", "sheet": 444},
	{"type": "Stinkbug", "sheet": 669},
]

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
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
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
	if Time.get_ticks_msec() - start_ms > 60000:
		push_error("Weather critters showcase timed out waiting for player.")
		return false
	scene.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.visible = false
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.set_process(false)
	scene.SetWorldDifficulty("Classic")
	scene.DayCycleNode.TimeFrozen = true
	scene.DayCycleNode.SetMinutes(600.0)
	scene.WorldEvents.AutoWeatherEnabled = false
	scene.WorldEvents.set_process(false)
	scene.WorldEvents.SetRain(false)
	scene.WorldEvents.SetWindForTest(0.5, 0.5)
	scene.SpawnManager.ButterflyStyleOverrideForTest = 1
	ui.visible = true

	cam = Camera3D.new()
	cam.fov = 52.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true

	var terrain = scene.Terrain
	var p_local: Vector3 = terrain.to_local(player.global_position)
	var floor_x := int(floor(p_local.x))
	var floor_y := int(floor(p_local.y)) + 40
	var floor_z := int(floor(p_local.z)) - 6
	player.global_position = terrain.to_global(Vector3(floor_x, floor_y + 2.85, floor_z + 3))
	await create_timer(4.0).timeout
	for _i in range(20):
		await process_frame
	var tool = terrain.get_voxel_tool()
	var grass: int = int(scene.GetBlockModel("Grass"))
	if grass == 0:
		grass = int(scene.GetBlockModel("Dirt"))
	tool.value = grass
	tool.do_box(Vector3i(floor_x - 24, floor_y - 3, floor_z - 16), Vector3i(floor_x + 24, floor_y, floor_z + 16))
	tool.value = 0
	tool.do_box(Vector3i(floor_x - 24, floor_y + 1, floor_z - 16), Vector3i(floor_x + 24, floor_y + 16, floor_z + 16))
	await create_timer(2.5).timeout
	for _i in range(24):
		await process_frame
	floor_top = terrain.to_global(Vector3(floor_x, floor_y + 1, floor_z))
	player.global_position = floor_top + Vector3(0.0, 0.93, 4.0)
	player.velocity = Vector3.ZERO
	player.visible = false

	var fill := OmniLight3D.new()
	fill.light_color = Color(1.0, 0.96, 0.9)
	fill.light_energy = 3.0
	fill.omni_range = 30.0
	fill.shadow_enabled = false
	scene.add_child(fill)
	fill.global_position = floor_top + Vector3(0.0, 5.5, -3.0)

	cam.global_position = floor_top + Vector3(0.0, 1.5, -4.2)
	cam.look_at(floor_top + Vector3(0.0, 0.32, -0.5), Vector3.UP)
	await create_timer(1.2).timeout
	return true

func _spawn_critter(type_id: String, x: float, z: float) -> Node:
	var critter = scene.SpawnManager.SpawnAmbientCritterForTest(type_id, floor_top + Vector3(x, 2.0, z))
	if critter == null:
		return null
	critter.set_physics_process(false)
	critter.velocity = Vector3.ZERO
	critter.global_position = floor_top + Vector3(x, 0.35, z)
	critter.rotation = Vector3.ZERO
	var sprite = critter.get_node_or_null("Hd2dSprite")
	if sprite != null:
		sprite.set_process(false)
	return critter

func _open_bestiary_search(key: String, expected_sheet: int) -> bool:
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	var book := ui.find_child("BestiaryButton", true, false) as TextureButton
	if book == null:
		return false
	book.emit_signal("pressed")
	await process_frame
	await process_frame
	var search := ui.find_child("BestiarySearch", true, false) as LineEdit
	var selected := ui.find_child("SelectedEntry", true, false) as Label
	var icon := ui.find_child("SelectedIcon", true, false) as TextureRect
	if search == null or selected == null or icon == null:
		return false
	search.text = key
	search.emit_signal("text_changed", key)
	await process_frame
	var entry := ui.find_child("Entry_" + key, true, false) as TextureButton
	if entry == null or not entry.is_visible_in_tree():
		return false
	entry.emit_signal("pressed")
	await process_frame
	var expected_name := str(TranslationServer.translate("NPCs.NPCName." + key))
	var atlas = icon.texture as AtlasTexture
	var ok: bool = selected.text == expected_name and atlas != null \
		and atlas.atlas.resource_path.get_file() == "NPC_%d.png" % expected_sheet
	return ok

func _close_bestiary() -> void:
	var close_btn := ui.find_child("CloseBestiary", true, false) as TextureButton
	if close_btn != null:
		close_btn.emit_signal("pressed")
		await process_frame
	ui.SetPlayerInventoryOpen(false)
	await process_frame

func run() -> void:
	if not await setup_world():
		scene.queue_free()
		quit(1)
		return
	var xs := [-3.0, -1.5, 0.0, 1.5, 3.0]
	for i in range(CRITTERS.size()):
		var entry = CRITTERS[i]
		var critter = _spawn_critter(str(entry["type"]), xs[i], -0.6)
		spawned.append(critter)
	await create_timer(0.4).timeout
	await shot("01_weather_critters_in_world")
	var ok: bool = spawned.size() == CRITTERS.size()
	for critter in spawned:
		ok = ok and critter != null and is_instance_valid(critter)
	var shot_index := 2
	var bestiary_ok := {}
	for entry in CRITTERS:
		var type_id := str(entry["type"])
		var sheet := int(entry["sheet"])
		var found: bool = await _open_bestiary_search(type_id, sheet)
		bestiary_ok[type_id] = found
		await shot("%02d_bestiary_%s" % [shot_index, type_id.to_lower()])
		await _close_bestiary()
		ok = ok and found
		shot_index += 1
	# 07: all 8 Butterfly styles staged with explicit ai[2] style indices.
	for style in range(1, 9):
		var bfly = scene.SpawnManager.SpawnButterflyWithStyleForTest(
			floor_top + Vector3(-4.9 + (style - 1) * 1.4, 2.0, -0.5), style)
		if bfly == null:
			ok = false
			continue
		bfly.set_physics_process(false)
		bfly.velocity = Vector3.ZERO
		bfly.global_position = floor_top + Vector3(-4.9 + (style - 1) * 1.4, 0.45, -0.5)
		bfly.rotation = Vector3.ZERO
		var bfly_sprite = bfly.get_node_or_null("Hd2dSprite")
		if bfly_sprite != null:
			bfly_sprite.set_process(false)
	cam.global_position = floor_top + Vector3(0.0, 1.35, -6.0)
	cam.look_at(floor_top + Vector3(0.0, 0.55, -0.5), Vector3.UP)
	await create_timer(0.4).timeout
	await shot("07_butterfly_styles")
	print("Weather critters showcase complete: ok=%s spawned=%d bestiary=%s" % [
		str(ok), spawned.size(), str(bestiary_ok)])
	scene.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
