extends SceneTree

# Rendered Vulkan showcase for WORLDGEN-REMIX-FINISHREMIX-DIRT-GRASS-AND-OBSIDIAN:
# 01: Remix relocated surface band cave with FinishRemixWorld exposed Dir->Grass.
# 02: Remix Underworld Ash/Hellstone floor with native Obsidian (TileID 56) removed.

const BAND_ORIGIN := Vector3i(-20, -250, -20)
const BAND_SIZE := Vector3i(40, 40, 40)
const UNDERWORLD_ORIGIN := Vector3i(40, -430, 40)
const UNDERWORLD_SIZE := Vector3i(32, 32, 32)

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
	await create_timer(1.0).timeout
	await process_frame

	var flags_ok := bool(world.RemixTerrainActiveForTest)
	var playable := int(progress.GetPlayableSurfaceHeightAt(0, 0))

	# Band region validation: exposed Dirt->Grass rule + chunk seam overlap.
	var band_origin := Vector3i(BAND_ORIGIN.x, playable - 96, BAND_ORIGIN.z)
	var band_buf := _gen(band_origin, BAND_SIZE)
	var dirt_total := 0
	var grass_total := 0
	var exposed_dirt := 0
	var exposed_grass := 0
	var best_grass := Vector3i.ZERO
	var best_cam_cell := Vector3i.ZERO
	var best_score := -1
	var cam_offsets: Array[Vector3i] = []
	for dz in range(-5, 6):
		for dy in range(-4, 6):
			for dx in range(-5, 6):
				var d2 := dx * dx + dy * dy + dz * dz
				if d2 < 9 or d2 > 42:
					continue
				if dy < 0 and d2 > 18:
					continue
				cam_offsets.append(Vector3i(dx, dy, dz))
	for z in BAND_SIZE.z:
		for x in BAND_SIZE.x:
			for y in BAND_SIZE.y:
				var id := _id(int(band_buf.get_voxel(x, y, z, 0)))
				if id == "Dirt":
					dirt_total += 1
				elif id == "Grass":
					grass_total += 1
				if id != "Dirt" and id != "Grass":
					continue
				if x <= 1 or y <= 1 or z <= 1 or x >= BAND_SIZE.x - 2 or y >= BAND_SIZE.y - 2 or z >= BAND_SIZE.z - 2:
					continue
				var open := false
				for dz in range(-1, 2):
					for dx in range(-1, 2):
						for dy in range(-1, 2):
							if dx == 0 and dy == 0 and dz == 0:
								continue
							if int(band_buf.get_voxel(x + dx, y + dy, z + dz, 0)) == 0:
								open = true
								break
						if open:
							break
					if open:
						break
				if not open:
					continue
				if id == "Dirt":
					exposed_dirt += 1
				else:
					exposed_grass += 1
					for off in cam_offsets:
						var cx := x + off.x
						var cy := y + off.y
						var cz := z + off.z
						if cx < 0 or cy < 0 or cz < 0 or cx >= BAND_SIZE.x or cy >= BAND_SIZE.y or cz >= BAND_SIZE.z:
							continue
						if int(band_buf.get_voxel(cx, cy, cz, 0)) != 0:
							continue
						# Camera-to-target line of sight through air cells.
						if not _line_of_sight_air(band_buf, Vector3i(cx, cy, cz), Vector3i(x, y, z)):
							continue
						# Prefer a roomy open cave around the camera with grass surfaces near target.
						var open_near_cam := 0
						for az in range(-3, 4):
							for ax in range(-3, 4):
								for ay in range(-3, 4):
									var qx := cx + ax
									var qy := cy + ay
									var qz := cz + az
									if qx < 0 or qy < 0 or qz < 0 or qx >= BAND_SIZE.x or qy >= BAND_SIZE.y or qz >= BAND_SIZE.z:
										continue
									if int(band_buf.get_voxel(qx, qy, qz, 0)) == 0:
										open_near_cam += 1
						var grass_near := 0
						for gz in range(-3, 4):
							for gx in range(-3, 4):
								for gy in range(-3, 4):
									var px := x + gx
									var py := y + gy
									var pz := z + gz
									if px < 0 or py < 0 or pz < 0 or px >= BAND_SIZE.x or py >= BAND_SIZE.y or pz >= BAND_SIZE.z:
										continue
									if _id(int(band_buf.get_voxel(px, py, pz, 0))) == "Grass":
										grass_near += 1
						var score := open_near_cam + grass_near * 3
						if score > best_score:
							best_score = score
							best_grass = Vector3i(x, y, z)
							best_cam_cell = Vector3i(cx, cy, cz)
	var sub_off := Vector3i(3, 3, 3)
	var sub_size := Vector3i(10, 10, 10)
	var sub_buf := _gen(band_origin + sub_off, sub_size)
	var seam_mismatch := 0
	for z in sub_size.z:
		for x in sub_size.x:
			for y in sub_size.y:
				if sub_buf.get_voxel(x, y, z, 0) != band_buf.get_voxel(x + sub_off.x, y + sub_off.y, z + sub_off.z, 0):
					seam_mismatch += 1
	var band_ok := dirt_total > 100 and grass_total > 0 and exposed_dirt == 0 \
		and exposed_grass > 0 and seam_mismatch == 0 and best_score > 0

	# Underworld region: native Obsidian removed while Ash/Hellstone remain.
	var under_buf := _gen(UNDERWORLD_ORIGIN, UNDERWORLD_SIZE)
	var underworld_obsidian := 0
	var underworld_ash := 0
	var underworld_hellstone := 0
	var best_ash := Vector3i.ZERO
	var best_under_cam := Vector3i.ZERO
	var best_under_score := -1
	for z in UNDERWORLD_SIZE.z:
		for x in UNDERWORLD_SIZE.x:
			for y in UNDERWORLD_SIZE.y:
				var id := _id(int(under_buf.get_voxel(x, y, z, 0)))
				match id:
					"Obsidian":
						underworld_obsidian += 1
					"AshBlock":
						underworld_ash += 1
					"Hellstone", "HellstoneOre":
						underworld_hellstone += 1
				if id != "AshBlock" or y < 2 or y > UNDERWORLD_SIZE.y - 6:
					continue
				var open_count := 0
				for dz in range(-2, 3):
					for dx in range(-2, 3):
						for dy in range(1, 5):
							var px := x + dx
							var py := y + dy
							var pz := z + dz
							if px < 0 or py < 0 or pz < 0 or px >= UNDERWORLD_SIZE.x or py >= UNDERWORLD_SIZE.y or pz >= UNDERWORLD_SIZE.z:
								continue
							if int(under_buf.get_voxel(px, py, pz, 0)) == 0:
								open_count += 1
				if open_count < 20:
					continue
				for off in cam_offsets:
					var cx := x + off.x
					var cy := y + off.y
					var cz := z + off.z
					if cx < 0 or cy < 0 or cz < 0 or cx >= UNDERWORLD_SIZE.x or cy >= UNDERWORLD_SIZE.y or cz >= UNDERWORLD_SIZE.z:
						continue
					if int(under_buf.get_voxel(cx, cy, cz, 0)) != 0:
						continue
					if open_count > best_under_score:
						best_under_score = open_count
						best_ash = Vector3i(x, y, z)
						best_under_cam = Vector3i(cx, cy, cz)
	var obsidian_ok := underworld_obsidian == 0 and underworld_ash > 500 and best_under_score > 0

	# Showcase-only fill lights for dark band cave and Underworld.
	var band_light := OmniLight3D.new()
	band_light.light_color = Color(1.0, 0.95, 0.85)
	band_light.light_energy = 3.2
	band_light.omni_range = 14.0
	band_light.shadow_enabled = false
	root.add_child(band_light)
	var band_target := band_origin + best_grass
	band_light.global_position = terrain.to_global(Vector3(band_target) + Vector3(0.5, 2.0, 0.5))
	var under_light := OmniLight3D.new()
	under_light.light_color = Color(1.0, 0.64, 0.36)
	under_light.light_energy = 4.0
	under_light.omni_range = 20.0
	under_light.shadow_enabled = false
	root.add_child(under_light)
	var under_target := UNDERWORLD_ORIGIN + best_ash
	under_light.global_position = terrain.to_global(Vector3(under_target) + Vector3(0.5, 3.0, 0.5))

	# 01: Remix surface band cave with Grass converted from exposed Dirt.
	if best_score > 0:
		var cam_pos := Vector3(band_origin + best_cam_cell) + Vector3(0.5, 0.5, 0.5)
		await _look_at_site(cam_pos, Vector3(band_target) + Vector3(0.5, 0.5, 0.5), 160)
		free_cam.fov = 66.0
		await shot("01_remix_band_exposed_dirt_grass")

	# 02: Remix Underworld floor with Ash/Hellstone and no Obsidian.
	if best_under_score > 0:
		var cam_pos2 := Vector3(UNDERWORLD_ORIGIN + best_under_cam) + Vector3(0.5, 0.5, 0.5)
		await _look_at_site(cam_pos2, Vector3(under_target) + Vector3(0.5, 0.5, 0.5), 160)
		free_cam.fov = 68.0
		await shot("02_remix_underworld_no_obsidian")

	var ok := flags_ok and band_ok and obsidian_ok
	print("Remix FinishRemixWorld dirt->grass & obsidian showcase complete: ok=%s flags=%s band=%s seam=%s obsidian=%s dirt=%d grass=%d exposed_dirt=%d exposed_grass=%d seam_mismatch=%d obsidian_count=%d ash=%d hellstone=%d" % [
		str(ok), str(flags_ok), str(band_ok), str(seam_mismatch == 0), str(obsidian_ok),
		dirt_total, grass_total, exposed_dirt, exposed_grass, seam_mismatch,
		underworld_obsidian, underworld_ash, underworld_hellstone])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
