extends SceneTree

# Rendered Vulkan 3-resolution showcase for NPC-AI087-BIOME-MIMICS:
# 01: Corrupt / Crimson / Hallowed / Jungle Mimic 3D lineup.
# 02: Crimson Mimic close-up.
# 03: Bestiary UI Corrupt Mimic (3500 HP / 90 ATK / 34 DEF).
# 04: Bestiary UI Jungle Mimic (3500 HP / 90 ATK / 34 DEF / Gel Balloon drop).
# Run via scripts/capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var ui: Control
var cam: Camera3D
var floor_top := Vector3.ZERO
var fill: OmniLight3D

const LINEUP := [
	"BigMimicCorruption", "BigMimicCrimson", "BigMimicHallow", "BigMimicJungle",
]

func _initialize() -> void:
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

func setup_world() -> void:
	var world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.SpawnManager.MaxSpawns = 100
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	ui.visible = true

	cam = Camera3D.new()
	cam.fov = 56.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true

	var terrain = world.Terrain
	var p_local: Vector3 = terrain.to_local(player.global_position)
	var floor_x := int(floor(p_local.x))
	var floor_y := int(floor(p_local.y)) + 40
	var floor_z := int(floor(p_local.z)) - 6
	player.global_position = terrain.to_global(Vector3(floor_x, floor_y + 2.85, floor_z + 3))
	await create_timer(4.0).timeout
	for _i in range(20):
		await process_frame
	var tool = terrain.get_voxel_tool()
	var floor_block := int(scene.GetBlockModel("Sand"))
	if floor_block == 0:
		floor_block = int(scene.GetBlockModel("Snow"))
	tool.value = floor_block
	tool.do_box(Vector3i(floor_x - 42, floor_y - 3, floor_z - 28),
		Vector3i(floor_x + 42, floor_y, floor_z + 28))
	tool.value = 0
	tool.do_box(Vector3i(floor_x - 42, floor_y + 1, floor_z - 28),
		Vector3i(floor_x + 42, floor_y + 20, floor_z + 28))
	await create_timer(2.5).timeout
	for _i in range(24):
		await process_frame
	floor_top = terrain.to_global(Vector3(floor_x, floor_y + 1, floor_z))
	player.global_position = floor_top + Vector3(0.0, 0.93, 24.0)
	player.velocity = Vector3.ZERO
	player.visible = false

	fill = OmniLight3D.new()
	fill.light_color = Color(1.0, 0.96, 0.92)
	fill.light_energy = 5.2
	fill.omni_range = 40.0
	fill.shadow_enabled = false
	scene.add_child(fill)
	fill.global_position = floor_top + Vector3(0.0, 5.6, -4.0)
	cam.global_position = floor_top + Vector3(0.0, 3.1, -8.6)
	cam.look_at(floor_top + Vector3(0.0, 1.0, 1.5), Vector3.UP)
	await create_timer(2.5).timeout
	for _i in range(20):
		await process_frame

func find_enemy(type_id: String) -> Node:
	for node in get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func spawn_mimic(type_id: String, x: float, z: float) -> Node:
	scene.SpawnManager.SpawnMinion(type_id, floor_top + Vector3(x, 3.0, z))
	await process_frame
	var enemy = find_enemy(type_id)
	if enemy == null:
		push_error("Failed to spawn showcase enemy " + type_id)
		return null
	enemy.set_physics_process(false)
	var sprite = enemy.get_node_or_null("Hd2dSprite")
	var bottom := float(sprite.BottomOffsetY) if sprite != null else -0.80
	enemy.global_position = Vector3(
		floor_top.x + x, floor_top.y - bottom, floor_top.z + z)
	enemy.velocity = Vector3.ZERO
	enemy.ResetAi087BigMimicForTest()
	return enemy

func unlock_all_bestiary() -> void:
	for node in ui.find_children("Entry_*", "", true, false):
		var key := str(node.get_meta("bestiary_key", ""))
		if key.is_empty():
			continue
		if int(node.get_meta("bestiary_category", 0)) == 1:
			scene.WorldEvents.RecordTownNpcChat(key)
		else:
			for _i in range(50):
				scene.WorldEvents.RecordBestiaryKill(key)

func pick_bestiary(search_text: String, entry_name: String) -> void:
	var search = ui.find_child("BestiarySearch", true, false)
	if search != null:
		search.text = search_text
		search.emit_signal("text_changed", search_text)
	await process_frame
	await process_frame
	var entry = ui.find_child(entry_name, true, false)
	if entry != null:
		entry.emit_signal("pressed")
	await process_frame
	await process_frame

func read_label(name: String) -> String:
	var label = ui.find_child(name, true, false)
	return str(label.text) if label != null else ""

func run() -> void:
	await setup_world()
	var spawned: Array = []
	var xs := [-3.9, -1.3, 1.3, 3.9]
	for i in range(LINEUP.size()):
		spawned.append(await spawn_mimic(str(LINEUP[i]), float(xs[i]), 1.5))
	await create_timer(0.3).timeout
	await shot("01_biome_mimics_lineup")

	if spawned.size() > 1 and spawned[1] != null:
		cam.global_position = floor_top + Vector3(-1.3, 1.72, -1.15)
		cam.look_at(floor_top + Vector3(-1.3, 0.92, 1.5), Vector3.UP)
		await create_timer(0.2).timeout
		await shot("02_crimson_mimic_closeup")

	unlock_all_bestiary()
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	var book = ui.find_child("BestiaryButton", true, false)
	if book != null:
		book.emit_signal("pressed")
	await process_frame
	await process_frame

	await pick_bestiary("Corrupt Mimic", "Entry_BigMimicCorruption")
	await shot("03_bestiary_corrupt_mimic")
	var corrupt_hp := read_label("BestiaryStatHPValue")
	var corrupt_attack := read_label("BestiaryStatAttackValue")
	var corrupt_defense := read_label("BestiaryStatDefenseValue")

	await pick_bestiary("Jungle Mimic", "Entry_BigMimicJungle")
	await shot("04_bestiary_jungle_mimic")
	var jungle_hp := read_label("BestiaryStatHPValue")
	var jungle_attack := read_label("BestiaryStatAttackValue")
	var jungle_defense := read_label("BestiaryStatDefenseValue")

	print("AI087 showcase complete: spawned=%d entries=%d corrupt=%s/%s/%s jungle=%s/%s/%s" % [
		spawned.size(), ui.find_children("Entry_*", "", true, false).size(),
		corrupt_hp, corrupt_attack, corrupt_defense,
		jungle_hp, jungle_attack, jungle_defense])
	scene.queue_free()
	await create_timer(0.3).timeout
	quit(0)
