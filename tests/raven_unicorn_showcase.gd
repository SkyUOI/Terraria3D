extends SceneTree

# Rendered Vulkan showcase for Raven & Unicorn enemy data:
# 01: 3D lineup of Raven (NPC_301 5 frames) and Unicorn (NPC_86 16 frames).
# 02: Bestiary Raven entry showing its 1/10 Raven Feather drop.
# 03: Bestiary Unicorn entry showing its guaranteed Unicorn Horn drop.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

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
	if output.is_empty() or DisplayServer.get_name() == "headless": return
	for _i in range(4): await process_frame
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
		if player.is_on_floor(): break
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.SpawnManager.MaxSpawns = 100
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"): npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy): enemy.queue_free()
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
	cam.fov = 58.0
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
	for _i in range(20): await process_frame
	var tool = terrain.get_voxel_tool()
	tool.value = int(scene.GetBlockModel("Stone"))
	tool.do_box(Vector3i(floor_x - 42, floor_y - 3, floor_z - 28), Vector3i(floor_x + 42, floor_y, floor_z + 28))
	tool.value = 0
	tool.do_box(Vector3i(floor_x - 42, floor_y + 1, floor_z - 28), Vector3i(floor_x + 42, floor_y + 24, floor_z + 28))
	await create_timer(2.5).timeout
	for _i in range(24): await process_frame
	floor_top = terrain.to_global(Vector3(floor_x, floor_y + 1, floor_z))
	player.global_position = floor_top + Vector3(0.0, 0.93, 24.0)
	player.velocity = Vector3.ZERO
	player.visible = false
	fill = OmniLight3D.new()
	fill.light_color = Color(1.0, 0.94, 0.9)
	fill.light_energy = 3.2
	fill.omni_range = 34.0
	fill.shadow_enabled = false
	scene.add_child(fill)
	fill.global_position = floor_top + Vector3(0.0, 7.0, -3.0)
	cam.global_position = floor_top + Vector3(0.0, 4.6, -12.5)
	cam.look_at(floor_top + Vector3(0.0, 1.8, 2.0), Vector3.UP)
	await create_timer(2.5).timeout
	for _i in range(20): await process_frame

func spawn_enemy_at(type_id: String, x: float, z: float) -> void:
	scene.SpawnManager.SpawnMinion(type_id, floor_top + Vector3(x, 4.0, z))
	await process_frame
	var enemy: Node = null
	for node in get_nodes_in_group("enemy"):
		if is_instance_valid(node) and str(node.TypeId) == type_id:
			enemy = node
			break
	if enemy == null:
		push_error("Failed to spawn showcase enemy " + type_id)
		return
	if enemy.has_node("Ai"): enemy.get_node("Ai").set_physics_process(false)
	enemy.set_physics_process(false)
	var sprite = enemy.get_node("Hd2dSprite")
	var root_y := floor_top.y - float(sprite.BottomOffsetY) + (0.45 if bool(enemy.IsFlying) else 0.0)
	enemy.global_position = Vector3(floor_top.x + x, root_y, floor_top.z + z)
	enemy.velocity = Vector3.ZERO

func show_bestiary(type_id: String, search_text: String, file_name: String) -> void:
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	for _i in range(50): scene.WorldEvents.RecordBestiaryKill(type_id)
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	var book = ui.find_child("BestiaryButton", true, false)
	if book != null: book.emit_signal("pressed")
	await process_frame
	await process_frame
	var search = ui.find_child("BestiarySearch", true, false)
	if search != null:
		search.text = search_text
		search.emit_signal("text_changed", search_text)
	await process_frame
	await process_frame
	var entry = ui.find_child("Entry_" + type_id, true, false)
	if entry != null: entry.emit_signal("pressed")
	await process_frame
	await process_frame
	await shot(file_name)
	var drops := []
	var drop_list = ui.find_child("BestiaryDropList", true, false)
	if drop_list != null:
		for row in drop_list.get_children():
			drops.append(str(row.get_meta("item_id", "")))
	print("Bestiary %s drops=%s" % [type_id, str(drops)])
	ui.SetPlayerInventoryOpen(false)
	await process_frame

func run() -> void:
	await setup_world()
	await spawn_enemy_at("Raven", -1.6, 0.4)
	await spawn_enemy_at("Unicorn", 1.9, 0.8)
	await create_timer(0.5).timeout
	await shot("01_raven_and_unicorn_3d")
	await show_bestiary("Raven", "Raven", "02_bestiary_raven_raven_feather")
	await show_bestiary("Unicorn", "Unicorn", "03_bestiary_unicorn_unicorn_horn")
	print("Raven unicorn showcase complete")
	scene.queue_free()
	await create_timer(0.3).timeout
	quit(0)
