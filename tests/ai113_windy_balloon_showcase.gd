extends SceneTree

# Rendered Vulkan 3-resolution showcase for NPC-AI113-WINDY-BALLOON:
# 01: Blue / Green / Pinky / Purple tethered slime variants under Windy Balloons.
# 02: Pinky balloon + slime close-up.
# 03: Bestiary UI Windy Balloon (1 HP / 0 ATK / 0 DEF).
# 04: Bestiary UI Pinky (150 HP / 5 ATK / 5 DEF).
# Run via scripts/capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var ui: Control
var cam: Camera3D
var floor_top := Vector3.ZERO
var fill: OmniLight3D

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
		Vector3i(floor_x + 42, floor_y + 18, floor_z + 28))
	await create_timer(2.5).timeout
	for _i in range(24):
		await process_frame
	floor_top = terrain.to_global(Vector3(floor_x, floor_y + 1, floor_z))
	player.global_position = floor_top + Vector3(0.0, 0.93, 24.0)
	player.velocity = Vector3.ZERO
	player.visible = false

	fill = OmniLight3D.new()
	fill.light_color = Color(1.0, 0.96, 0.92)
	fill.light_energy = 4.8
	fill.omni_range = 38.0
	fill.shadow_enabled = false
	scene.add_child(fill)
	fill.global_position = floor_top + Vector3(0.0, 6.4, -3.0)
	cam.global_position = floor_top + Vector3(0.0, 3.3, -9.4)
	cam.look_at(floor_top + Vector3(0.0, 3.1, 2.0), Vector3.UP)
	await create_timer(2.5).timeout
	for _i in range(20):
		await process_frame

func find_balloon_not_in(before: Dictionary) -> Node:
	for node in get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() \
			and str(node.TypeId) == "WindyBalloon" and not before.has(node.get_instance_id()):
			return node
	return null

func spawn_balloon(variant: int, color: int, x: float, y: float, z: float) -> Node:
	var before := {}
	for node in get_nodes_in_group("enemy"):
		if is_instance_valid(node) and str(node.TypeId) == "WindyBalloon":
			before[node.get_instance_id()] = true
	scene.SpawnManager.SpawnMinion("WindyBalloon", floor_top + Vector3(x, y, z))
	var balloon = find_balloon_not_in(before)
	if balloon == null:
		push_error("Failed to spawn showcase WindyBalloon")
		return null
	balloon.set_physics_process(false)
	balloon.global_position = floor_top + Vector3(x, y, z)
	balloon.velocity = Vector3.ZERO
	balloon.Ai113ForcedVariantForTest = variant
	balloon.Ai113ForcedColorForTest = color
	balloon.ResetAi113WindyBalloonForTest()
	balloon.AdvanceAi113WindyBalloonForTest(1)
	balloon.set_physics_process(false)
	return balloon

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
	var balloons: Array = []
	var variants := [0, -3, -4, -7]
	var colors := [6, 5, 2, 7]
	var xs := [-4.2, -1.4, 1.4, 4.2]
	for i in range(4):
		balloons.append(await spawn_balloon(
			int(variants[i]), int(colors[i]), float(xs[i]), 4.4, 2.0))
	await create_timer(0.3).timeout
	await shot("01_windy_balloon_slime_variants")

	for i in range(balloons.size()):
		if i != 2 and balloons[i] != null:
			balloons[i].visible = false
			var other_slave = balloons[i].Ai113SlaveNode
			if other_slave != null:
				other_slave.visible = false
	cam.global_position = floor_top + Vector3(1.4, 3.55, -2.2)
	cam.look_at(floor_top + Vector3(1.4, 3.35, 2.0), Vector3.UP)
	await create_timer(0.2).timeout
	await shot("02_windy_balloon_pinky_closeup")

	unlock_all_bestiary()
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	var book = ui.find_child("BestiaryButton", true, false)
	if book != null:
		book.emit_signal("pressed")
	await process_frame
	await process_frame

	await pick_bestiary("Windy Balloon", "Entry_WindyBalloon")
	await shot("03_bestiary_windy_balloon")
	var balloon_hp := read_label("BestiaryStatHPValue")
	var balloon_attack := read_label("BestiaryStatAttackValue")
	var balloon_defense := read_label("BestiaryStatDefenseValue")

	await pick_bestiary("Pinky", "Entry_Pinky")
	await shot("04_bestiary_pinky")
	var pinky_hp := read_label("BestiaryStatHPValue")
	var pinky_attack := read_label("BestiaryStatAttackValue")
	var pinky_defense := read_label("BestiaryStatDefenseValue")

	print("AI113 showcase complete: balloons=%d entries=%d windy=%s/%s/%s pinky=%s/%s/%s" % [
		balloons.size(), ui.find_children("Entry_*", "", true, false).size(),
		balloon_hp, balloon_attack, balloon_defense,
		pinky_hp, pinky_attack, pinky_defense])
	scene.queue_free()
	await create_timer(0.3).timeout
	quit(0)
