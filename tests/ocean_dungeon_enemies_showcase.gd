extends SceneTree

# Rendered Vulkan showcase for the Ocean / Dungeon / Mummy / Underworld enemy batch:
# 01: Ocean and evil-biome critter lineup (6 ocean enemies + 6 Corrupt/Crimson critters).
# 02: Normal + Hardmode Dungeon roster (16 Armored Bones, casters, slimes and spirits).
# 03: Mummy, Cavern and Underworld roster (13 enemies).
# 04: Bestiary UI search "Dungeon Spirit": vanilla NPC_288 icon, stats and Ectoplasm drop.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var ui: Control
var cam: Camera3D
var floor_top := Vector3.ZERO
var fill: OmniLight3D

const LINEUP_OCEAN := [
	"PinkJellyfish", "GreenJellyfish", "AnglerFish", "SeaSnail", "Squid", "FlyingFish",
	"CorruptBunny", "CorruptGoldfish", "CorruptPenguin",
	"CrimsonBunny", "CrimsonGoldfish", "CrimsonPenguin",
]

const LINEUP_DUNGEON := [
	"DungeonSlime", "AngryBonesBig", "AngryBonesBigMuscle", "AngryBonesBigHelmet",
	"RustyArmoredBonesAxe", "RustyArmoredBonesFlail", "RustyArmoredBonesSword",
	"RustyArmoredBonesSwordNoArmor", "BlueArmoredBones", "BlueArmoredBonesMace",
	"HellArmoredBones", "HellArmoredBonesSpikeShield", "DiabolistRed", "DiabolistWhite",
	"BoneLee", "DungeonSpirit",
]

const LINEUP_CAVERN := [
	"Mummy", "DarkMummy", "LightMummy", "UndeadMiner", "DoctorBones", "GiantBat", "Lavabat",
	"RedDevil", "VampireBat", "AngryTrapper", "BlackRecluse", "PossessedArmor", "ZombieRaincoat",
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

	await create_timer(2.5).timeout
	for _i in range(20):
		await process_frame

func clear_spawned_enemies() -> void:
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	await process_frame
	await process_frame

func spawn_enemy_at(type_id: String, x: float, z: float, fly_lift: float) -> void:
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
	if enemy.has_node("Ai"):
		enemy.get_node("Ai").set_physics_process(false)
	enemy.set_physics_process(false)
	var sprite = enemy.get_node("Hd2dSprite")
	var lift := fly_lift if bool(enemy.IsFlying) else 0.0
	var root_y := floor_top.y - float(sprite.BottomOffsetY) + lift
	enemy.global_position = Vector3(floor_top.x + x, root_y, floor_top.z + z)
	enemy.velocity = Vector3.ZERO

func spawn_lineup(ids: Array, columns: int = 8, wait: float = 0.05) -> void:
	var spacing := 2.25 if columns >= 8 else 2.6
	var width := (columns - 1) * spacing
	for i in range(ids.size()):
		var row := i / columns
		var col := i % columns
		var x := -width * 0.5 + col * spacing - (spacing * 0.5 if row == 1 else 0.0)
		var z := 4.5 if row == 1 else -1.5
		await spawn_enemy_at(str(ids[i]), x, z, 0.65)
		if wait > 0.0:
			await create_timer(wait).timeout

func run() -> void:
	await setup_world()

	# 01: Ocean & Corrupt/Crimson critters (12).
	fill.light_color = Color(0.72, 0.9, 1.0)
	await spawn_lineup(LINEUP_OCEAN, 6)
	await create_timer(0.4).timeout
	await shot("01_ocean_and_critter_lineup")

	# 02: Dungeon roster (16).
	await clear_spawned_enemies()
	fill.light_color = Color(0.8, 0.86, 1.0)
	await spawn_lineup(LINEUP_DUNGEON, 8)
	await create_timer(0.4).timeout
	await shot("02_dungeon_roster")

	# 03: Mummy / Cavern / Underworld (13).
	await clear_spawned_enemies()
	fill.light_color = Color(1.0, 0.75, 0.55)
	await spawn_lineup(LINEUP_CAVERN, 7)
	await create_timer(0.4).timeout
	await shot("03_mummy_cavern_underworld_roster")

	# 04: Bestiary Dungeon Spirit detail with Ectoplasm drop.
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
	var book = ui.find_child("BestiaryButton", true, false)
	if book != null:
		book.emit_signal("pressed")
	await process_frame
	await process_frame
	var search = ui.find_child("BestiarySearch", true, false)
	if search != null:
		search.text = "Dungeon Spirit"
		search.emit_signal("text_changed", "Dungeon Spirit")
	await process_frame
	await process_frame
	var entry = ui.find_child("Entry_DungeonSpirit", true, false)
	if entry != null:
		entry.emit_signal("pressed")
	await process_frame
	await process_frame
	await shot("04_bestiary_dungeon_spirit")

	print("Ocean dungeon enemies showcase complete: ocean=%d dungeon=%d cavern=%d entries=%d spirit_hp=%s drops=%d" % [
		LINEUP_OCEAN.size(), LINEUP_DUNGEON.size(), LINEUP_CAVERN.size(),
		ui.find_children("Entry_*", "", true, false).size(),
		str((ui.find_child("BestiaryStatHPValue", true, false) as Label).text),
		(ui.find_child("BestiaryDropList", true, false) as Node).get_child_count()])
	scene.queue_free()
	await create_timer(0.3).timeout
	quit(0)
