extends SceneTree

# Rendered Vulkan showcase for WORLDGEN-REMIX-NATURAL-LIFE-CRYSTALS:
# 01: Relocated Remix surface-band cave floor with natural LifeCrystalBlock hearts.
# 02: Inverted Remix roof cave below worldSurface line Y=6 with natural LifeCrystalBlock.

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

func _id(m: int) -> String:
	return "Air" if m == 0 else str(progress.GetBlockIdForModel(m))

func _line_of_sight_air(buf: VoxelBuffer, from_cell: Vector3i, to_cell: Vector3i) -> bool:
	var delta := to_cell - from_cell
	var steps := maxi(absi(delta.x), maxi(absi(delta.y), absi(delta.z))) * 2
	if steps <= 0:
		return true
	for i in range(1, steps):
		var t := float(i) / float(steps)
		var p := Vector3(from_cell).lerp(Vector3(to_cell), t).floor()
		if int(buf.get_voxel(int(p.x), int(p.y), int(p.z), 0)) != 0:
			return false
	return true

func _scan_and_pick(origin: Vector3i, size: Vector3i, label: String) -> Dictionary:
	var buf := _gen(origin, size)
	var count := 0
	var best_target := Vector3i.ZERO
	var best_cam_cell := Vector3i.ZERO
	var best_score := -1
	var cam_offsets: Array[Vector3i] = []
	for dz in range(-6, 7):
		for dy in range(-2, 5):
			for dx in range(-6, 7):
				var d2 := dx * dx + dy * dy + dz * dz
				if d2 < 9 or d2 > 49:
					continue
				if dy < -1 and d2 > 20:
					continue
				cam_offsets.append(Vector3i(dx, dy, dz))
	for z in range(1, size.z - 1):
		for x in range(1, size.x - 1):
			for y in range(1, size.y - 1):
				if _id(int(buf.get_voxel(x, y, z, 0))) != "LifeCrystalBlock":
					continue
				count += 1
				if y + 1 >= size.y or int(buf.get_voxel(x, y + 1, z, 0)) != 0:
					continue
				if int(buf.get_voxel(x, y - 1, z, 0)) == 0:
					continue
				for off in cam_offsets:
					var cx := x + off.x
					var cy := y + off.y
					var cz := z + off.z
					if cx < 1 or cy < 1 or cz < 1 or cx >= size.x - 1 or cy >= size.y - 1 or cz >= size.z - 1:
						continue
					if int(buf.get_voxel(cx, cy, cz, 0)) != 0:
						continue
					if not _line_of_sight_air(buf, Vector3i(cx, cy, cz), Vector3i(x, y, z)):
						continue
					var open_near_cam := 0
					for az in range(-2, 3):
						for ax in range(-2, 3):
							for ay in range(-2, 3):
								var qx := cx + ax
								var qy := cy + ay
								var qz := cz + az
								if qx < 0 or qy < 0 or qz < 0 or qx >= size.x or qy >= size.y or qz >= size.z:
									continue
								if int(buf.get_voxel(qx, qy, qz, 0)) == 0:
									open_near_cam += 1
					var crystal_near := 0
					for gz in range(-3, 4):
						for gx in range(-3, 4):
							for gy in range(-2, 3):
								var px := x + gx
								var py := y + gy
								var pz := z + gz
								if px < 0 or py < 0 or pz < 0 or px >= size.x or py >= size.y or pz >= size.z:
									continue
								if _id(int(buf.get_voxel(px, py, pz, 0))) == "LifeCrystalBlock":
									crystal_near += 1
					var score := open_near_cam + crystal_near * 6
					if score > best_score:
						best_score = score
						best_target = Vector3i(x, y, z)
						best_cam_cell = Vector3i(cx, cy, cz)
	return {
		"count": count, "score": best_score, "target": origin + best_target,
		"cam": origin + best_cam_cell, "label": label,
	}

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

	var playable := int(progress.GetPlayableSurfaceHeightAt(0, 0))
	var band := _scan_and_pick(Vector3i(-32, playable - 96, -32), Vector3i(64, 48, 64), "band")
	var roof := _scan_and_pick(Vector3i(-32, -140, -32), Vector3i(64, 56, 64), "roof")
	var flags_ok := settled and bool(world.RemixTerrainActiveForTest) and playable == -170
	var ok := flags_ok and int(band["count"]) > 0 and int(roof["count"]) > 0 \
		and int(band["score"]) > 0 and int(roof["score"]) > 0

	if int(band["score"]) > 0:
		var band_target: Vector3i = band["target"]
		var band_cam: Vector3i = band["cam"]
		var light := OmniLight3D.new()
		light.light_color = Color(1.0, 0.78, 0.93)
		light.light_energy = 5.2
		light.omni_range = 17.0
		light.shadow_enabled = false
		root.add_child(light)
		light.global_position = terrain.to_global(Vector3(band_target) + Vector3(0.5, 2.0, 0.5))
		await _look_at_site(Vector3(band_cam) + Vector3(0.5, 0.5, 0.5),
			Vector3(band_target) + Vector3(0.5, 0.5, 0.5), 170)
		free_cam.fov = 66.0
		await shot("01_remix_band_cave_life_crystals")
		light.queue_free()
		await process_frame

	if int(roof["score"]) > 0:
		var roof_target: Vector3i = roof["target"]
		var roof_cam: Vector3i = roof["cam"]
		var light2 := OmniLight3D.new()
		light2.light_color = Color(1.0, 0.8, 0.93)
		light2.light_energy = 6.0
		light2.omni_range = 18.0
		light2.shadow_enabled = false
		root.add_child(light2)
		light2.global_position = terrain.to_global(Vector3(roof_target) + Vector3(0.5, 2.0, 0.5))
		await _look_at_site(Vector3(roof_cam) + Vector3(0.5, 0.5, 0.5),
			Vector3(roof_target) + Vector3(0.5, 0.5, 0.5), 170)
		free_cam.fov = 66.0
		await shot("02_remix_roof_cave_life_crystals")
		light2.queue_free()

	print("Remix natural LifeCrystals showcase complete: ok=%s flags=%s band_crystals=%d roof_crystals=%d band_target=%s roof_target=%s" % [
		str(ok), str(flags_ok), int(band["count"]), int(roof["count"]),
		str(band["target"]), str(roof["target"])])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
