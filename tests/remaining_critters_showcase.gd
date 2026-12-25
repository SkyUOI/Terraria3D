extends SceneTree

# Rendered Vulkan showcase for NPC-REMAINING-CRITTERS-SPAWN-CATCH-AND-BESTIARY:
# 01: Six newly added vanilla critters staged in the world:
#     GoldGoldfishWalker, Grebe2, Dolphin, SeaTurtle, BoundTownSlimeYellow (Mystic Frog), OwlMimic.
# 02: Bestiary detail page for Mystic Frog (BoundTownSlimeYellow, NPC_687).
# 03: Bestiary detail page for Dolphin (NPC_615).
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
	{"type": "GoldGoldfishWalker", "sheet": 593},
	{"type": "Grebe2", "sheet": 609},
	{"type": "Dolphin", "sheet": 615},
	{"type": "SeaTurtle", "sheet": 625},
	{"type": "BoundTownSlimeYellow", "sheet": 687},
	{"type": "OwlMimic", "sheet": 689},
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
	if Time.get_ticks_msec() - start_ms > 24000:
		push_error("Remaining critters showcase timed out waiting for player.")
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

	cam.global_position = floor_top + Vector3(0.0, 2.6, -7.8)
	cam.look_at(floor_top + Vector3(0.0, 0.75, -0.5), Vector3.UP)
	await create_timer(1.2).timeout
	return true

func _spawn_critter(type_id: String, x: float, z: float) -> Node:
	var critter = scene.SpawnManager.SpawnAmbientCritterForTest(type_id, floor_top + Vector3(x, 2.0, z))
	if critter == null:
		return null
	critter.set_physics_process(false)
	critter.velocity = Vector3.ZERO
	critter.global_position = floor_top + Vector3(x, 0.45, z)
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
	var xs := [-4.2, -2.5, -0.85, 0.85, 2.5, 4.2]
	for i in range(CRITTERS.size()):
		var entry = CRITTERS[i]
		var critter = _spawn_critter(str(entry["type"]), xs[i], -0.8)
		spawned.append(critter)
	await create_timer(0.4).timeout
	await shot("01_remaining_critters_in_world")
	var ok: bool = spawned.size() == 6
	for critter in spawned:
		ok = ok and critter != null and is_instance_valid(critter)
	var frog_ok: bool = await _open_bestiary_search("BoundTownSlimeYellow", 687)
	await shot("02_bestiary_mystic_frog")
	await _close_bestiary()
	var dolphin_ok: bool = await _open_bestiary_search("Dolphin", 615)
	await shot("03_bestiary_dolphin")
	await _close_bestiary()
	ok = ok and frog_ok and dolphin_ok
	print("Remaining critters showcase complete: ok=%s spawned=%d frog_bestiary=%s dolphin_bestiary=%s" % [
		str(ok), spawned.size(), str(frog_ok), str(dolphin_ok)])
	scene.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
