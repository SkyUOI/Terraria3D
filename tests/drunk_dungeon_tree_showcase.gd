extends SceneTree

# Rendered Vulkan showcase for WORLDGEN-DRUNK-DUNGEON-BURIED-TREE-ENTRANCE:
# 01: Drunk world (05162020) giant dungeon tree at (118, -26) on the snow surface,
#     no colonnade tower; canopy, flared roots, 5x5 trunk and base doorways.
# 02: Hollow tree trunk passage with LivingWoodPlatform ledges descending into the
#     buried dungeon roof opening.
# 03: Buried Blue/Pink/Green Dungeon entrance hall (DungeonTopY = surface - 28)
#     with Old Man spawned inside the hall and the tree shaft overhead.

const CX := 118
const CZ := -26

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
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

func _write_drunk_world_file() -> void:
	var wld_path := ProjectSettings.globalize_path("user://Worlds/Test.wld")
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var f := FileAccess.open(wld_path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": "Test",
		"Seed": 5162020,
		"WorldSize": "Medium",
		"Difficulty": "Classic",
		"WorldEvil": "Corruption",
		"DrunkWorld": true,
		"GetGoodWorld": false,
		"RemixWorld": false,
		"CreatedAt": "2026-01-01",
	}))
	f.close()

func _gen(origin: Vector3i, size: Vector3i) -> VoxelBuffer:
	var buf := VoxelBuffer.new()
	buf.create(size.x, size.y, size.z)
	terrain.generator.generate_block(buf, origin, 0)
	return buf

func _count_ids(buf: VoxelBuffer, wanted: String) -> int:
	var count := 0
	var sz: Vector3i = buf.get_size()
	for z in sz.z:
		for x in sz.x:
			for y in sz.y:
				var m: int = buf.get_voxel(x, y, z, 0)
				if m != 0 and str(progress.GetBlockIdForModel(m)) == wanted:
					count += 1
	return count

func _air_at(cell: Vector3i) -> bool:
	var buf := _gen(cell, Vector3i(1, 1, 1))
	return int(buf.get_voxel(0, 0, 0, 0)) == 0

func _look_at_site(local_cam: Vector3, local_target: Vector3, wait_frames: int = 220,
		up_dir: Vector3 = Vector3.UP) -> void:
	player.global_position = terrain.to_global(local_target + Vector3(0, 1.5, 0))
	if free_cam == null:
		free_cam = Camera3D.new()
		free_cam.fov = 68.0
		free_cam.near = 0.05
		root.add_child(free_cam)
	free_cam.current = true
	free_cam.global_position = terrain.to_global(local_cam)
	free_cam.look_at(terrain.to_global(local_target), up_dir)
	for _i in range(wait_frames):
		await physics_frame
	world.Lighting.RebuildNow()
	for _i in range(25):
		await physics_frame

func run() -> void:
	_write_drunk_world_file()
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	terrain = world.get_node("Terrarin")
	progress = world.get_node("WorldProgress")
	for _i in range(180):
		await physics_frame
		if player.is_on_floor():
			break
	player.set_physics_process(false)
	player.visible = false
	world.get_node("SpawnManager/SpawnTimer").stop()
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc) and str(npc.TypeId) != "OldMan":
			npc.visible = false
		if is_instance_valid(npc) and npc.has_node("Ai"):
			npc.get_node("Ai").set_physics_process(false)
		if is_instance_valid(npc):
			npc.set_physics_process(false)
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()

	var surf: int = int(world.DungeonSurfaceY)
	var dtop: int = int(world.DungeonTopY)
	var flags_ok: bool = bool(world.DrunkWorldActiveForTest) and surf - dtop == 28
	var canopy := _gen(Vector3i(CX - 9, surf + 18, CZ - 9), Vector3i(19, 13, 19))
	var canopy_trunk := _count_ids(canopy, "LivingWood")
	var canopy_leaves := _count_ids(canopy, "Leaves")
	var surface_boxes := _gen(Vector3i(CX - 7, surf - 9, CZ - 7), Vector3i(15, 15, 15))
	var surface_brick := _count_ids(surface_boxes, "BlueDungeonBrick")
	var shaft_origin := Vector3i(CX - 4, dtop, CZ - 4)
	var shaft := _gen(shaft_origin, Vector3i(9, surf + 6 - dtop, 9))
	var shaft_trunk := _count_ids(shaft, "LivingWood")
	var shaft_plat := _count_ids(shaft, "LivingWoodPlatform") + _count_ids(shaft, "WoodPlatform")
	var path_ok := true
	for y in [surf, surf - 5, surf - 14, dtop + 8, dtop + 4, dtop + 1]:
		path_ok = path_ok and _air_at(Vector3i(CX, int(y), CZ))
	var hall := _gen(Vector3i(CX - 6, dtop - 6, CZ - 6), Vector3i(13, 16, 13))
	var hall_brick := _count_ids(hall, "BlueDungeonBrick") \
		+ _count_ids(hall, "PinkDungeonBrick") + _count_ids(hall, "GreenDungeonBrick")
	var old_man: Node = null
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc) and str(npc.TypeId) == "OldMan":
			old_man = npc
			break
	var old_man_ok := false
	if old_man != null:
		var cell := Vector3i(terrain.to_local(old_man.global_position).floor())
		old_man_ok = abs(cell.x - (CX - 3)) <= 1 and abs(cell.z - (CZ - 3)) <= 1 \
			and cell.y >= dtop and cell.y <= dtop + 5
	var terrain_ok: bool = canopy_trunk > 40 and canopy_leaves > 250 \
		and surface_brick == 0 and shaft_trunk > 180 and shaft_plat >= 4 \
		and path_ok and hall_brick > 150 and old_man_ok

	# Showcase-only fill light for the hollow shaft and buried hall interior.
	var shaft_light := OmniLight3D.new()
	shaft_light.light_color = Color(1.0, 0.86, 0.62)
	shaft_light.light_energy = 2.4
	shaft_light.omni_range = 18.0
	shaft_light.shadow_enabled = false
	root.add_child(shaft_light)
	shaft_light.global_position = terrain.to_global(Vector3(CX + 0.5, surf - 0.5, CZ + 0.5))
	var hall_light := OmniLight3D.new()
	hall_light.light_color = Color(0.72, 0.84, 1.0)
	hall_light.light_energy = 3.0
	hall_light.omni_range = 16.0
	hall_light.shadow_enabled = false
	root.add_child(hall_light)
	hall_light.global_position = terrain.to_global(Vector3(CX - 0.5, dtop + 4.5, CZ - 0.5))

	# 01: Wide surface view of the giant dungeon tree replacing the Drunk dungeon colonnade.
	await _look_at_site(
		Vector3(CX + 23.0, surf + 23.0, CZ + 30.0),
		Vector3(CX, surf + 12.0, CZ),
		240)
	free_cam.fov = 55.0
	await shot("01_drunk_dungeon_tree_surface")

	# 02: Interior of the hollow 3x3 trunk shaft looking down the platform ledges
	# toward the buried dungeon roof opening.
	await _look_at_site(
		Vector3(CX + 8.5, surf + 4.2, CZ + 0.5),
		Vector3(CX + 0.5, surf + 1.5, CZ + 0.5),
		80)
	free_cam.fov = 58.0
	await shot("02_drunk_tree_hollow_doorway")

	# 03: Buried dungeon entrance hall with Old Man and tree passage opening overhead.
	await _look_at_site(
		Vector3(CX + 3.9, dtop + 2.4, CZ + 3.9),
		Vector3(CX - 0.5, dtop + 5.2, CZ - 0.5),
		140)
	free_cam.fov = 76.0
	await shot("03_drunk_buried_dungeon_hall")

	var ok := flags_ok and terrain_ok
	print("Drunk dungeon tree showcase complete: ok=%s flags=%s terrain=%s surf=%d dtop=%d canopy_trunk=%d leaves=%d surface_brick=%d shaft_trunk=%d plats=%d path=%s hall_brick=%d oldman=%s" % [
		str(ok), str(flags_ok), str(terrain_ok), surf, dtop, canopy_trunk, canopy_leaves,
		surface_brick, shaft_trunk, shaft_plat, str(path_ok), hall_brick, str(old_man_ok)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
