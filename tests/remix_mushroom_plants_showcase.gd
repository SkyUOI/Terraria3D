extends SceneTree

# Rendered Vulkan showcase for WORLDGEN-REMIX-MUSHROOM-PLANTS-TILE-71-AND-DROPS:
# 01: Remix mushroom patch cave floor with Tile 71 MushroomPlants cutout glow flora.
# 02: Fixed Glowing Mushroom biome floor with MushroomPlants under giant glowing mushrooms.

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

func _gen(origin: Vector3i, size: Vector3i) -> VoxelBuffer:
	var buf := VoxelBuffer.new()
	buf.create(size.x, size.y, size.z)
	terrain.generator.generate_block(buf, origin, 0)
	return buf

func _line_of_sight_air(buf: VoxelBuffer, from_cell: Vector3i, to_cell: Vector3i, size: Vector3i) -> bool:
	var delta := to_cell - from_cell
	var steps := maxi(absi(delta.x), maxi(absi(delta.y), absi(delta.z))) * 2
	if steps <= 0:
		return true
	for i in range(1, steps):
		var t := float(i) / float(steps)
		var p := Vector3(from_cell).lerp(Vector3(to_cell), t).floor()
		if int(p.x) < 0 or int(p.y) < 0 or int(p.z) < 0 \
			or int(p.x) >= size.x or int(p.y) >= size.y or int(p.z) >= size.z:
			return false
		var pc := Vector3i(int(p.x), int(p.y), int(p.z))
		if pc == from_cell or pc == to_cell:
			continue
		if int(buf.get_voxel(pc.x, pc.y, pc.z, 0)) != 0:
			return false
	return true

func _find_camera_near(buf: VoxelBuffer, size: Vector3i, target: Vector3i) -> Vector3i:
	var best_cam := Vector3i(-1, -1, -1)
	var best_score := -1
	for dz in range(-8, 9):
		for dy in range(-1, 6):
			for dx in range(-8, 9):
				var d2 := dx * dx + dy * dy + dz * dz
				if d2 < 9 or d2 > 80:
					continue
				var cam := target + Vector3i(dx, dy, dz)
				if cam.x < 1 or cam.y < 1 or cam.z < 1 or cam.x >= size.x - 1 or cam.y >= size.y - 1 or cam.z >= size.z - 1:
					continue
				if int(buf.get_voxel(cam.x, cam.y, cam.z, 0)) != 0:
					continue
				if not _line_of_sight_air(buf, cam, target, size):
					continue
				var open := 0
				for az in range(-2, 3):
					for ax in range(-2, 3):
						for ay in range(-2, 3):
							var q := cam + Vector3i(ax, ay, az)
							if q.x < 0 or q.y < 0 or q.z < 0 or q.x >= size.x or q.y >= size.y or q.z >= size.z:
								continue
							if int(buf.get_voxel(q.x, q.y, q.z, 0)) == 0:
								open += 1
				if open > best_score:
					best_score = open
					best_cam = cam
	return best_cam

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
	var plant_model := int(world.GetBlockModel("MushroomPlants"))
	var flags_and_model := flags_ok and plant_model > 0

	# Find a Remix patch cluster near spawn and locate generated MushroomPlants.
	var center := Vector3i.ZERO
	var origin := Vector3i.ZERO
	var buf: VoxelBuffer = null
	var plant_cells: Array[Vector3i] = []
	var patch_plants := 0
	for gz in range(-3, 4):
		for gx in range(-3, 4):
			if not world.RemixMushroomPatchClusterExistsForTest(gx, gz):
				continue
			var c: Vector3i = world.RemixMushroomPatchClusterCenterForTest(gx, gz)
			var o := Vector3i(c.x - 24, c.y - 10, c.z - 24)
			var sz := Vector3i(48, 24, 48)
			var b := _gen(o, sz)
			var count := 0
			for z in sz.z:
				for x in sz.x:
					for y in range(1, sz.y):
						if int(b.get_voxel(x, y, z, 0)) == plant_model:
							count += 1
			if count > patch_plants:
				patch_plants = count
				center = c
				origin = o
				buf = b
	var buf_size := Vector3i(48, 24, 48)
	if buf != null:
		for z in buf_size.z:
			for x in buf_size.x:
				for y in range(1, buf_size.y):
					if int(buf.get_voxel(x, y, z, 0)) == plant_model:
						plant_cells.append(Vector3i(x, y, z))
	# Choose a plant target with the roomiest camera and visible neighboring plants.
	var best_target := Vector3i(-1, -1, -1)
	var best_cam := Vector3i(-1, -1, -1)
	var best_score := -1000000000
	for pcell in plant_cells:
		var cam := _find_camera_near(buf, buf_size, pcell)
		if cam.x < 0:
			continue
		var nearby := 0
		for dz in range(-4, 5):
			for dx in range(-4, 5):
				for dy in range(-2, 3):
					var q := pcell + Vector3i(dx, dy, dz)
					if q.x >= 0 and q.y >= 0 and q.z >= 0 and q.x < buf_size.x and q.y < buf_size.y and q.z < buf_size.z \
						and int(buf.get_voxel(q.x, q.y, q.z, 0)) == plant_model:
						nearby += 1
		var score := nearby * 10 + (pcell - Vector3i(24, 12, 24)).length_squared() * -1
		if score > best_score:
			best_score = score
			best_target = pcell
			best_cam = cam

	# Fixed Glowing Mushroom biome plants (24 deterministic cutouts).
	var mucy := int(world.MushroomCenterY)
	var biome_origin := Vector3i(18, mucy - 8, 59)
	var biome_size := Vector3i(28, 16, 26)
	var biome_buf := _gen(biome_origin, biome_size)
	var biome_plants := 0
	for z in biome_size.z:
		for x in biome_size.x:
			for y in biome_size.y:
				if int(biome_buf.get_voxel(x, y, z, 0)) == plant_model:
					biome_plants += 1
	var counts_ok := flags_and_model and patch_plants > 0 and biome_plants > 0

	# Showcase-only blue fill light.
	var light := OmniLight3D.new()
	light.light_color = Color(0.55, 0.78, 1.0)
	light.light_energy = 4.2
	light.omni_range = 22.0
	light.shadow_enabled = false
	root.add_child(light)

	# 01: Patch cave floor with MushroomPlants.
	if best_target.x >= 0 and buf != null:
		var cam_world := Vector3(origin + best_cam) + Vector3(0.5, 0.5, 0.5)
		var look_world := Vector3(origin + best_target) + Vector3(0.5, 0.5, 0.5)
		light.global_position = terrain.to_global(look_world + Vector3(0, 1.5, 0))
		await _look_at_site(cam_world, look_world, 160)
		free_cam.fov = 70.0
		await shot("01_remix_mushroom_patch_plants")
	else:
		light.global_position = terrain.to_global(Vector3(18, mucy, 60))
		await shot("01_remix_mushroom_patch_plants")

	# 02: Fixed Glowing Mushroom biome floor with MushroomPlants and giant mushrooms.
	light.light_energy = 4.8
	light.global_position = terrain.to_global(Vector3(32.0, mucy - 1.5, 72.0))
	await _look_at_site(
		Vector3(24.0, mucy + 1.2, 61.5),
		Vector3(32.0, mucy - 3.2, 72.0),
		220)
	free_cam.fov = 74.0
	await shot("02_glowing_mushroom_biome_plants")

	var ok := counts_ok and best_target.x >= 0
	print("Remix mushroom plants showcase complete: ok=%s flags_model=%s counts=%s patch_plants=%d biome_plants=%d target=%s cam=%s center=%s" % [
		str(ok), str(flags_and_model), str(counts_ok), patch_plants, biome_plants,
		str(best_target), str(best_cam), str(center)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
