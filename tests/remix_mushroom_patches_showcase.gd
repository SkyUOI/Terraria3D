extends SceneTree

# Rendered Vulkan showcase for WORLDGEN-REMIX-MUSHROOM-PATCHES-AND-GLOW-FLORA:
# 01/02: Seeded Remix ShroomPatch cluster caves in the compressed mushroom band with
# MushroomGrass/Mud shells and stamped giant GlowingMushroomBlock mushrooms.

const SEARCH_RADIUS := 3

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
		free_cam.fov = 68.0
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
		if int(buf.get_voxel(int(p.x), int(p.y), int(p.z), 0)) != 0:
			return false
	return true

func _find_camera(buf: VoxelBuffer, origin: Vector3i, size: Vector3i, target: Vector3i) -> Dictionary:
	var best_cam := Vector3i(-1, -1, -1)
	var best_score := -1
	for dz in range(-11, 12):
		for dy in range(-2, 6):
			for dx in range(-11, 12):
				var d2 := dx * dx + dy * dy + dz * dz
				if d2 < 25 or d2 > 125:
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
	return {"cam": best_cam, "score": best_score}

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
	# Pick the seeded cluster near spawn with the most glow mushrooms.
	var chosen_center := Vector3i.ZERO
	var chosen_origin := Vector3i.ZERO
	var chosen_buf: VoxelBuffer = null
	var chosen_glow := 0
	var glow_model := int(world.GetBlockModel("GlowingMushroomBlock"))
	var glow_targets: Array[Vector3i] = []
	for gz in range(-SEARCH_RADIUS, SEARCH_RADIUS + 1):
		for gx in range(-SEARCH_RADIUS, SEARCH_RADIUS + 1):
			if not world.RemixMushroomPatchClusterExistsForTest(gx, gz):
				continue
			var c: Vector3i = world.RemixMushroomPatchClusterCenterForTest(gx, gz)
			var o := Vector3i(c.x - 24, c.y - 10, c.z - 24)
			var sz := Vector3i(48, 24, 48)
			var b := _gen(o, sz)
			var glow := 0
			for z in sz.z:
				for x in sz.x:
					for y in sz.y:
						if int(b.get_voxel(x, y, z, 0)) == glow_model:
							glow += 1
			if glow > chosen_glow:
				chosen_glow = glow
				chosen_center = c
				chosen_origin = o
				chosen_buf = b
	if chosen_buf == null:
		print("Remix mushroom patches showcase failed: no cluster")
		world.queue_free()
		await create_timer(0.2).timeout
		quit(1)
		return
	var buf_size := Vector3i(48, 24, 48)
	var glow := 0
	var grass := 0
	var mud := 0
	var air := 0
	for z in buf_size.z:
		for x in buf_size.x:
			for y in buf_size.y:
				var m := int(chosen_buf.get_voxel(x, y, z, 0))
				if m == 0:
					air += 1
					continue
				var id := str(progress.GetBlockIdForModel(m))
				if m == glow_model:
					glow += 1
					glow_targets.append(Vector3i(x, y, z))
				elif id == "MushroomGrass":
					grass += 1
				elif id == "Mud":
					mud += 1
	var seam_mismatch := 0
	if chosen_buf != null:
		var off := Vector3i(8, 4, 8)
		var sub_size := Vector3i(16, 16, 16)
		var sub := _gen(chosen_origin + off, sub_size)
		for z in sub_size.z:
			for x in sub_size.x:
				for y in sub_size.y:
					if sub.get_voxel(x, y, z, 0) != chosen_buf.get_voxel(x + off.x, y + off.y, z + off.z, 0):
						seam_mismatch += 1
	var counts_ok := flags_ok and glow >= 4 and grass > 50 and mud > 100 and air > 100 and seam_mismatch == 0

	# Choose up to two separated glow targets near mushroom centers (highest local glow density).
	var scored_targets: Array = []
	for t in glow_targets:
		var neighbors := 0
		for dz in range(-1, 2):
			for dx in range(-1, 2):
				for dy in range(-1, 2):
					var q := t + Vector3i(dx, dy, dz)
					if q.x >= 0 and q.y >= 0 and q.z >= 0 and q.x < buf_size.x and q.y < buf_size.y and q.z < buf_size.z \
						and int(chosen_buf.get_voxel(q.x, q.y, q.z, 0)) == glow_model:
						neighbors += 1
		var center_dist := (t - Vector3i(24, 12, 24)).length_squared()
		scored_targets.append({"cell": t, "score": neighbors * 1000 - center_dist})
	scored_targets.sort_custom(func(a, b): return int(a["score"]) > int(b["score"]))
	var targets: Array[Vector3i] = []
	for entry in scored_targets:
		var t: Vector3i = entry["cell"]
		var separated := true
		for existing in targets:
			if (t - existing).length_squared() < 64:
				separated = false
				break
		if not separated:
			continue
		targets.append(t)
		if targets.size() >= 2:
			break
	var cam_infos: Array = []
	for target in targets:
		var ci := _find_camera(chosen_buf, chosen_origin, buf_size, target)
		cam_infos.append({"target": target, "cam": ci["cam"], "score": ci["score"]})

	# Showcase-only blue bioluminescent fill light near the patch cave.
	var light := OmniLight3D.new()
	light.light_color = Color(0.55, 0.78, 1.0)
	light.light_energy = 4.2
	light.omni_range = 20.0
	light.shadow_enabled = false
	root.add_child(light)
	var target_world := Vector3(chosen_origin + Vector3i(24, 12, 24)) + Vector3(0.5, 0.5, 0.5)
	light.global_position = terrain.to_global(target_world)

	var shot_ok := true
	var shot_count := 0
	for i in range(cam_infos.size()):
		var info: Dictionary = cam_infos[i]
		var cam_cell: Vector3i = info["cam"]
		if cam_cell.x < 0:
			continue
		var target_cell: Vector3i = info["target"]
		var cam_world := Vector3(chosen_origin + cam_cell) + Vector3(0.5, 0.5, 0.5)
		var look_world := Vector3(chosen_origin + target_cell) + Vector3(0.5, 0.5, 0.5)
		light.global_position = terrain.to_global(look_world + Vector3(0.0, 1.0, 0.0))
		await _look_at_site(cam_world, look_world, 160)
		free_cam.fov = 74.0 if i == 0 else 76.0
		if i == 0:
			await shot("01_remix_mushroom_patch_glow_cave")
		else:
			await shot("02_remix_mushroom_patch_satellite_glow")
		shot_count += 1
		shot_ok = shot_ok and cam_cell.x >= 0
	if shot_count == 0:
		# Fallback shot at cluster center if no line-of-sight camera found.
		var cw := Vector3(chosen_origin + Vector3i(24, 12, 24)) + Vector3(0.5, 0.5, 0.5)
		await _look_at_site(cw + Vector3(3.0, 2.5, 3.0), cw, 160)
		free_cam.fov = 68.0
		await shot("01_remix_mushroom_patch_glow_cave")
		shot_count = 1

	var ok := counts_ok and shot_ok
	print("Remix mushroom patches showcase complete: ok=%s flags=%s counts=%s shots=%d center=%s glow=%d grass=%d mud=%d air=%d seam_mismatch=%d" % [
		str(ok), str(flags_ok), str(counts_ok), shot_count, str(chosen_center),
		glow, grass, mud, air, seam_mismatch])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
