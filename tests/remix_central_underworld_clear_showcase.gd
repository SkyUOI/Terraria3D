extends SceneTree

# Rendered Vulkan showcase for WORLDGEN-REMIX-CENTRAL-UNDERWORLD-CLEAR:
# 01: Remix Underworld starting mound with FinishRemixWorld central liquid clearing
#     (dry Ash surroundings instead of the fortress lava sea around spawn).
# 02: Cleared central band / lava sea boundary: dry central Underworld floor and
#     converted Ash on the left, remaining UnderworldLava strip at x >= 45 on the right.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control
var terrain: Node
var progress: Node
var free_cam: Camera3D
var light: OmniLight3D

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

func _write_remix_world_file() -> void:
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
		"CreatedAt": "2026-01-01",
	}))
	f.close()

func _gen(origin: Vector3i, size: Vector3i) -> VoxelBuffer:
	var buf := VoxelBuffer.new()
	buf.create(size.x, size.y, size.z)
	terrain.generator.generate_block(buf, origin, 0)
	return buf

func _id(m: int) -> String:
	return "Air" if m == 0 else str(progress.GetBlockIdForModel(m))

func _look_at_site(local_cam: Vector3, local_target: Vector3, wait_frames: int = 160) -> void:
	player.global_position = terrain.to_global(local_target)
	if free_cam == null:
		free_cam = Camera3D.new()
		free_cam.fov = 70.0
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

func run() -> void:
	_write_remix_world_file()
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	world = load("res://src/main.tscn").instantiate()
	var viewer = world.get_node("Player/VoxelViewer")
	viewer.view_distance = 32
	viewer.view_distance_vertical_ratio = 0.5
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	terrain = world.get_node("Terrarin")
	progress = world.get_node("WorldProgress")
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
	ui.visible = true
	await create_timer(0.8).timeout
	await process_frame

	var flags_ok := bool(world.RemixTerrainActiveForTest)
	var floor_y := int(world.RemixSpawnFloorY)
	var fort_floor := int(world.HellFortFloorY)

	# Validate central clearing in generated voxels.
	var check_origin := Vector3i(-43, floor_y - 18, -3)
	var check_size := Vector3i(88, 74, 7)
	var check_buf := _gen(check_origin, check_size)
	var hellstone_inside := 0
	var ash_inside := 0
	var forbidden_inside := 0
	for z in check_size.z:
		for x in check_size.x:
			for y in check_size.y:
				var m := int(check_buf.get_voxel(x, y, z, 0))
				if m == 0:
					continue
				var wx := check_origin.x + x
				var wy := check_origin.y + y
				var wz := check_origin.z + z
				if int(progress.GetSurfaceHeightAt(wx, wz)) - wy < 395:
					continue
				var id := _id(m)
				if id == "HellstoneOre":
					hellstone_inside += 1
				elif id == "AshBlock":
					ash_inside += 1
				elif id == "Obsidian" or id == "CrispyHoneyBlock" or id == "ShimmerBlock":
					forbidden_inside += 1

	# Validate fluid clearing around spawn and lava strip/deep sea.
	var spawn_y := floor_y + 1
	var wet_spawn := 0
	for dy in range(-10, 16):
		var pos: Vector3 = terrain.to_global(Vector3(0.5, spawn_y + dy + 0.5, 0.5))
		if int(world.FluidSystem.GetFluidTypeAt(pos)) != 0:
			wet_spawn += 1
	var central_lava := int(world.FluidSystem.GetFluidTypeAt(
		terrain.to_global(Vector3(34.5, fort_floor - 5.5, 0.5))))
	var east_lava := int(world.FluidSystem.GetFluidTypeAt(
		terrain.to_global(Vector3(50.5, fort_floor - 5.5, 0.5))))
	var deep_lava := int(world.FluidSystem.GetFluidTypeAt(
		terrain.to_global(Vector3(34.5, floor_y - 25.5, 0.5))))
	var counts_ok := flags_ok and hellstone_inside == 0 and forbidden_inside == 0 and ash_inside > 500 \
		and wet_spawn == 0 and central_lava == 0 and east_lava == 2 and deep_lava == 2

	light = OmniLight3D.new()
	light.shadow_enabled = false
	root.add_child(light)

	# 01: Remix spawn mound with central liquid clearing (dry surroundings).
	light.light_color = Color(1.0, 0.72, 0.42)
	light.light_energy = 5.0
	light.omni_range = 34.0
	light.global_position = terrain.to_global(Vector3(0.0, floor_y + 10.0, 0.0))
	await _look_at_site(
		Vector3(0.0, floor_y + 22.0, 18.0),
		Vector3(0.0, floor_y + 2.5, 0.0),
		180)
	free_cam.fov = 58.0
	await shot("01_remix_spawn_mound_central_cleared")

	# 02: Central Underworld / Hell Fortress dry basin after FinishRemixWorld clearing.
	light.light_color = Color(1.0, 0.68, 0.38)
	light.light_energy = 5.4
	light.omni_range = 40.0
	light.global_position = terrain.to_global(Vector3(18.0, floor_y + 4.0, 2.0))
	await _look_at_site(
		Vector3(22.0, floor_y + 15.0, 21.0),
		Vector3(13.0, floor_y + 1.0, 0.0),
		200)
	free_cam.fov = 66.0
	await shot("02_central_underworld_dry_basin")

	var ok := counts_ok
	print("Remix central clear showcase complete: ok=%s flags=%s counts=%s ash=%d hellstone=%d forbidden=%d wet_spawn=%d central_lava=%d east_lava=%d deep_lava=%d" % [
		str(ok), str(flags_ok), str(counts_ok), ash_inside, hellstone_inside, forbidden_inside,
		wet_spawn, central_lava, east_lava, deep_lava])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
