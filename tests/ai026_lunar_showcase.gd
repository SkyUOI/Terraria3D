extends SceneTree

# Rendered Vulkan 3-resolution showcase for NPC-AI026-LUNAR-VARIANTS:
# 01: Twinkle (NPC 410) + Evolution Beast (NPC 423) with authentic Projectile
#     538 shards and Projectile 575 orb in flight on a voxel arena.
# 02: Bestiary UI search Twinkle (NPC 410 / 200 HP / native sprite).
# 03: Bestiary UI search Evolution Beast (NPC 423 / 850 HP / native sprite).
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
	player.global_position = floor_top + Vector3(3.0, 0.93, 2.0)
	player.velocity = Vector3.ZERO
	player.visible = false

	fill = OmniLight3D.new()
	fill.light_color = Color(0.82, 0.86, 1.0)
	fill.light_energy = 3.2
	fill.omni_range = 32.0
	fill.shadow_enabled = false
	scene.add_child(fill)
	fill.global_position = floor_top + Vector3(0.0, 6.0, -2.0)
	cam.global_position = floor_top + Vector3(0.0, 3.4, -10.2)
	cam.look_at(floor_top + Vector3(0.0, 1.25, 0.0), Vector3.UP)
	await create_timer(2.5).timeout
	for _i in range(20):
		await process_frame

func _find_lunar(type_id: String) -> Node:
	for node in get_nodes_in_group("lunar_enemy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.TypeId) == type_id:
			return node
	return null

func _find_projectiles(sprite_name: String) -> Array:
	var result := []
	for node in get_nodes_in_group("boss_projectile"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.SpriteName) == sprite_name:
			result.append(node)
	return result

func clear_combat() -> void:
	for group in ["lunar_enemy", "boss_projectile"]:
		for node in get_nodes_in_group(group):
			if is_instance_valid(node):
				node.queue_free()
	await process_frame
	await process_frame
	await physics_frame

func spawn_lunar_ground(type_id: String, pillar: String, x: float, z: float) -> Node:
	var enemy = scene.SpawnManager.SpawnLunarEnemy(type_id, floor_top + Vector3(x, 2.0, z), pillar)
	if enemy == null:
		push_error("Failed to spawn showcase lunar enemy " + type_id)
		return null
	enemy.set_physics_process(false)
	var sprite = enemy.get_node_or_null("Hd2dSprite")
	var bottom = float(sprite.BottomOffsetY) if sprite != null else -0.35
	enemy.global_position = Vector3(floor_top.x + x, floor_top.y - bottom, floor_top.z + z)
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

func run() -> void:
	await setup_world()
	await clear_combat()

	# Visible ground variants.
	var twinkle = spawn_lunar_ground("StardustTwinkle", "StardustPillar", -2.4, 0.2)
	var beast = spawn_lunar_ground("NebulaBeast", "NebulaPillar", 2.3, 0.2)
	var twinkle_floor_pos: Vector3 = twinkle.global_position if twinkle != null else floor_top
	var beast_floor_pos: Vector3 = beast.global_position if beast != null else floor_top

	# Hidden Twinkle at ai[1] 239 fires three authentic Projectile 538 shards.
	var caster = scene.SpawnManager.SpawnLunarEnemy(
		"StardustTwinkle", floor_top + Vector3(-1.4, 3.0, 1.0), "StardustPillar")
	if caster != null:
		caster.set_physics_process(false)
		caster.ResetLunarAi026StateForTest(Vector3(1.0, 0.0, 0.0), Vector3.ZERO)
		caster.SetLunarAi026StateForTest(0.0, 239.0, 0.0, 0.0, Vector3.ZERO, Vector3(1.0, 0.0, 0.0))
		caster.AdvanceLunarAi026ForTest(1)
	var shard_positions := [
		Vector3(-1.8, 2.9, 0.6), Vector3(-1.1, 2.35, 0.9), Vector3(-2.45, 2.25, 0.5),
	]
	var shards := _find_projectiles("Projectile_538")
	for i in range(shards.size()):
		var shard = shards[i]
		shard.set_physics_process(false)
		shard.Velocity = Vector3.ZERO
		shard.global_position = floor_top + shard_positions[i % shard_positions.size()]
		var shard_sprite = shard.get_node_or_null("HazardSprite")
		if shard_sprite != null:
			shard_sprite.scale = Vector3(0.52, 0.52, 0.52)

	# Evolution Beast at charge tick 29 fires one authentic Projectile 575 orb.
	if beast != null:
		beast.global_position = beast_floor_pos
		player.global_position = beast.global_position + Vector3(3.0, 0.0, 0.0)
		beast.ResetLunarAi026StateForTest(Vector3(1.0, 0.0, 0.0), Vector3.ZERO)
		beast.SetLunarAi026StateForTest(0.0, 29.0, 1.0, 0.0, Vector3(4.0, 0.0, 0.0), Vector3(1.0, 0.0, 0.0))
		beast.AdvanceLunarAi026ForTest(1)
		var orbs := _find_projectiles("Projectile_575")
		if orbs.size() > 0:
			var orb = orbs[0]
			orb.set_physics_process(false)
			orb.Velocity = Vector3.ZERO
			orb.global_position = floor_top + Vector3(1.15, 2.05, 0.8)
		beast.set_physics_process(false)
		beast.velocity = Vector3.ZERO
		if twinkle != null:
			twinkle.global_position = twinkle_floor_pos
		beast.global_position = beast_floor_pos
	player.global_position = floor_top + Vector3(18.0, 0.93, 18.0)

	await create_timer(0.3).timeout
	await shot("01_twinkle_evolution_beast_and_projectiles")
	await clear_combat()

	# Bestiary UI comparisons.
	unlock_all_bestiary()
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	var book = ui.find_child("BestiaryButton", true, false)
	if book != null:
		book.emit_signal("pressed")
	await process_frame
	await process_frame
	await pick_bestiary_entry("Twinkle", "Entry_StardustTwinkle")
	await shot("02_bestiary_twinkle")
	var twinkle_hp := ""
	var twinkle_drops := 0
	var hp_label = ui.find_child("BestiaryStatHPValue", true, false)
	if hp_label != null:
		twinkle_hp = str(hp_label.text)
	var drop_list = ui.find_child("BestiaryDropList", true, false)
	if drop_list != null:
		twinkle_drops = drop_list.get_child_count()

	await pick_bestiary_entry("Evolution Beast", "Entry_NebulaBeast")
	await shot("03_bestiary_evolution_beast")
	var beast_hp := ""
	var beast_drops := 0
	hp_label = ui.find_child("BestiaryStatHPValue", true, false)
	if hp_label != null:
		beast_hp = str(hp_label.text)
	drop_list = ui.find_child("BestiaryDropList", true, false)
	if drop_list != null:
		beast_drops = drop_list.get_child_count()

	var entries := ui.find_children("Entry_*", "", true, false).size()
	print("AI026 lunar showcase complete: entries=%d twinkle=%s/%d beast=%s/%d" % [
		entries, twinkle_hp, twinkle_drops, beast_hp, beast_drops])
	scene.queue_free()
	await create_timer(0.3).timeout
	quit(0)
