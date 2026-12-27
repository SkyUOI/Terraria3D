extends SceneTree

# Rendered Vulkan showcase for WORLDGEN-REMIX-FINISHREMIX-EVIL-SURFACE-AND-OUTER-STRIPS:
# 01: Remix top roof surface above the compressed worldSurface line (Y=6) converted to
#     Corruption Ebonstone by FinishRemixWorld/SpreadingGrass.
# 02: Relocated Remix ocean inside the outer 1/7 evil strip (|x| >= 129): Sand/Sandstone
#     converted to EbonsandBlock/CorruptSandstone while water stays at remix depth.
# 03: Remix Sky Island fully evil-converted: LesionBlock clouds, CorruptGrass rim and
#     Ebonstone interior stone (no Cloud/Sunplate/Grass/Stone left).

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control
var terrain: Node
var progress: Node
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

func _look_at_site(local_cam: Vector3, local_target: Vector3, wait_frames: int = 180) -> void:
	player.global_position = terrain.to_global(local_target + Vector3(0, 1.5, 0))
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

func _gen(origin: Vector3i, size: Vector3i) -> VoxelBuffer:
	var buf := VoxelBuffer.new()
	buf.create(size.x, size.y, size.z)
	terrain.generator.generate_block(buf, origin, 0)
	return buf

func _counts(origin: Vector3i, size: Vector3i) -> Dictionary:
	var buf := _gen(origin, size)
	var counts := {}
	for z in size.z:
		for x in size.x:
			for y in size.y:
				var m := int(buf.get_voxel(x, y, z, 0))
				var id := "Air" if m == 0 else str(progress.GetBlockIdForModel(m))
				counts[id] = int(counts.get(id, 0)) + 1
	return counts

func _block_at(cell: Vector3i) -> String:
	var buf := _gen(cell, Vector3i(1, 1, 1))
	var m := int(buf.get_voxel(0, 0, 0, 0))
	return "Air" if m == 0 else str(progress.GetBlockIdForModel(m))

func _add_fill_light(local_pos: Vector3, color: Color, energy: float, light_range: float) -> OmniLight3D:
	var light := OmniLight3D.new()
	light.light_color = color
	light.light_energy = energy
	light.omni_range = light_range
	light.shadow_enabled = false
	root.add_child(light)
	light.global_position = terrain.to_global(local_pos)
	return light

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
	var settled := player.is_on_floor()
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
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
	await create_timer(1.0).timeout
	await process_frame

	var top_y := int(progress.GetSurfaceHeightAt(0, 0))
	var flags_ok := settled and bool(world.RemixTerrainActiveForTest) \
		and int(world.RemixFinishPaintColorForXForTest(5)) == 22 \
		and top_y == 50 and _block_at(Vector3i(0, 50, 0)) == "Ebonstone"
	var upper := _counts(Vector3i(-8, 20, -8), Vector3i(16, 24, 16))
	var upper_ok := int(upper.get("Ebonstone", 0)) > 2500 and int(upper.get("Stone", 0)) == 0 \
		and int(upper.get("Grass", 0)) == 0
	var center_band := _counts(Vector3i(-8, -270, -8), Vector3i(16, 32, 16))
	var center_ok := int(center_band.get("Stone", 0)) > 100 and int(center_band.get("Ebonstone", 0)) == 0
	var ocean := _counts(Vector3i(-200, -208, -8), Vector3i(16, 40, 16))
	var ocean_water := int(world.FluidSystem.GetFluidTypeAt(
		terrain.to_global(Vector3(-190.5, -190.0, 0.5))))
	var ocean_ok := int(ocean.get("EbonsandBlock", 0)) > 200 \
		and int(ocean.get("CorruptSandstone", 0)) > 800 \
		and int(ocean.get("Sand", 0)) == 0 and int(ocean.get("Sandstone", 0)) == 0 \
		and ocean_water == 1
	var outer_band := _counts(Vector3i(130, -270, -8), Vector3i(16, 32, 16))
	var outer_ok := int(outer_band.get("Ebonstone", 0)) > 100 and int(outer_band.get("Stone", 0)) == 0

	var sky_top := int(world.SkyIslandTopY)
	var sky := _counts(Vector3i(96 - 13, sky_top - 9, -96 - 11), Vector3i(27, 17, 23))
	var sky_ok := int(sky.get("LesionBlock", 0)) > 100 \
		and int(sky.get("Cloud", 0)) == 0 and int(sky.get("RainCloud", 0)) == 0 \
		and int(sky.get("SunplateBlock", 0)) == 0 \
		and int(sky.get("Grass", 0)) == 0 and int(sky.get("Stone", 0)) == 0 \
		and int(sky.get("CorruptGrass", 0)) > 0 and int(sky.get("Ebonstone", 0)) > 0

	var roof_cx := 45
	var roof_cz := 40
	var roof_y := int(progress.GetSurfaceHeightAt(roof_cx, roof_cz))
	var roof_light := _add_fill_light(Vector3(roof_cx, roof_y + 10.0, roof_cz),
		Color(0.86, 0.78, 1.0), 2.8, 40.0)
	var ocean_light := _add_fill_light(Vector3(-187, -174.0, 0),
		Color(0.65, 0.82, 1.0), 4.5, 42.0)
	var sky_light := _add_fill_light(Vector3(96, sky_top + 7.0, -96), Color(1.0, 0.88, 0.94), 2.4, 32.0)

	# 01: Remix top roof surface converted to Corruption Ebonstone (hilly area away from
	# the flattened spawn clearing so the evil-stone roof relief is readable).
	roof_light.visible = true
	ocean_light.visible = false
	sky_light.visible = false
	await _look_at_site(
		Vector3(roof_cx + 11.0, roof_y + 13.0, roof_cz + 13.0),
		Vector3(roof_cx, roof_y - 2.0, roof_cz), 210)
	free_cam.fov = 64.0
	await shot("01_remix_evil_top_roof_ebonstone")

	# 02: Relocated ocean shore in the outer 1/7 evil strip (Ebonsand/CorruptSandstone).
	roof_light.visible = false
	ocean_light.visible = true
	await _look_at_site(
		Vector3(-150.0, -148.0, 18.0),
		Vector3(-191.0, -186.0, 0.0), 230)
	free_cam.fov = 64.0
	await shot("02_remix_evil_outer_ocean")

	# 03: Remix Sky Island with LesionBlock clouds + CorruptGrass + Ebonstone core.
	ocean_light.visible = false
	sky_light.visible = true
	await _look_at_site(
		Vector3(106.5, sky_top + 5.5, -88.5),
		Vector3(96.0, sky_top + 1.8, -96.0), 230)
	free_cam.fov = 62.0
	await shot("03_remix_evil_sky_island")

	var ok := flags_ok and upper_ok and center_ok and outer_ok and ocean_ok and sky_ok
	print("Remix FinishRemixWorld evil surface showcase complete: ok=%s flags=%s upper=%s center=%s outer=%s ocean=%s sky=%s top_y=%d upper_ebon=%d upper_stone=%d center_stone=%d outer_ebon=%d ebonsand=%d corrupt_sandstone=%d ocean_water=%d lesion=%d corrupt_grass=%d ebonstone=%d" % [
		str(ok), str(flags_ok), str(upper_ok), str(center_ok), str(outer_ok),
		str(ocean_ok), str(sky_ok), top_y,
		int(upper.get("Ebonstone", 0)), int(upper.get("Stone", 0)),
		int(center_band.get("Stone", 0)), int(outer_band.get("Ebonstone", 0)),
		int(ocean.get("EbonsandBlock", 0)), int(ocean.get("CorruptSandstone", 0)),
		ocean_water, int(sky.get("LesionBlock", 0)),
		int(sky.get("CorruptGrass", 0)), int(sky.get("Ebonstone", 0))])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
