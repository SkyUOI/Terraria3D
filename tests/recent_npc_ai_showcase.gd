extends SceneTree

# Rendered Vulkan 3-resolution showcase for the recent NPC AI parity batch:
# 01: WaterBoltMimic/Piranha/Shark/Arapaima/GraniteFlyer + five wall-form creepers.
# 02: ShadowFlameApparition/AncientCultistSquidhead/SandShark variants/SolarGoop
#     + StardustCellSmall/StardustFlowInvader/NebulaBrain.
# 03: Bestiary UI search Granite Elemental (NPC_483 / 40 HP / native sprite).
# 04: Bestiary UI search Water Bolt Mimic (NPC_694 / 60 HP / native sprite).
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var ui: Control
var cam: Camera3D
var floor_top := Vector3.ZERO
var fill: OmniLight3D

const LINEUP_1 := [
	"WaterBoltMimic", "Piranha", "Shark", "Arapaima", "GraniteFlyer",
	"WallCreeperWall", "JungleCreeperWall", "BlackRecluseWall", "BloodCrawlerWall",
	"DesertScorpionWall",
]

const LINEUP_2 := [
	"ShadowFlameApparition", "AncientCultistSquidhead", "SandShark", "SandsharkCorrupt",
	"SandsharkCrimson", "SandsharkHallow", "SolarGoop", "StardustCellSmall",
	"StardustFlowInvader", "NebulaBrain",
]

const LUNAR_TYPES := {
	"StardustCellSmall": "StardustPillar",
	"StardustFlowInvader": "StardustPillar",
	"NebulaBrain": "NebulaPillar",
}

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
	player.global_position = floor_top + Vector3(0.0, 0.93, 24.0)
	player.velocity = Vector3.ZERO
	player.visible = false

	fill = OmniLight3D.new()
	fill.light_color = Color(1.0, 0.94, 0.9)
	fill.light_energy = 3.2
	fill.omni_range = 36.0
	fill.shadow_enabled = false
	scene.add_child(fill)
	fill.global_position = floor_top + Vector3(0.0, 7.0, -3.0)
	cam.global_position = floor_top + Vector3(0.0, 4.1, -12.5)
	cam.look_at(floor_top + Vector3(0.0, 1.25, 1.8), Vector3.UP)
	await create_timer(2.5).timeout
	for _i in range(20):
		await process_frame

func clear_spawned_enemies() -> void:
	for group in ["enemy", "lunar_enemy", "boss_projectile"]:
		for node in get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await process_frame
	await process_frame
	await physics_frame

func _find_group_enemy(type_id: String) -> Node:
	for group in ["enemy", "lunar_enemy"]:
		for node in get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
				return node
	return null

func spawn_enemy_at(type_id: String, x: float, z: float, fly_lift: float) -> void:
	var enemy: Node = null
	if LUNAR_TYPES.has(type_id):
		enemy = scene.SpawnManager.SpawnLunarEnemy(type_id, floor_top + Vector3(x, 4.0, z), str(LUNAR_TYPES[type_id]))
	else:
		scene.SpawnManager.SpawnMinion(type_id, floor_top + Vector3(x, 4.0, z))
		enemy = _find_group_enemy(type_id)
		if enemy == null:
			for _i in range(6):
				await process_frame
				enemy = _find_group_enemy(type_id)
				if enemy != null:
					break
	if enemy == null:
		push_error("Failed to spawn showcase enemy " + type_id)
		return
	enemy.set_physics_process(false)
	if enemy.has_node("Ai"):
		enemy.get_node("Ai").set_physics_process(false)
	var sprite = enemy.get_node_or_null("Hd2dSprite")
	var bottom = float(sprite.BottomOffsetY) if sprite != null else -0.5
	var lift = fly_lift if bool(enemy.IsFlying) else 0.0
	enemy.global_position = Vector3(floor_top.x + x, floor_top.y - bottom + lift, floor_top.z + z)
	enemy.velocity = Vector3.ZERO

func spawn_lineup(ids: Array, columns: int = 5, spacing: float = 2.6) -> void:
	var width := (columns - 1) * spacing
	for i in range(ids.size()):
		var row := i / columns
		var col := i % columns
		var x := -width * 0.5 + col * spacing - (spacing * 0.5 if row == 1 else 0.0)
		var z := 4.2 if row == 1 else -0.8
		await spawn_enemy_at(str(ids[i]), x, z, 0.55)
		await process_frame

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

func run() -> void:
	await setup_world()

	# 01: Water/fish + Granite Elemental + five wall-form creepers.
	fill.light_color = Color(0.68, 0.84, 1.0)
	await spawn_lineup(LINEUP_1, 5, 2.9)
	await create_timer(0.4).timeout
	await shot("01_water_fish_granite_and_wall_creepers")
	await clear_spawned_enemies()

	# 02: Shadowflame/Ancient Vision + Sand Sharks + Solar Goop + lunar variants.
	fill.light_color = Color(0.9, 0.78, 1.0)
	await spawn_lineup(LINEUP_2, 5, 2.9)
	await create_timer(0.4).timeout
	await shot("02_shadow_sand_sharks_goop_and_lunar_variants")
	await clear_spawned_enemies()

	# 03-04: Bestiary UI comparisons for Granite Elemental and Water Bolt Mimic.
	unlock_all_bestiary()
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	var book = ui.find_child("BestiaryButton", true, false)
	if book != null:
		book.emit_signal("pressed")
	await process_frame
	await process_frame
	await pick_bestiary_entry("Granite", "Entry_GraniteFlyer")
	await shot("03_bestiary_granite_elemental")
	var granite_hp := ""
	var granite_drops := 0
	var hp_label = ui.find_child("BestiaryStatHPValue", true, false)
	if hp_label != null:
		granite_hp = str(hp_label.text)
	var drop_list = ui.find_child("BestiaryDropList", true, false)
	if drop_list != null:
		granite_drops = drop_list.get_child_count()

	await pick_bestiary_entry("Water Bolt", "Entry_WaterBoltMimic")
	await shot("04_bestiary_water_bolt_mimic")
	var water_hp := ""
	var water_drops := 0
	hp_label = ui.find_child("BestiaryStatHPValue", true, false)
	if hp_label != null:
		water_hp = str(hp_label.text)
	drop_list = ui.find_child("BestiaryDropList", true, false)
	if drop_list != null:
		water_drops = drop_list.get_child_count()

	var entries := ui.find_children("Entry_*", "", true, false).size()
	print("Recent NPC AI showcase complete: lineup1=%d lineup2=%d entries=%d granite=%s/%d waterbolt=%s/%d" % [
		LINEUP_1.size(), LINEUP_2.size(), entries, granite_hp, granite_drops, water_hp, water_drops])
	scene.queue_free()
	await create_timer(0.3).timeout
	quit(0)
