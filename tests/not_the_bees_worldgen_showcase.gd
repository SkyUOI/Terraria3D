extends SceneTree

# Rendered Vulkan showcase for NOT-THE-BEES-TERRAIN-HIVE-STARTER-PARITY:
# 01: Not the Bees surface landscape converted to JungleGrass/Mud/Hive.
# 02: Non-central Sky Lake converted to a Honey fluid body.
# 03: Underground cutaway exposing generated HiveBlock terrain.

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

func _look_at_site(local_cam: Vector3, local_target: Vector3, wait_frames: int = 180) -> void:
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

	var angler_count := 0
	var guide_count := 0
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if str(npc.TypeId) == "Angler":
				angler_count += 1
			elif str(npc.TypeId) == "Guide":
				guide_count += 1
	var flags_ok: bool = bool(world.NotTheBeesWorldActiveForTest) \
		and angler_count == 1 and guide_count == 0 \
		and int(world.FluidSystem.FluidVolumeType("SkyLake")) == 3 \
		and int(world.FluidSystem.FluidVolumeType("SkyLake2")) == 1

	# Counts from generated terrain: JungleGrass/Mud at surface, HiveBlock underground.
	var spawn_surface := int(progress.GetSurfaceHeightAt(0, 0))
	var surface_counts := _counts(Vector3i(-30, spawn_surface - 24, 20), Vector3i(21, 27, 21))
	var rock_surface := int(progress.GetSurfaceHeightAt(50, -30))
	var hive_counts := _counts(Vector3i(40, rock_surface - 90, -40), Vector3i(21, 36, 21))
	var terrain_ok: bool = int(surface_counts.get("JungleGrass", 0)) > 10 \
		and int(surface_counts.get("Mud", 0)) > 20 \
		and int(hive_counts.get("HiveBlock", 0)) > 100 \
		and int(surface_counts.get("Dirt", 0)) == 0 \
		and int(hive_counts.get("Stone", 0)) == 0

	# 01: surface landscape around spawn.
	await _look_at_site(
		Vector3(-11.0, spawn_surface + 9.0, 15.0),
		Vector3(0.0, spawn_surface + 0.5, 0.0),
		160)
	await shot("01_not_the_bees_surface_jungle_mud_hive")

	# 02: non-central Sky Lake is converted to Honey.
	var lake_x := -104
	var lake_z := -24
	var lake_top := int(world.SkyLakeTopY)
	await _look_at_site(
		Vector3(lake_x + 9.0, lake_top + 5.5, lake_z + 11.0),
		Vector3(lake_x, lake_top - 1.0, lake_z),
		220)
	await shot("02_not_the_bees_honey_sky_lake")

	# 03: underground cutaway exposing HiveBlock in the generated cavern layer.
	var cut_x := 16
	var cut_z := -16
	var cut_surface := int(progress.GetSurfaceHeightAt(cut_x, cut_z))
	var cut_y := cut_surface - 68
	var tool = terrain.get_voxel_tool()
	for x in range(cut_x - 4, cut_x + 5):
		for y in range(cut_y, cut_y + 5):
			for z in range(cut_z - 3, cut_z + 4):
				tool.set_voxel(Vector3i(x, y, z), 0)
	for _i in range(40):
		await physics_frame
	var hive_light := OmniLight3D.new()
	hive_light.light_color = Color(1.0, 0.82, 0.45)
	hive_light.light_energy = 3.5
	hive_light.omni_range = 14.0
	hive_light.shadow_enabled = false
	root.add_child(hive_light)
	hive_light.global_position = terrain.to_global(Vector3(cut_x, cut_y + 3.0, cut_z))
	await _look_at_site(
		Vector3(cut_x - 3.5, cut_y + 2.5, cut_z + 3.0),
		Vector3(cut_x + 2.5, cut_y + 2.0, cut_z - 2.0),
		120)
	free_cam.fov = 78.0
	await shot("03_not_the_bees_underground_hive_cutaway")

	var ok: bool = flags_ok and terrain_ok
	print("Not the Bees worldgen showcase complete: ok=%s flags=%s terrain=%s angler=%d guide=%d skyLake=%d skyLake2=%d jungleGrass=%d mud=%d hive=%d" % [
		str(ok), str(flags_ok), str(terrain_ok), angler_count, guide_count,
		int(world.FluidSystem.FluidVolumeType("SkyLake")),
		int(world.FluidSystem.FluidVolumeType("SkyLake2")),
		int(surface_counts.get("JungleGrass", 0)), int(surface_counts.get("Mud", 0)),
		int(hive_counts.get("HiveBlock", 0))])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
