extends SceneTree

# Rendered Vulkan showcase for NOT-THE-BEES-DUNGEON-DEEP-ORANGE-PAINT:
# Inside the Not the Bees Dungeon colonnade showing Dungeon/Cracked bricks
# painted with vanilla NotTheBees color 14 (DeepOrangePaint).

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

func run() -> void:
	_write_world_file()
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	world = load("res://src/main.tscn").instantiate()
	var viewer = world.get_node("Player/VoxelViewer")
	viewer.view_distance = 24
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
	player.set_physics_process(false)
	player.visible = false
	world.SetWorldDifficulty("Classic")
	ui.visible = false
	await create_timer(0.8).timeout
	await process_frame

	var top := int(world.DungeonTopY)
	var cx := 118
	var cz := -26
	player.global_position = terrain.to_global(Vector3(cx, top + 4, cz))
	if free_cam == null:
		free_cam = Camera3D.new()
		free_cam.fov = 74.0
		free_cam.near = 0.05
		root.add_child(free_cam)
	free_cam.current = true
	free_cam.global_position = terrain.to_global(Vector3(cx + 3.2, top + 4.8, cz + 3.2))
	free_cam.look_at(terrain.to_global(Vector3(cx - 2.5, top + 3.2, cz - 2.5)), Vector3.UP)
	for _i in range(240):
		await physics_frame
	world.Lighting.RebuildNow()
	for _i in range(25):
		await physics_frame
	await shot("01_not_the_bees_dungeon_deep_orange_paint")

	var sample := Vector3i(cx + 5, top + 3, cz)
	var paint := int(player.BlockPaintColorForTest(sample))
	var ok: bool = bool(world.NotTheBeesDungeonPaintSeededForTest) \
		and int(world.NotTheBeesDungeonPaintColorForTest) == 14 \
		and paint == 14
	print("Not the Bees dungeon paint showcase complete: ok=%s seeded=%s color=%d samplePaint=%d size=%s" % [
		str(ok), str(world.NotTheBeesDungeonPaintSeededForTest),
		int(world.NotTheBeesDungeonPaintColorForTest), paint, str(root.size)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
