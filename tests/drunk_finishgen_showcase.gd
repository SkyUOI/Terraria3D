extends SceneTree

# Rendered Vulkan showcase for WORLDGEN-FINISHGEN-COLUMN-SCAN-PAINT-AND-DRUNK-TEMPLE-COLOR:
# 01: Buried Drunk Dungeon entrance hall with all dungeon bricks painted by the
#     column-scanned FinishDrunkGen color.
# 02: Painted pink-brick catacomb vault with its Dungeon Gold Chest.
# 03: Exposed Lihzahrd Temple bricks painted color 16 by FinishDrunkGen.
# 04: Surface2 wooden chest opened showing the Drunk-world RedPotion (ItemID 678) with tooltip.

const CX := 118
const CZ := -26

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

func _move_mouse(pos: Vector2) -> void:
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	Input.warp_mouse(pos)
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	Input.parse_input_event(motion)
	root.push_input(motion, true)
	await process_frame
	await process_frame

func _look_at_site(local_cam: Vector3, local_target: Vector3, wait_frames: int = 180) -> void:
	player.global_position = terrain.to_global(local_target + Vector3(0, 1.5, 0))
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

func run() -> void:
	_write_drunk_world_file()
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
			if str(npc.TypeId) != "OldMan":
				npc.visible = false
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	ui.visible = true
	await create_timer(1.0).timeout
	await process_frame

	var dtop := int(world.DungeonTopY)
	var paint_color := int(world.DrunkDungeonPaintColorForTest)
	var expected_color := 18 # seed 5162020 deterministic FinishDrunkGen column scan
	var flags_ok := bool(world.DrunkWorldActiveForTest) and paint_color == expected_color
	var final_style := str(world.DrunkDungeonPaintFinalStyleForTest)
	var scanned_bricks := int(world.DrunkDungeonPaintScannedBricksForTest)
	# Sample one painted BlueDungeonBrick cell in the entrance hall.
	var hall_sample := Vector3i(CX - 5, dtop + 4, CZ - 3)
	var hall_sample_paint := int(player.BlockPaintColorForTest(hall_sample))
	var dungeon_origin := Vector3i(CX - 16, dtop - 72, CZ - 16)
	var dungeon_buf := _gen(dungeon_origin, Vector3i(33, 83, 33))
	var brick_count := 0
	for z in 33:
		for x in 33:
			for y in 83:
				var m := int(dungeon_buf.get_voxel(x, y, z, 0))
				if m == 0:
					continue
				var id := str(progress.GetBlockIdForModel(m))
				if id in [
					"BlueDungeonBrick", "GreenDungeonBrick", "PinkDungeonBrick",
					"CrackedBlueBrick", "CrackedGreenBrick", "CrackedPinkBrick",
				]:
					brick_count += 1
	# FinishDrunkGen paints exposed LihzahrdBrick (TileID 226) with color 16.
	var temple_color := int(world.DrunkTemplePaintColorForTest)
	var tcx := int(world.TempleCenterX)
	var tcz := int(world.TempleCenterZ)
	var ttop := int(world.TempleTopY)
	var t_origin := Vector3i(tcx - 15, ttop - 34, tcz - 15)
	var t_size := Vector3i(31, 36, 31)
	var t_buf := _gen(t_origin, t_size)
	var exposed_temple := 0
	var temple_sample := Vector3i.ZERO
	for tz_i in range(1, t_size.z - 1):
		for tx_i in range(1, t_size.x - 1):
			for ty_i in range(1, t_size.y - 1):
				var tm := int(t_buf.get_voxel(tx_i, ty_i, tz_i, 0))
				if tm == 0 or str(progress.GetBlockIdForModel(tm)) != "LihzahrdBrick":
					continue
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
	var temple_ok: bool = temple_color == 16 and exposed_temple > 200 \
		and int(player.BlockPaintColorForTest(temple_sample)) == 16
	var overlay_count := int(player.PaintOverlayBlockCountForTest)
	var paint_ok: bool = flags_ok and hall_sample_paint == paint_color \
		and brick_count > 1000 and overlay_count == brick_count + exposed_temple \
		and temple_ok and scanned_bricks > 0 \
		and final_style in ["BlueDungeonBrick", "GreenDungeonBrick", "PinkDungeonBrick"]
	var surface2_chest: Node = null
	var surface1_chest: Node = null
	for node in get_nodes_in_group("placed_chest"):
		if not is_instance_valid(node):
			continue
		if str(node.ChestKey) == "Surface2":
			surface2_chest = node
		elif str(node.ChestKey) == "Surface1":
			surface1_chest = node
	var red_count := int(surface2_chest.CountItem("RedPotion")) if surface2_chest != null else 0
	var legs_count := int(surface1_chest.CountItem("MoonLordLegs")) if surface1_chest != null else 0
	var chest_ok := red_count == 1 and legs_count == 1
	player.visible = false
	player.set_physics_process(false)

	# Showcase-only fill lights for buried dungeon hall and pink vault interiors.
	var hall_light := OmniLight3D.new()
	hall_light.light_color = Color(0.8, 0.92, 1.0)
	hall_light.light_energy = 2.8
	hall_light.omni_range = 17.0
	hall_light.shadow_enabled = false
	root.add_child(hall_light)
	hall_light.global_position = terrain.to_global(Vector3(CX - 0.5, dtop + 4.5, CZ - 0.5))
	var pink_vault_y := dtop - 38
	var vault_light := OmniLight3D.new()
	vault_light.light_color = Color(1.0, 0.86, 0.72)
	vault_light.light_energy = 3.0
	vault_light.omni_range = 15.0
	vault_light.shadow_enabled = false
	root.add_child(vault_light)
	vault_light.global_position = terrain.to_global(Vector3(CX - 8 + 0.5, pink_vault_y + 3.6, CZ + 6 + 0.5))
	var temple_light := OmniLight3D.new()
	temple_light.light_color = Color(1.0, 0.92, 0.8)
	temple_light.light_energy = 2.8
	temple_light.omni_range = 22.0
	temple_light.shadow_enabled = false
	root.add_child(temple_light)
	temple_light.global_position = terrain.to_global(Vector3(tcx, ttop - 25.0, tcz))

	# 01: Painted buried Dungeon entrance hall (teal-painted blue bricks + Old Man + tree shaft).
	await _look_at_site(
		Vector3(CX + 3.9, dtop + 2.4, CZ + 3.9),
		Vector3(CX - 0.5, dtop + 5.2, CZ - 0.5),
		160)
	free_cam.fov = 76.0
	await shot("01_drunk_painted_dungeon_hall")

	# 02: Painted Pink Dungeon vault with its Gold Chest.
	await _look_at_site(
		Vector3(CX - 8 + 4.3, pink_vault_y + 4.4, CZ + 6 + 3.3),
		Vector3(CX - 8 + 0.5, pink_vault_y + 2.0, CZ + 6 + 0.5),
		120)
	free_cam.fov = 74.0
	await shot("02_drunk_painted_pink_vault_chest")

	# 03: Exposed Lihzahrd Temple bricks painted Drunk color 16.
	await _look_at_site(
		Vector3(tcx - 4.0, ttop - 24.5, tcz - 4.5),
		Vector3(tcx, ttop - 28.5, tcz),
		220)
	free_cam.fov = 74.0
	await shot("03_drunk_painted_lihzahrd_temple")

	# 04: Surface2 chest opened showing Drunk FinishDrunkGen RedPotion tooltip.
	if surface2_chest != null:
		var cp: Vector3 = surface2_chest.global_position
		var local_chest: Vector3 = terrain.to_local(cp)
		await _look_at_site(
			local_chest + Vector3(3.6, 2.6, 4.2),
			local_chest + Vector3(0.0, 0.8, 0.0),
			120)
		free_cam.fov = 62.0
		ui.OpenChest(surface2_chest)
		await process_frame
		ui.RefreshAllHud()
		await process_frame
		# Surface chests store primary surface loot in slot 0; FinishDrunkGen adds
		# RedPotion into the next empty slot (slot 1).
		var slot := ui.find_child("ChestSlot_1", true, false) as Control
		if slot != null:
			await _move_mouse(slot.get_global_rect().get_center())
		await shot("04_drunk_surface2_redpotion_chest")
		var tooltip := ui.find_child("Tooltip", true, false) as Control
		var tooltip_ok: bool = tooltip != null and tooltip.visible and tooltip.is_visible_in_tree()
		print("Drunk FinishDrunkGen showcase complete: ok=%s paint=%s temple=%s chest=%s tooltip=%s color=%d style=%s scanned=%d sample=%d bricks=%d exposed=%d overlays=%d temple_color=%d red=%d legs=%d" % [
			str(paint_ok and chest_ok and tooltip_ok), str(paint_ok), str(temple_ok), str(chest_ok), str(tooltip_ok),
			paint_color, final_style, scanned_bricks, hall_sample_paint, brick_count, exposed_temple,
			overlay_count, temple_color, red_count, legs_count])
		world.queue_free()
		await create_timer(0.3).timeout
		quit(0 if paint_ok and chest_ok and tooltip_ok else 1)
		return
	print("Drunk FinishDrunkGen showcase failed: missing Surface2 chest")
	world.queue_free()
	await create_timer(0.3).timeout
	quit(1)
