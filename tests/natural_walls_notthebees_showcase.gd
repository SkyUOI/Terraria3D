extends SceneTree

# Rendered Vulkan showcase for NATURAL-WALL-STREAMING-NOTTHEBEES-REMNIX:
# In a Not the Bees world, streamed natural walls preserve MudWallUnsafe (15) and
# JungleWallUnsafe (64), while converted MushroomGrass and HiveBlock faces resolve to
# project HiveWall (108, identical vanilla HiveUnsafe 86 / Wall_86 sheet -> Wall_108.png).

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var terrain: VoxelTerrain
var free_cam: Camera3D
var lamp: OmniLight3D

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

func _build_patch() -> Dictionary:
	var tool = world.Terrain.get_voxel_tool()
	tool.value = 0
	tool.do_box(Vector3i(1, 22, 3), Vector3i(14, 27, 11))
	var cells := {
		"Mud": [Vector3i(3, 23, 6), Vector3i(3, 24, 6), Vector3i(3, 25, 6)],
		"JungleGrass": [Vector3i(6, 23, 6), Vector3i(6, 24, 6), Vector3i(6, 25, 6)],
		"MushroomGrass": [Vector3i(9, 23, 6), Vector3i(9, 24, 6), Vector3i(9, 25, 6)],
		"HiveBlock": [Vector3i(12, 23, 6), Vector3i(12, 24, 6), Vector3i(12, 25, 6)],
	}
	for block_id in cells:
		tool.value = int(world.GetBlockModel(str(block_id)))
		for cell in cells[block_id]:
			tool.do_box(cell, cell)
	return cells

func _count_walls() -> Dictionary:
	var counts := {}
	for z in range(3, 12):
		for y in range(22, 28):
			for x in range(1, 15):
				var solid := Vector3i(x, y, z)
				for normal in [Vector3i.LEFT, Vector3i.RIGHT, Vector3i.UP, Vector3i.DOWN, Vector3i.BACK, Vector3i.FORWARD]:
					if not bool(world.Walls.HasWall(solid, normal)):
						continue
					var wall_id := str(world.Walls.GetWallId(solid, normal))
					counts[wall_id] = int(counts.get(wall_id, 0)) + 1
	return counts

func run() -> void:
	_write_world_file()
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	world = load("res://src/main.tscn").instantiate()
	var viewer = world.get_node("Player/VoxelViewer")
	viewer.view_distance = 24
	viewer.view_distance_vertical_ratio = 0.7
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	terrain = world.Terrain
	for _i in range(1200):
		await physics_frame
		if player.is_on_floor():
			break
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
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
	var ui = world.get_node_or_null("MainGameUI")
	if ui != null:
		ui.visible = false
	await create_timer(0.5).timeout
	await process_frame

	_build_patch()
	await process_frame
	await process_frame
	var placed := int(world.SeedNaturalJungleWallChunkForTest(0, 1, 0))
	var counts := _count_walls()
	if free_cam == null:
		free_cam = Camera3D.new()
		free_cam.fov = 78.0
		free_cam.near = 0.05
		root.add_child(free_cam)
	free_cam.current = true
	free_cam.global_position = terrain.to_global(Vector3(7.5, 25.0, 10.2))
	free_cam.look_at(terrain.to_global(Vector3(7.5, 24.0, 6.0)), Vector3.UP)
	if lamp == null:
		lamp = OmniLight3D.new()
		lamp.light_energy = 5.0
		lamp.omni_range = 15.0
		lamp.light_color = Color(1.0, 0.94, 0.84)
		root.add_child(lamp)
	lamp.global_position = terrain.to_global(Vector3(7.5, 25.5, 9.0))
	for _i in range(120):
		await physics_frame
	world.Lighting.RebuildNow()
	for _i in range(25):
		await physics_frame
	await shot("01_natural_walls_notthebees_hive_mud_jungle")

	var ok: bool = placed >= 56 \
		and int(counts.get("MudWallUnsafe", 0)) >= 14 \
		and int(counts.get("JungleWallUnsafe", 0)) >= 14 \
		and int(counts.get("HiveWall", 0)) >= 28 \
		and int(counts.get("MushroomWallUnsafe", 0)) == 0
	print("Not the Bees natural wall streaming showcase complete: ok=%s placed=%d counts=%s size=%s" % [
		str(ok), placed, str(counts), str(root.size)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
