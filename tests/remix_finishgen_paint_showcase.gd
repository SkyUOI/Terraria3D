extends SceneTree

# Rendered Vulkan showcase for WORLDGEN-REMIX-FINISHREMIX-PAINT-AND-EVIL-SKY:
# 01: Remix Dungeon entrance hall with all brick/cracked types painted DeepPurple 22.
# 02: Remix exposed Lihzahrd Temple bricks painted DeepPurple 22.
# 03: Remix floating Sky Island with LesionBlock clouds and converted SunplateBlock.

const CX := 118
const CZ := -26
const BRICK_IDS := [
	"BlueDungeonBrick", "GreenDungeonBrick", "PinkDungeonBrick",
	"CrackedBlueBrick", "CrackedGreenBrick", "CrackedPinkBrick",
]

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

func _block_id(buf: VoxelBuffer, x: int, y: int, z: int) -> String:
	var m := int(buf.get_voxel(x, y, z, 0))
	return "Air" if m == 0 else str(progress.GetBlockIdForModel(m))

func run() -> void:
	_write_remix_world_file()
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	world = load("res://src/main.tscn").instantiate()
	# Showcase-only: smaller viewer radius avoids loading the full 9-chunk cube at
	# teleported showcase sites so seeded terrain meshes finish promptly.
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

	var flags_ok := bool(world.RemixTerrainActiveForTest) \
		and bool(world.RemixDungeonPaintSeededForTest) \
		and bool(world.RemixTemplePaintSeededForTest) \
		and int(world.RemixFinishPaintColorForXForTest(5)) == 22 \
		and str(world.RemixEvilCloudBlockIdForXForTest(96)) == "LesionBlock"
	var paint_color := 22

	# Dungeon: all six brick/cracked styles painted 22, overlay count matches.
	var dtop := int(world.DungeonTopY)
	var d_origin := Vector3i(CX - 16, dtop - 72, CZ - 16)
	var d_size := Vector3i(33, 83, 33)
	var d_buf := _gen(d_origin, d_size)
	var brick_cells := 0
	var sample_by_style := {}
	for z in d_size.z:
		for x in d_size.x:
			for y in d_size.y:
				var m := int(d_buf.get_voxel(x, y, z, 0))
				if m == 0:
					continue
				var id := str(progress.GetBlockIdForModel(m))
				if id in BRICK_IDS:
					brick_cells += 1
					if not sample_by_style.has(id):
						sample_by_style[id] = d_origin + Vector3i(x, y, z)
	var hall_sample := Vector3i(CX - 5, dtop + 4, CZ - 3)
	var hall_paint := int(player.BlockPaintColorForTest(hall_sample))

	# Temple: all LihzahrdBrick cells, including hidden interior bricks, painted 22.
	var tcx := int(world.TempleCenterX)
	var tcz := int(world.TempleCenterZ)
	var ttop := int(world.TempleTopY)
	var t_origin := Vector3i(tcx - 15, ttop - 34, tcz - 15)
	var t_size := Vector3i(31, 36, 31)
	var t_buf := _gen(t_origin, t_size)
	var temple_bricks := 0
	var exposed_temple := 0
	var temple_sample := Vector3i.ZERO
	var hidden_sample := Vector3i.ZERO
	var hidden_found := false
	for tz_i in range(1, t_size.z - 1):
		for tx_i in range(1, t_size.x - 1):
			for ty_i in range(1, t_size.y - 1):
				var tm := int(t_buf.get_voxel(tx_i, ty_i, tz_i, 0))
				if tm == 0 or str(progress.GetBlockIdForModel(tm)) != "LihzahrdBrick":
					continue
				temple_bricks += 1
				var exposed: bool = int(t_buf.get_voxel(tx_i - 1, ty_i, tz_i, 0)) == 0 \
					or int(t_buf.get_voxel(tx_i + 1, ty_i, tz_i, 0)) == 0 \
					or int(t_buf.get_voxel(tx_i, ty_i - 1, tz_i, 0)) == 0 \
					or int(t_buf.get_voxel(tx_i, ty_i + 1, tz_i, 0)) == 0 \
					or int(t_buf.get_voxel(tx_i, ty_i, tz_i - 1, 0)) == 0 \
					or int(t_buf.get_voxel(tx_i, ty_i, tz_i + 1, 0)) == 0
				if exposed:
					exposed_temple += 1
					if temple_sample == Vector3i.ZERO:
						temple_sample = t_origin + Vector3i(tx_i, ty_i, tz_i)
				elif not hidden_found:
					hidden_found = true
					hidden_sample = t_origin + Vector3i(tx_i, ty_i, tz_i)
	var temple_paint := int(player.BlockPaintColorForTest(temple_sample))
	var hidden_paint := int(player.BlockPaintColorForTest(hidden_sample))
	var overlay_count := int(player.PaintOverlayBlockCountForTest)
	var paint_ok: bool = flags_ok and brick_cells > 1000 and exposed_temple > 200 \
		and temple_bricks > exposed_temple and hall_paint == paint_color \
		and temple_paint == paint_color and hidden_paint == paint_color \
		and hidden_found and overlay_count == brick_cells + temple_bricks
	for style_id in BRICK_IDS:
		if not sample_by_style.has(style_id):
			paint_ok = false
		elif int(player.BlockPaintColorForTest(sample_by_style[style_id])) != paint_color:
			paint_ok = false

	# Sky Island: Cloud/RainCloud/Sunplate converted to LesionBlock in Remix Corruption.
	var sky_top := int(world.SkyIslandTopY)
	var sky_origin := Vector3i(96 - 13, sky_top - 9, -96 - 11)
	var sky_size := Vector3i(27, 17, 23)
	var sky_buf := _gen(sky_origin, sky_size)
	var lesion := 0
	var cloud := 0
	var rain_cloud := 0
	var sunplate := 0
	var evil_grass := 0
	var evil_stone := 0
	var normal_grass := 0
	var normal_stone := 0
	for z in sky_size.z:
		for x in sky_size.x:
			for y in sky_size.y:
				match _block_id(sky_buf, x, y, z):
					"LesionBlock":
						lesion += 1
					"Cloud":
						cloud += 1
					"RainCloud":
						rain_cloud += 1
					"SunplateBlock":
						sunplate += 1
					"CorruptGrass":
						evil_grass += 1
					"Ebonstone":
						evil_stone += 1
					"Grass":
						normal_grass += 1
					"Stone":
						normal_stone += 1
	# FinishRemixWorld also converts all other active sky tiles above worldSurface.
	var sky_ok := lesion > 100 and cloud == 0 and rain_cloud == 0 and sunplate == 0 \
		and evil_grass > 0 and evil_stone > 0 and normal_grass == 0 and normal_stone == 0

	# Showcase-only fill lights for buried Remix dungeon / temple interiors.
	var hall_light := OmniLight3D.new()
	hall_light.light_color = Color(0.82, 0.78, 1.0)
	hall_light.light_energy = 3.0
	hall_light.omni_range = 17.0
	hall_light.shadow_enabled = false
	root.add_child(hall_light)
	hall_light.global_position = terrain.to_global(Vector3(CX - 0.5, dtop + 4.5, CZ - 0.5))
	var temple_light := OmniLight3D.new()
	temple_light.light_color = Color(1.0, 0.94, 0.84)
	temple_light.light_energy = 2.8
	temple_light.omni_range = 22.0
	temple_light.shadow_enabled = false
	root.add_child(temple_light)
	temple_light.global_position = terrain.to_global(Vector3(tcx, ttop - 25.0, tcz))
	var sky_light := OmniLight3D.new()
	sky_light.light_color = Color(1.0, 0.92, 0.95)
	sky_light.light_energy = 2.2
	sky_light.omni_range = 30.0
	sky_light.shadow_enabled = false
	root.add_child(sky_light)
	sky_light.global_position = terrain.to_global(Vector3(96.0, sky_top + 7.0, -96.0))

	# 01: Remix Dungeon entrance hall painted DeepPurple 22.
	await _look_at_site(
		Vector3(CX + 3.9, dtop + 2.4, CZ + 3.9),
		Vector3(CX - 0.5, dtop + 5.2, CZ - 0.5),
		160)
	free_cam.fov = 76.0
	await shot("01_remix_painted_dungeon_hall")

	# 02: Remix painted Lihzahrd Temple.
	await _look_at_site(
		Vector3(tcx - 4.0, ttop - 24.5, tcz - 4.5),
		Vector3(tcx, ttop - 28.5, tcz),
		220)
	free_cam.fov = 74.0
	await shot("02_remix_painted_lihzahrd_temple")

	# 04 (taken after 02): mine a 3x3 patch of the altar chamber wall to expose the
	# hidden interior LihzahrdBrick layer and verify it is also painted DeepPurple 22.
	var cutaway_wall_x := tcx + 10
	var cutaway_removed := 0
	for wy in range(ttop - 27, ttop - 24):
		for wz in range(tcz - 3, tcz):
			var cut_cell := Vector3i(cutaway_wall_x, wy, wz)
			for _hit in range(4):
				if bool(player.HitVoxelWithTool(cut_cell, "CopperPickaxe")):
					cutaway_removed += 1
					break
	var inner_hidden_cell := Vector3i(tcx + 11, ttop - 26, tcz - 2)
	var inner_hidden_paint := int(player.BlockPaintColorForTest(inner_hidden_cell))
	await _look_at_site(
		Vector3(tcx + 4.5, ttop - 25.5, tcz - 2.0),
		Vector3(tcx + 11.0, ttop - 26.0, tcz - 2.0),
		120)
	free_cam.fov = 68.0
	await shot("04_temple_hidden_inner_bricks_cutaway")

	# 03: Remix Sky Island with LesionBlock evil clouds + converted Sunplate.
	await _look_at_site(
		Vector3(106.5, sky_top + 5.5, -88.5),
		Vector3(96.0, sky_top + 1.8, -96.0),
		230)
	free_cam.fov = 62.0
	await shot("03_remix_evil_cloud_sky_island")

	var cutaway_ok := cutaway_removed == 9 and inner_hidden_paint == paint_color
	var ok := paint_ok and sky_ok and cutaway_ok
	print("Remix FinishRemixWorld paint & evil sky showcase complete: ok=%s flags=%s paint=%s sky=%s cutaway=%s color=%d hall=%d bricks=%d temple=%d exposed=%d overlays=%d hidden=%d removed=%d inner=%d lesion=%d cloud=%d rain=%d sunplate=%d" % [
		str(ok), str(flags_ok), str(paint_ok), str(sky_ok), str(cutaway_ok), paint_color,
		hall_paint, brick_cells, temple_bricks, exposed_temple, overlay_count, hidden_paint,
		cutaway_removed, inner_hidden_paint, lesion, cloud, rain_cloud, sunplate])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
