extends SceneTree

# Rendered Vulkan showcase for NOT-THE-BEES-BEE-LARVA-SUMMON:
# 01: Not the Bees HiveBiome interior showing the generated Larva (Tile 231 cutout,
#     Tiles_231 frame art) resting on the HoneyPlatform.
# 02: After breaking the Larva with a CopperPickaxe, Queen Bee has spawned and the
#     boss health bar is visible.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control
var terrain: VoxelTerrain
var free_cam: Camera3D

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

func _write_world_file() -> void:
	var wld_path := ProjectSettings.globalize_path("user://Worlds/Test.wld")
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var f := FileAccess.open(wld_path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": "Test",
		"Seed": 2026,
		"WorldSize": "Medium",
		"Difficulty": "Classic",
		"WorldEvil": "Corruption",
		"DrunkWorld": false,
		"GetGoodWorld": false,
		"RemixWorld": false,
		"NotTheBeesWorld": true,
		"CreatedAt": "2026-01-01",
	}))
	f.close()

func _queen_bee() -> Node:
	for node in get_nodes_in_group("boss"):
		if is_instance_valid(node) and str(node.TypeId) == "QueenBee" and not bool(node.IsDead):
			return node
	return null

func run() -> void:
	_write_world_file()
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	world = load("res://src/main.tscn").instantiate()
	var viewer = world.get_node("Player/VoxelViewer")
	viewer.view_distance = 30
	viewer.view_distance_vertical_ratio = 0.65
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	terrain = world.get_node("Terrarin")
	for _i in range(1200):
		await physics_frame
		if player.is_on_floor():
			break
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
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
	world.SetWorldDifficulty("Classic")
	ui.visible = false
	await create_timer(0.8).timeout
	await process_frame

	var cx := -74
	var cz := -40
	var cy := int(world.HiveCenterY)
	var larva_pos := Vector3i(cx + 4, cy + 2, cz)
	player.set_physics_process(false)
	player.global_position = terrain.to_global(Vector3(larva_pos.x - 1.2, larva_pos.y + 1.0, larva_pos.z - 1.2))
	if free_cam == null:
		free_cam = Camera3D.new()
		free_cam.fov = 66.0
		free_cam.near = 0.05
		root.add_child(free_cam)
	free_cam.current = true
	free_cam.fov = 62.0
	free_cam.global_position = terrain.to_global(Vector3(cx + 5.2, cy + 2.8, cz + 4.6))
	free_cam.look_at(terrain.to_global(Vector3(larva_pos.x + 0.5, larva_pos.y + 0.2, larva_pos.z + 0.5)), Vector3.UP)
	for _i in range(240):
		await physics_frame
	world.Lighting.RebuildNow()
	var lamp := OmniLight3D.new()
	lamp.light_energy = 2.0
	lamp.omni_range = 10.0
	lamp.light_color = Color(1.0, 0.86, 0.68)
	root.add_child(lamp)
	lamp.global_position = terrain.to_global(Vector3(cx + 3.0, cy + 4.0, cz + 2.0))
	for _i in range(10):
		await physics_frame
	var larva_before := str(world.GetVoxelBlockId(larva_pos))
	await shot("01_not_the_bees_hive_larva")

	var broke: bool = bool(player.HitVoxelWithTool(larva_pos, "CopperPickaxe"))
	for _i in range(20):
		await physics_frame
	var boss := _queen_bee()
	var boss_spawned := boss != null
	if boss_spawned:
		free_cam.global_position = terrain.to_global(Vector3(cx + 12.0, cy + 8.0, cz + 14.0))
		free_cam.look_at(boss.global_position, Vector3.UP)
		ui.visible = true
		for _i in range(20):
			await physics_frame
	await shot("02_not_the_bees_larva_queen_bee")
	var removed := str(world.GetVoxelBlockId(larva_pos)) == "Air"
	var ok: bool = larva_before == "Larva" and broke and removed and boss_spawned
	print("Not the Bees Bee Larva showcase complete: ok=%s larvaBefore=%s broke=%s removed=%s queenBee=%s size=%s" % [
		str(ok), larva_before, str(broke), str(removed), str(boss_spawned), str(root.size)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
