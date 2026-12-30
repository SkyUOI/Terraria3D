extends SceneTree

# Rendered Vulkan 3-resolution showcase for NPC-AI005-HORNETS-BEES:
# 01: Hornet family, Moss Hornet, Bee, BeeSmall + Projectile 55 stinger.
# 02: Bestiary UI search Hornet (NPC 42 / 48 HP / native sprite).
# 03: Bestiary UI search Moss Hornet (NPC 176 / 220 HP / native sprite).
# 04: Bestiary UI search Bee (NPC 210 / 20 HP / native sprite).
# Run via scripts/capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var ui: Control
var cam: Camera3D
var floor_top := Vector3.ZERO
var fill: OmniLight3D

const LINEUP := [
	"Hornet", "HornetFatty", "HornetHoney", "HornetLeafy", "HornetSpikey",
	"HornetStingy", "MossHornet", "Bee", "BeeSmall",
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
	var floor_block := int(scene.GetBlockModel("Snow"))
	if floor_block == 0:
		floor_block = int(scene.GetBlockModel("Sand"))
	tool.value = floor_block
	tool.do_box(Vector3i(floor_x - 46, floor_y - 3, floor_z - 28),
		Vector3i(floor_x + 46, floor_y, floor_z + 28))
	tool.value = 0
	tool.do_box(Vector3i(floor_x - 46, floor_y + 1, floor_z - 28),
		Vector3i(floor_x + 46, floor_y + 26, floor_z + 28))
	await create_timer(2.5).timeout
	for _i in range(24):
		await process_frame
	floor_top = terrain.to_global(Vector3(floor_x, floor_y + 1, floor_z))
	player.global_position = floor_top + Vector3(4.0, 0.93, 2.0)
	player.velocity = Vector3.ZERO
	player.visible = false

	fill = OmniLight3D.new()
	fill.light_color = Color(0.92, 0.94, 0.78)
	fill.light_energy = 3.2
	fill.omni_range = 32.0
	fill.shadow_enabled = false
	scene.add_child(fill)
	fill.global_position = floor_top + Vector3(0.0, 6.0, -2.0)
	cam.global_position = floor_top + Vector3(0.0, 3.8, -14.4)
	cam.look_at(floor_top + Vector3(0.0, 2.0, 1.0), Vector3.UP)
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

func spawn_air(type_id: String, x: float, y: float, z: float) -> Node:
	scene.SpawnManager.SpawnMinion(type_id, floor_top + Vector3(x, y, z))
	await process_frame
	var enemy = find_enemy(type_id)
	if enemy == null:
		push_error("Failed to spawn showcase enemy " + type_id)
		return null
	enemy.set_physics_process(false)
	if enemy.has_node("Ai"):
		enemy.get_node("Ai").set_physics_process(false)
	enemy.global_position = floor_top + Vector3(x, y, z)
	enemy.velocity = Vector3.ZERO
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

func read_bestiary_hp() -> String:
	var hp_label = ui.find_child("BestiaryStatHPValue", true, false)
	return str(hp_label.text) if hp_label != null else ""

func run() -> void:
	await setup_world()
	await clear_combat()

	for i in range(LINEUP.size()):
		var x := -8.2 + i * 2.05
		await spawn_air(str(LINEUP[i]), x, 2.6, 1.0)

	# Fire one authentic Projectile 55 through a temporary hidden Hornet.
	scene.SpawnManager.SpawnMinion("Hornet", floor_top + Vector3(-1.7, 3.4, -1.0))
	await process_frame
	var caster = find_enemy("Hornet")
	if caster != null:
		caster.set_physics_process(false)
		caster.global_position = floor_top + Vector3(-1.7, 3.4, -1.0)
		player.global_position = caster.global_position + Vector3(3.0, -0.8, 0.0)
		caster.ResetAi005BeeStateForTest()
		caster.SetAi005BeeStateForTest(0.0, 129.6, Vector3(2.0, 0.0, 0.0), 1)
		caster.AdvanceAi005BeesForTest(1)
		caster.queue_free()
	for node in get_nodes_in_group("boss_projectile"):
		if is_instance_valid(node) and str(node.SpriteName) == "Projectile_55":
			node.set_physics_process(false)
			node.Velocity = Vector3.ZERO
			node.global_position = floor_top + Vector3(1.0, 3.35, -1.0)
	player.global_position = floor_top + Vector3(18.0, 0.93, 18.0)
	await create_timer(0.3).timeout
	await shot("01_hornets_moss_hornet_bees_and_stinger")
	await clear_combat()

	unlock_all_bestiary()
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	var book = ui.find_child("BestiaryButton", true, false)
	if book != null:
		book.emit_signal("pressed")
	await process_frame
	await process_frame
	await pick_bestiary_entry("Hornet", "Entry_Hornet")
	await shot("02_bestiary_hornet")
	var hornet_hp := read_bestiary_hp()
	await pick_bestiary_entry("Moss Hornet", "Entry_MossHornet")
	await shot("03_bestiary_moss_hornet")
	var moss_hp := read_bestiary_hp()
	await pick_bestiary_entry("Bee", "Entry_Bee")
	await shot("04_bestiary_bee")
	var bee_hp := read_bestiary_hp()

	var entries := ui.find_children("Entry_*", "", true, false).size()
	print("AI005 bees showcase complete: entries=%d hornet=%s moss=%s bee=%s" % [
		entries, hornet_hp, moss_hp, bee_hp])
	scene.queue_free()
	await create_timer(0.3).timeout
	quit(0)
