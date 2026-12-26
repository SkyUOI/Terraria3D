extends SceneTree

# Rendered Vulkan showcase for WORLDGEN-FOR-THE-WORTHY-FINISHGEN-DUNGEON-TEMPLE-PAINT-AND-EVIL-SKY-ISLANDS:
# 01: For the Worthy buried Dungeon entrance hall with all dungeon bricks painted
#     FinishGetGoodWorld color 20 (seed 2026 deterministic DeepSkyBlue).
# 02: Lihzahrd Jungle Temple Altar Chamber with exposed LihzahrdBrick painted color 17.
# 03: Floating Sky Island with CorruptGrass (evil grass) replacing normal Grass and
#     Sunplate house intact; FinishGetGoodWorld deterministic Surface3 RedPotion validated.

const CX := 118
const CZ := -26
const TCX := -90
const TCZ := -70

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

func _write_getgood_world_file() -> void:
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
		"GetGoodWorld": true,
		"RemixWorld": false,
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

func _count_id(buf: VoxelBuffer, target: String) -> int:
	var count := 0
	var sz: Vector3i = buf.get_size()
	for z in sz.z:
		for x in sz.x:
			for y in sz.y:
				var m := int(buf.get_voxel(x, y, z, 0))
				if m != 0 and str(progress.GetBlockIdForModel(m)) == target:
					count += 1
	return count

func run() -> void:
	_write_getgood_world_file()
	world = load("res://src/main.tscn").instantiate()
	# Showcase-only: reduce the viewer radius so teleported showcase sites seed their
	# terrain meshes quickly and deterministically under Xvfb.
	var viewer = world.get_node("Player/VoxelViewer")
	viewer.view_distance = 32
	viewer.view_distance_vertical_ratio = 0.5
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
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
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	ui.visible = true
	await create_timer(1.0).timeout
	await process_frame

	var dtop := int(world.DungeonTopY)
	var paint_color := int(world.GetGoodDungeonPaintColorForTest)
	var temple_color := int(world.GetGoodTemplePaintColorForTest)
	var final_style := str(world.GetGoodDungeonPaintFinalStyleForTest)
	var scanned_bricks := int(world.GetGoodDungeonPaintScannedBricksForTest)
	var flags_ok := bool(world.GetGoodWorldActiveForTest) and paint_color == 24 \
		and temple_color == 17 and scanned_bricks > 0 \
		and final_style in ["BlueDungeonBrick", "GreenDungeonBrick", "PinkDungeonBrick"]
	var d_buf := _gen(Vector3i(CX - 16, dtop - 72, CZ - 16), Vector3i(33, 83, 33))
	var dungeon_bricks := _count_id(d_buf, "BlueDungeonBrick") \
		+ _count_id(d_buf, "GreenDungeonBrick") + _count_id(d_buf, "PinkDungeonBrick") \
		+ _count_id(d_buf, "CrackedBlueBrick") + _count_id(d_buf, "CrackedGreenBrick") \
		+ _count_id(d_buf, "CrackedPinkBrick")
	var ttop := int(world.TempleTopY)
	var t_origin := Vector3i(TCX - 15, ttop - 34, TCZ - 15)
	var t_size := Vector3i(31, 36, 31)
	var t_buf := _gen(t_origin, t_size)
	var exposed_temple := 0
	var temple_sample := Vector3i.ZERO
	for z in range(1, t_size.z - 1):
		for x in range(1, t_size.x - 1):
			for y in range(1, t_size.y - 1):
				var m := int(t_buf.get_voxel(x, y, z, 0))
				if m == 0 or str(progress.GetBlockIdForModel(m)) != "LihzahrdBrick":
					continue
				var exposed: bool = int(t_buf.get_voxel(x - 1, y, z, 0)) == 0 \
					or int(t_buf.get_voxel(x + 1, y, z, 0)) == 0 \
					or int(t_buf.get_voxel(x, y - 1, z, 0)) == 0 \
					or int(t_buf.get_voxel(x, y + 1, z, 0)) == 0 \
					or int(t_buf.get_voxel(x, y, z - 1, 0)) == 0 \
					or int(t_buf.get_voxel(x, y, z + 1, 0)) == 0
				if exposed:
					exposed_temple += 1
					if temple_sample == Vector3i.ZERO:
						temple_sample = t_origin + Vector3i(x, y, z)
	var overlay_count := int(player.PaintOverlayBlockCountForTest)
	var dungeon_sample := Vector3i(CX - 5, dtop + 4, CZ - 3)
	var paint_ok: bool = flags_ok \
		and int(player.BlockPaintColorForTest(dungeon_sample)) == paint_color \
		and int(player.BlockPaintColorForTest(temple_sample)) == temple_color \
		and overlay_count == dungeon_bricks + exposed_temple
	var sky_top := int(world.SkyIslandTopY)
	var sky := _gen(Vector3i(96 - 9, sky_top - 1, -96 - 7), Vector3i(19, 4, 15))
	var sky_corrupt := _count_id(sky, "CorruptGrass")
	var sky_normal := _count_id(sky, "Grass")
	var sky_ok := sky_corrupt > 30 and sky_normal == 0
	var surface3_chest: Node = null
	for node in get_nodes_in_group("placed_chest"):
		if is_instance_valid(node) and str(node.ChestKey) == "Surface3":
			surface3_chest = node
			break
	var red_count := int(surface3_chest.CountItem("RedPotion")) if surface3_chest != null else 0
	var chest_ok := red_count == 1

	# Showcase-only interior fill lights.
	var hall_light := OmniLight3D.new()
	hall_light.light_color = Color(1.0, 0.88, 0.68)
	hall_light.light_energy = 3.0
	hall_light.omni_range = 17.0
	hall_light.shadow_enabled = false
	root.add_child(hall_light)
	hall_light.global_position = terrain.to_global(Vector3(CX - 0.5, dtop + 4.5, CZ - 0.5))
	var temple_light := OmniLight3D.new()
	temple_light.light_color = Color(1.0, 0.92, 0.8)
	temple_light.light_energy = 2.8
	temple_light.omni_range = 22.0
	temple_light.shadow_enabled = false
	root.add_child(temple_light)
	temple_light.global_position = terrain.to_global(Vector3(TCX, ttop - 25.0, TCZ))

	# 01: Painted Dungeon entrance hall (DeepPink color 24 overlay from seed 2026 first-column Pink scan).
	await _look_at_site(
		Vector3(CX + 3.9, dtop + 2.4, CZ + 3.9),
		Vector3(CX - 0.5, dtop + 5.2, CZ - 0.5),
		160)
	free_cam.fov = 76.0
	await shot("01_ftw_painted_dungeon_hall")

	# 02: Green-painted Lihzahrd Temple Golem Altar Chamber.
	await _look_at_site(
		Vector3(TCX - 4.0, ttop - 24.5, TCZ - 4.5),
		Vector3(TCX, ttop - 28.5, TCZ),
		220)
	free_cam.fov = 74.0
	await shot("02_ftw_green_lihzahrd_temple")

	# 03: For the Worthy floating Sky Island with CorruptGrass + Sunplate house.
	await _look_at_site(
		Vector3(106.5, sky_top + 5.5, -88.5),
		Vector3(96.0, sky_top + 1.8, -96.0),
		230)
	free_cam.fov = 62.0
	await shot("03_ftw_evil_sky_island")

	var ok := paint_ok and sky_ok and chest_ok
	print("For the Worthy worldgen showcase complete: ok=%s flags=%s paint=%s sky=%s chest=%s color=%d style=%s scanned=%d temple_color=%d dungeon_bricks=%d exposed_temple=%d overlays=%d corrupt_grass=%d normal_grass=%d red=%d" % [
		str(ok), str(flags_ok), str(paint_ok), str(sky_ok), str(chest_ok),
		paint_color, final_style, scanned_bricks, temple_color, dungeon_bricks, exposed_temple, overlay_count,
		sky_corrupt, sky_normal, red_count])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
