extends SceneTree

# Rendered Vulkan 3-resolution showcase for NPC-AI102-SAND-ELEMENTAL:
# 01: Sand Elemental (NPC 541) beside a Projectile 657 Sandnado column.
# 02: Sand Elemental model/texture close-up.
# 03: Bestiary UI search "Sand Elemental" (5000 HP / 30 DEF / 40 DMG).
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
	tool.do_box(Vector3i(floor_x - 46, floor_y - 3, floor_z - 28),
		Vector3i(floor_x + 46, floor_y, floor_z + 28))
	# Clear a 16-block-tall desert chamber for the 3D Sand Elemental and a
	# tall authentic Projectile 657 layer stack.
	tool.value = 0
	tool.do_box(Vector3i(floor_x - 46, floor_y + 1, floor_z - 28),
		Vector3i(floor_x + 46, floor_y + 17, floor_z + 28))
	await create_timer(2.5).timeout
	for _i in range(24):
		await process_frame
	floor_top = terrain.to_global(Vector3(floor_x, floor_y + 1, floor_z))
	player.global_position = floor_top + Vector3(16.0, 0.93, 16.0)
	player.velocity = Vector3.ZERO
	player.visible = false

	fill = OmniLight3D.new()
	fill.light_color = Color(0.98, 0.95, 0.9)
	fill.light_energy = 4.6
	fill.omni_range = 44.0
	fill.shadow_enabled = false
	scene.add_child(fill)
	fill.global_position = floor_top + Vector3(0.0, 5.2, -4.0)
	cam.global_position = floor_top + Vector3(0.0, 3.5, -11.5)
	cam.look_at(floor_top + Vector3(0.0, 2.55, 0.5), Vector3.UP)
	await create_timer(2.5).timeout
	for _i in range(20):
		await process_frame

func clear_combat() -> void:
	for group in ["enemy", "boss_projectile"]:
		for node in get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await process_frame
	await process_frame
	await physics_frame

func find_enemy(type_id: String) -> Node:
	for node in get_nodes_in_group("enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func spawn_sand_elemental(x: float, z: float) -> Node:
	scene.SpawnManager.SpawnMinion("SandElemental", floor_top + Vector3(x, 3.0, z))
	await process_frame
	var enemy = find_enemy("SandElemental")
	if enemy != null:
		enemy.set_physics_process(false)
		var sprite = enemy.get_node_or_null("Hd2dSprite")
		var bottom := float(sprite.BottomOffsetY) if sprite != null else -0.90
		var origin_y: float = floor_top.y - bottom
		enemy.global_position = Vector3(floor_top.x + x, origin_y, floor_top.z + z)
		enemy.velocity = Vector3.ZERO
	return enemy

func spawn_sandnado(x: float, z: float) -> Node:
	var pos: Vector3 = floor_top + Vector3(x, 2.35, z)
	var column = scene.SpawnManager.SpawnHostileProjectile(
		pos, Vector3.ZERO, Color(0.84, 0.72, 0.39), 30, 1.0, 5.0,
		player, "Projectile_657", 1, 0.03125, 1.0, true, "SandElemental", null)
	await process_frame
	if column != null:
		column.set_physics_process(false)
		column.AdvanceSandnadoForTest(120)
		column.set_physics_process(false)
	return column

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

func pick_bestiary_entry(search_text: String, entry_name: String) -> void:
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

func read_label(node_name: String) -> String:
	var label = ui.find_child(node_name, true, false)
	return str(label.text) if label != null else ""

func run() -> void:
	await setup_world()
	await clear_combat()
	var elemental = await spawn_sand_elemental(-2.5, 0.4)
	var column = await spawn_sandnado(1.7, 0.6)
	var column_ready := column != null and bool(column.SandnadoColumnLayoutReady)
	var column_height := float(column.SandnadoColumnHeightWorld) if column != null else 0.0
	await create_timer(0.35).timeout
	await shot("01_sand_elemental_and_sandnado")

	# Close-up on the Sand Elemental (bestiary sprite is shown in the UI shot).
	if column != null:
		column.visible = false
	cam.global_position = floor_top + Vector3(-2.1, 2.2, -4.2)
	cam.look_at(floor_top + Vector3(-2.5, 1.35, 0.4), Vector3.UP)
	await create_timer(0.2).timeout
	await shot("02_sand_elemental_closeup")
	if column != null:
		column.visible = true

	unlock_all_bestiary()
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	var book = ui.find_child("BestiaryButton", true, false)
	if book != null:
		book.emit_signal("pressed")
	await process_frame
	await process_frame
	await pick_bestiary_entry("Sand Elemental", "Entry_SandElemental")
	await shot("03_bestiary_sand_elemental")
	var hp := read_label("BestiaryStatHPValue")
	var attack := read_label("BestiaryStatAttackValue")
	var defense := read_label("BestiaryStatDefenseValue")
	var knockback := read_label("BestiaryStatKnockbackValue")
	print("AI102 showcase complete: elemental=%s columnReady=%s columnHeight=%.2f hp=%s attack=%s defense=%s knockback=%s" % [
		str(elemental != null), str(column_ready), column_height, hp, attack, defense, knockback])
	scene.queue_free()
	await create_timer(0.3).timeout
	quit(0)
