extends SceneTree

# Rendered Vulkan showcase for NOT-THE-BEES-REMIX-COMBINATION-TERRAIN:
# 01: Remix+Not the Bees central relocated surface band converted to
#     JungleGrass/Mud/HiveBlock.
# 02: Remix outer 1/7 evil strip preserved as FinishRemixWorld Ebonstone/CorruptGrass.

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
		"RemixWorld": true,
		"NotTheBeesWorld": true,
		"CreatedAt": "2026-01-01",
	}))
	f.close()

func _look_at_site(local_cam: Vector3, local_target: Vector3, wait_frames: int = 200) -> void:
	player.global_position = terrain.to_global(local_target + Vector3(0, 1.5, 0))
	if free_cam == null:
		free_cam = Camera3D.new()
		free_cam.fov = 66.0
		free_cam.near = 0.05
		root.add_child(free_cam)
	free_cam.current = true
	free_cam.global_position = terrain.to_global(local_cam)
	free_cam.look_at(terrain.to_global(local_target), Vector3.UP)
	for _i in range(wait_frames):
		await physics_frame
	world.Lighting.RebuildNow()
	for _i in range(25):
		await physics_frame

func _counts(origin: Vector3i, size: Vector3i) -> Dictionary:
	var buf := VoxelBuffer.new()
	buf.create(size.x, size.y, size.z)
	terrain.generator.generate_block(buf, origin, 0)
	var progress = world.get_node("WorldProgress")
	var counts := {}
	for z in size.z:
		for x in size.x:
			for y in size.y:
				var m := int(buf.get_voxel(x, y, z, 0))
				if m == 0:
					continue
				var id := str(progress.GetBlockIdForModel(m))
				counts[id] = int(counts.get(id, 0)) + 1
	return counts

func run() -> void:
	_write_world_file()
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	world = load("res://src/main.tscn").instantiate()
	var viewer = world.get_node("Player/VoxelViewer")
	viewer.view_distance = 40
	viewer.view_distance_vertical_ratio = 0.5
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	terrain = world.get_node("Terrarin")
	var progress = world.get_node("WorldProgress")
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

	var central_surface := int(progress.GetSurfaceHeightAt(30, 30)) - 220
	var central_ground := _counts(Vector3i(20, central_surface - 6, 20), Vector3i(21, 11, 21))
	var central_under := _counts(Vector3i(20, int(progress.GetSurfaceHeightAt(30, 30)) - 300, 20), Vector3i(21, 75, 21))
	var outer_normal := int(progress.GetSurfaceHeightAt(138, 0))
	var outer_counts := _counts(Vector3i(132, outer_normal - 300, -20), Vector3i(12, 75, 41))
	var central_ok: bool = int(central_ground.get("JungleGrass", 0)) > 10 \
		and int(central_ground.get("Mud", 0)) > 10 \
		and int(central_ground.get("Grass", 0)) == 0 \
		and int(central_under.get("HiveBlock", 0)) > 50 \
		and int(central_under.get("Stone", 0)) == 0
	var outer_ok: bool = int(outer_counts.get("Ebonstone", 0)) > 50 \
		and int(outer_counts.get("HiveBlock", 0)) == 0 \
		and int(outer_counts.get("Mud", 0)) == 0

	await _look_at_site(
		Vector3(20.0, central_surface + 9.0, 43.0),
		Vector3(30.0, central_surface + 0.5, 30.0),
		200)
	await shot("01_remix_not_the_bees_central_surface")
	await _look_at_site(
		Vector3(122.0, outer_normal - 218.0 + 9.0, 22.0),
		Vector3(138.0, outer_normal - 218.0 + 0.5, 0.0),
		220)
	await shot("02_remix_outer_evil_strip_preserved")

	var ok: bool = central_ok and outer_ok
	print("Remix Not the Bees showcase complete: ok=%s central=%s outer=%s jungleGrass=%d mud=%d hive=%d ebon=%d" % [
		str(ok), str(central_ok), str(outer_ok),
		int(central_ground.get("JungleGrass", 0)), int(central_ground.get("Mud", 0)),
		int(central_under.get("HiveBlock", 0)), int(outer_counts.get("Ebonstone", 0))])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
