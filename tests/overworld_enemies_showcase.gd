extends SceneTree

# Rendered Vulkan showcase for the 32-enemy Overworld/Underground batch:
# 01: Surface biome lineup using authentic HD-2D vanilla NPC sprites
#     (Desert, Jungle, Snow, Corruption, Crimson, Hallow, Forest scout).
# 02: Cavern / Underworld / Snow cavern / Jungle cavern lineup.
# 03: Bestiary UI with Snow Flinx selected: vanilla NPC_185 icon frame,
#     unlocked HP/Attack/Defense/Knockback stats and Flinx Fur / Compass drops.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var ui: Control
var cam: Camera3D
var floor_top := Vector3.ZERO
var fill: OmniLight3D

const SURFACE_LINEUP := [
	"GoblinScout", "Antlion", "Vulture", "ManEater", "Snatcher", "JungleBat", "IceSlime", "SnowFlinx",
	"Wolf", "Corruptor", "Clinger", "Herpling", "FaceMonster", "FloatyGross", "Crimslime", "RainbowSlime",
]

const UNDERGROUND_LINEUP := [
	"MotherSlime", "AngryBones", "DarkCaster", "CursedSkull", "SkeletonArcher", "LavaSlime", "Hellbat", "Demon",
	"VoodooDemon", "SpikedJungleSlime", "SpikedIceSlime", "IceBat", "BloodCrawler", "ArmoredViking", "IcyMerman", "ToxicSludge",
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
	cam.fov = 58.0
	cam.near = 0.05
	root.add_child(cam)
	cam.current = true

	# Carve a clean flat snow stage above the spawn terrain so every sprite
	# is readable against a neutral background (same setup as Bestiary UI showcase).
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
	tool.value = int(scene.GetBlockModel("Snow"))
	tool.do_box(Vector3i(floor_x - 42, floor_y - 3, floor_z - 28), Vector3i(floor_x + 42, floor_y, floor_z + 28))
	tool.value = 0
	tool.do_box(Vector3i(floor_x - 42, floor_y + 1, floor_z - 28), Vector3i(floor_x + 42, floor_y + 24, floor_z + 28))
	await create_timer(2.5).timeout
	for _i in range(24):
		await process_frame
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
	cam.global_position = floor_top + Vector3(0.0, 5.2, -15.0)
	cam.look_at(floor_top + Vector3(0.0, 1.6, 2.0), Vector3.UP)

	# Skip fade-in / sky settling like the other rendered showcases.
	await create_timer(2.5).timeout
	for _i in range(20):
		await process_frame

func clear_spawned_enemies() -> void:
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	await process_frame
	await process_frame

func spawn_lineup(ids: Array, row_back_z: float = 4.5, fly_lift: float = 0.65) -> void:
	for i in range(ids.size()):
		var row := i >> 3
		var col := i & 7
		var type_id := str(ids[i])
		var x := -7.9 + col * 2.25 - (1.1 if row == 1 else 0.0)
		var z := row_back_z if row == 1 else -1.5
		scene.SpawnManager.SpawnMinion(type_id, floor_top + Vector3(x, 4.0, z))
		await process_frame
		var enemy: Node = null
		for node in get_nodes_in_group("enemy"):
			if is_instance_valid(node) and str(node.TypeId) == type_id:
				enemy = node
				break
		if enemy == null:
			push_error("Failed to spawn showcase enemy " + type_id)
			continue
		if enemy.has_node("Ai"):
			enemy.get_node("Ai").set_physics_process(false)
		enemy.set_physics_process(false)
		var sprite = enemy.get_node("Hd2dSprite")
		var lift := fly_lift if bool(enemy.IsFlying) else 0.0
		var root_y := floor_top.y - float(sprite.BottomOffsetY) + lift
		enemy.global_position = Vector3(floor_top.x + x, root_y, floor_top.z + z)
		enemy.velocity = Vector3.ZERO

func run() -> void:
	await setup_world()

	# 01. Surface biome enemies (two rows of eight).
	await spawn_lineup(SURFACE_LINEUP)
	await create_timer(0.4).timeout
	await shot("01_surface_biome_enemies")

	# 02. Cavern / Underground / Snow cavern / Jungle cavern lineup.
	await clear_spawned_enemies()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.visible = false
	fill.light_color = Color(1.0, 0.72, 0.52)
	fill.light_energy = 3.8
	await spawn_lineup(UNDERGROUND_LINEUP)
	await create_timer(0.4).timeout
	await shot("02_cavern_underworld_enemies")

	# 03. Bestiary UI: unlock every entry, search Snow Flinx and inspect drops/stats.
	await clear_spawned_enemies()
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
	var book := ui.find_child("BestiaryButton", true, false)
	if book != null:
		book.emit_signal("pressed")
	await process_frame
	await process_frame
	var search = ui.find_child("BestiarySearch", true, false)
	if search != null:
		search.text = "SnowFlinx"
		search.emit_signal("text_changed", "SnowFlinx")
	await process_frame
	await process_frame
	var entry = ui.find_child("Entry_SnowFlinx", true, false)
	if entry != null:
		entry.emit_signal("pressed")
	await process_frame
	await process_frame
	await shot("03_bestiary_snow_flinx")

	print("Overworld enemies showcase complete: surface=%d underground=%d entries=%d snow_flinx_hp=%s drops=%d" % [
		SURFACE_LINEUP.size(), UNDERGROUND_LINEUP.size(),
		ui.find_children("Entry_*", "", true, false).size(),
		str((ui.find_child("BestiaryStatHPValue", true, false) as Label).text),
		(ui.find_child("BestiaryDropList", true, false) as Node).get_child_count()])
	scene.queue_free()
	await create_timer(0.3).timeout
	quit(0)
