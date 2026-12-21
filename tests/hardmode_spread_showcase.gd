extends SceneTree

# Rendered Vulkan showcase for WORLD-HARDMODE-VSPREAD:
# 01: Hardmode V-strip Hallow arm surface (HallowedGrass / Pearlstone conversion).
# 02: Hardmode V-strip evil arm surface (Corruption or Crimson conversion).
# 03: 3D block diorama of chunk spread, Wood protection & 2-tile Sunflower blocking.
# 04: Clentaminator + Green Solution applied to a mixed-corruption platform (radius 2).
# 05: Terraformer (Clentaminator2) radius 4 clearing the remaining outer ring.
# Run via scripts/capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var cam: Camera3D
var start_ms := 0

func _initialize() -> void:
	start_ms = Time.get_ticks_msec()
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(5):
		await process_frame
	await create_timer(0.4).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func set_camera(pos: Vector3, target: Vector3, fov: float = 56.0, up: Vector3 = Vector3.UP) -> void:
	if cam != null and is_instance_valid(cam):
		cam.queue_free()
	cam = Camera3D.new()
	cam.name = "HardmodeSpreadShowcaseCamera"
	cam.fov = fov
	cam.far = 360.0
	cam.near = 0.05
	scene.add_child(cam)
	cam.global_position = pos
	cam.look_at(target, up)
	cam.make_current()

func wait_process_frames(count: int) -> void:
	for _i in range(count):
		await process_frame

func wait_physics_frames(count: int) -> void:
	for _i in range(count):
		await physics_frame

func set_block(world: Node, tool, cell: Vector3i, block_id: String) -> void:
	tool.set_voxel(cell, world.GetBlockModel(block_id))

func scan_converted(world: Node, progress: Node, side: int, target_ids: Array) -> Dictionary:
	var tool = world.Terrain.get_voxel_tool()
	if tool == null:
		return {}
	var best := {}
	var best_score := -1000000
	for dx in range(-5, 6):
		for z in range(-4, 5):
			var cx: int = side * (72 + dx)
			var surface: int = int(progress.GetSurfaceHeightAt(cx, z)) if progress != null else 50
			for y in range(surface + 4, surface - 20, -1):
				var cell := Vector3i(cx, y, z)
				var model := int(tool.get_voxel(cell))
				if model <= 0:
					continue
				if int(tool.get_voxel(cell + Vector3i(0, 1, 0))) > 0:
					continue
				var id: String = str(progress.GetBlockIdForModel(model))
				if not (id in target_ids):
					continue
				var depth: int = surface - y
				var score: int = -depth * 1000
				if id.ends_with("Grass"):
					score += 1
				if score > best_score:
					best_score = score
					best = {"cell": cell, "id": id, "surface": surface}
	return best

func get_block(world: Node, cell: Vector3i) -> String:
	return world.GetVoxelBlockId(cell)

func run() -> void:
	var world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	scene = world
	player = world.get_node("Player")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	if Time.get_ticks_msec() - start_ms > 20000:
		push_error("Hardmode spread showcase timed out waiting for player.")
		world.queue_free()
		quit(1)
		return
	var spawn_pos := player.global_position
	scene.get_node("SpawnManager/SpawnTimer").stop()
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
	scene.SetWorldDifficulty("Classic")
	scene.DayCycleNode.TimeFrozen = true
	scene.DayCycleNode.SetMinutes(600.0)
	scene.WorldEvents.AutoWeatherEnabled = false
	scene.WorldEvents.set_process(false)
	scene.WorldEvents.SetRain(false)
	Engine.time_scale = 1.0
	await process_frame
	await process_frame

	var wp = scene.get_node_or_null("WorldProgress")
	if wp == null:
		push_error("WorldProgress node missing.")
		world.queue_free()
		quit(1)
		return
	wp.ApplyHardmodeNow()
	wp.set_process(false)
	var hallow_side: int = int(wp.VHallowSide)
	var evil_side: int = int(wp.VEvilSide)
	var evil_name: String = str(wp.PlanEvil)

	# 01. Hallow V-strip arm surface after Hardmode activation.
	var hallow_surface: int = int(wp.GetSurfaceHeightAt(hallow_side * 72, 0))
	player.global_position = scene.Terrain.to_global(
		Vector3(hallow_side * 72 + 0.5, hallow_surface + 2.0, 0.5))
	player.velocity = Vector3.ZERO
	await wait_physics_frames(40)
	await create_timer(1.0).timeout
	await wait_process_frames(40)
	wp.ProcessPendingVStrip(1000000)
	await create_timer(3.0).timeout
	await wait_process_frames(45)
	var hallow_hit := scan_converted(scene, wp, hallow_side, ["HallowedGrass", "Pearlstone", "Pearlsand"])
	var hallow_block := str(hallow_hit.get("id", ""))
	var hallow_cell: Vector3i = hallow_hit.get("cell", Vector3i.ZERO)
	var hallow_target: Vector3 = scene.Terrain.to_global(Vector3(hallow_cell.x + 0.5, hallow_cell.y + 0.5,
		hallow_cell.z + 0.5)) if not hallow_hit.is_empty() else scene.Terrain.to_global(
		Vector3(hallow_side * 72 + 0.5, hallow_surface + 1.0, 0.5))
	player.global_position = hallow_target + Vector3(0.0, 0.0, 1.4)
	set_camera(hallow_target + Vector3(0.0, 5.0, 4.6), hallow_target, 55.0)
	await create_timer(0.6).timeout
	await wait_process_frames(25)
	await shot("01_vstrip_hallow_surface")
	var halo_surf_debug := int(hallow_hit.get("surface", -1))
	print("sh01 hardmode=%s applied=%s hallow_cell=%s block=%s converted=%d side=%d hit_surface=%d target_world=%s player_local=%s" % [
		str(scene.IsHardmode), str(bool(wp.HardmodeApplied)), str(hallow_cell), hallow_block,
		int(wp.HardmodeConvertedCells), hallow_side, halo_surf_debug,
		str(hallow_target), str(scene.Terrain.to_local(player.global_position).floor())])

	# 02. Evil V-strip arm surface (Corruption or Crimson from world seed).
	var evil_surface: int = int(wp.GetSurfaceHeightAt(evil_side * 72, 0))
	player.global_position = scene.Terrain.to_global(
		Vector3(evil_side * 72 + 0.5, evil_surface + 2.0, 0.5))
	player.velocity = Vector3.ZERO
	await wait_physics_frames(40)
	await create_timer(1.0).timeout
	await wait_process_frames(40)
	wp.ProcessPendingVStrip(1000000)
	await create_timer(3.0).timeout
	await wait_process_frames(45)
	var evil_ids := ["CorruptGrass", "Ebonstone"] if evil_name == "Corruption" else ["CrimsonGrass", "Crimstone"]
	var evil_hit := scan_converted(scene, wp, evil_side, evil_ids)
	var evil_block := str(evil_hit.get("id", ""))
	var evil_cell: Vector3i = evil_hit.get("cell", Vector3i.ZERO)
	var evil_target: Vector3 = scene.Terrain.to_global(Vector3(evil_cell.x + 0.5, evil_cell.y + 0.5,
		evil_cell.z + 0.5)) if not evil_hit.is_empty() else scene.Terrain.to_global(
		Vector3(evil_side * 72 + 0.5, evil_surface + 1.0, 0.5))
	player.global_position = evil_target + Vector3(0.0, 0.0, 1.4)
	set_camera(evil_target + Vector3(0.0, 5.0, 4.6), evil_target, 55.0)
	await create_timer(0.6).timeout
	await wait_process_frames(25)
	await shot("02_vstrip_evil_surface")
	print("sh02 evil=%s cell=%s block=%s converted=%d side=%d" % [
		evil_name, str(evil_cell), evil_block, int(wp.HardmodeConvertedCells), evil_side])

	# 03. Spread / Wood / Sunflower 2-tile blocking diorama high above the canopy.
	var stage: Vector3 = spawn_pos + Vector3(0.0, 24.0, -8.0)
	player.global_position = stage
	player.velocity = Vector3.ZERO
	await wait_physics_frames(45)
	await create_timer(2.2).timeout
	await wait_process_frames(50)
	var base := Vector3i(scene.Terrain.to_local(player.global_position).floor())
	var center := base + Vector3i(0, 2, -6)
	var top_y := center.y
	var tool = scene.Terrain.get_voxel_tool()
	var stone_model: int = scene.GetBlockModel("Stone")
	for dx in range(-7, 7):
		for dz in range(-3, 3):
			tool.set_voxel(Vector3i(center.x + dx, top_y - 1, center.z + dz), stone_model)
			tool.set_voxel(Vector3i(center.x + dx, top_y - 2, center.z + dz), stone_model)
			set_block(scene, tool, Vector3i(center.x + dx, top_y, center.z + dz), "Grass")
	# Place the real Sunflower in the air cell directly on top of the platform (no pit).
	var sf_anchor := Vector3i(center.x + 1, top_y + 1, center.z)
	for dx in range(-1, 3):
		for dz in range(-1, 2):
			for dy in range(0, 5):
				tool.set_voxel(Vector3i(sf_anchor.x + dx, sf_anchor.y + dy, sf_anchor.z + dz), 0)
	await process_frame
	player.ClearMainInventory()
	player.GiveItem("Sunflower", 1)
	var used_real_sunflower := false
	if player.SelectItemById("Sunflower"):
		used_real_sunflower = bool(player.PlaceSelectedBlockAt(sf_anchor))
	await process_frame
	if not used_real_sunflower:
		wp.RegisterSunflowerForTest(sf_anchor, Vector2i(2, 4))
	# Open row on the camera-facing front edge: Ebonstone source infects adjacent Stone and
	# Grass, while Wood stays Wood (it is not an infection target).
	var row_z := center.z + 1
	var open_source := Vector3i(center.x - 7, top_y, row_z)
	set_block(scene, tool, open_source, "Ebonstone" if evil_name == "Corruption" else "Crimstone")
	set_block(scene, tool, open_source + Vector3i(1, 0, 0), "Stone")
	set_block(scene, tool, open_source + Vector3i(2, 0, 0), "Grass")
	set_block(scene, tool, open_source + Vector3i(3, 0, 0), "Wood")
	set_block(scene, tool, open_source + Vector3i(3, 1, 0), "Wood")
	set_block(scene, tool, open_source + Vector3i(4, 0, 0), "Grass")
	wp.SpreadAroundCells(open_source + Vector3i(2, 0, 0), 2, 64)
	# Sunflower row: the two-block Stone pillar at x+4 is inside the 2-tile protection
	# band around the (x+1..x+2) footprint, while the source at x+5 lies outside it.
	var sf_source := Vector3i(center.x + 5, top_y, row_z)
	var sf_target := Vector3i(center.x + 4, top_y, row_z)
	set_block(scene, tool, sf_source, "Ebonstone" if evil_name == "Corruption" else "Crimstone")
	set_block(scene, tool, sf_target, "Stone")
	set_block(scene, tool, sf_target + Vector3i(0, 1, 0), "Stone")
	wp.SpreadAroundCells(sf_target, 2, 64)
	await create_timer(1.0).timeout
	await wait_process_frames(40)
	var diorama_target: Vector3 = scene.Terrain.to_global(Vector3(center.x + 0.5, top_y + 0.8, center.z + 0.2))
	set_camera(diorama_target + Vector3(0.0, 4.8, 8.0), diorama_target + Vector3(0.0, -0.2, 0.0), 52.0)
	await create_timer(0.4).timeout
	await wait_process_frames(15)
	await shot("03_spread_sunflower_blocking")
	print("sh03 sunflower_real=%s open_source=%s open_stone=%s open_grass=%s wood=%s far_grass=%s protected_stone=%s blocked_count=%d" % [
		str(used_real_sunflower), get_block(scene, open_source),
		get_block(scene, open_source + Vector3i(1, 0, 0)),
		get_block(scene, open_source + Vector3i(2, 0, 0)), get_block(scene, open_source + Vector3i(3, 0, 0)),
		get_block(scene, open_source + Vector3i(4, 0, 0)), get_block(scene, sf_target),
		int(wp.SunflowerBlockedSpreadCells)])
	print("sh03_pillar target_top=%s target_up=%s wood_up=%s" % [
		get_block(scene, sf_target), get_block(scene, sf_target + Vector3i(0, 1, 0)),
		get_block(scene, open_source + Vector3i(3, 1, 0))])

	# 04. Clentaminator + Green Solution radius-2 purification diorama.
	for node in get_nodes_in_group("floor_models"):
		if is_instance_valid(node) and str(node.FurnitureId) == "Sunflower":
			node.queue_free()
	wp.ClearSunflowersForTest()
	# Clear the 03 wood/stone posts above the top layer so the 04/05 platform is clean.
	for dx in range(-7, 7):
		for dz in range(-3, 3):
			for dy in range(1, 6):
				tool.set_voxel(Vector3i(center.x + dx, top_y + dy, center.z + dz), 0)
	await process_frame
	var infected_mix := ["CorruptGrass", "Ebonstone", "CrimsonGrass", "Crimstone",
		"HallowedGrass", "Pearlstone", "Pearlsand", "Ebonstone", "CorruptGrass",
		"CrimsonGrass", "Pearlstone", "HallowedGrass"]
	for dx in range(-7, 7):
		for dz in range(-3, 3):
			var pick: String = infected_mix[absi(dx * 7 + dz * 11 + dx * dz) % infected_mix.size()]
			set_block(scene, tool, Vector3i(center.x + dx, top_y, center.z + dz), pick)
	set_block(scene, tool, Vector3i(center.x, top_y, center.z), "CorruptGrass")
	await create_timer(0.5).timeout
	await wait_process_frames(25)
	var center_world: Vector3 = scene.Terrain.to_global(
		Vector3(center.x + 0.5, top_y + 0.5, center.z + 0.5))
	player.ClearMainInventory()
	player.GiveItem("Clentaminator", 1)
	player.GiveItem("GreenSolution", 3)
	player.SelectItemById("Clentaminator")
	var pcam: Camera3D = player.get_node("FollowPlayer")
	pcam.global_position = center_world + Vector3(0.0, 4.0, 0.0)
	pcam.look_at(center_world, Vector3(0.0, 0.0, -1.0))
	await physics_frame
	var purified_before := int(wp.PurifiedCells)
	player.UseSelectedItem()
	await process_frame
	var purified_delta := int(wp.PurifiedCells) - purified_before
	var clentaminator_center = get_block(scene, Vector3i(center.x, top_y, center.z))
	var clentaminator_outer = get_block(scene, Vector3i(center.x + 6, top_y, center.z - 3))
	set_camera(center_world + Vector3(0.4, 4.6, 9.0), center_world + Vector3(0.0, 0.1, 0.0), 55.0)
	await create_timer(0.5).timeout
	await wait_process_frames(20)
	await shot("04_clentaminator_purified_platform")
	print("sh04 purified_delta=%d center=%s outer_corner=%s selected_green=%d purified_total=%d" % [
		purified_delta, clentaminator_center, clentaminator_outer,
		int(player.CountInventoryItem("GreenSolution")), int(wp.PurifiedCells)])

	# 05. Terraformer (Clentaminator2) radius 4 removes the wider infected ring.
	player.ClearMainInventory()
	player.GiveItem("Clentaminator2", 1)
	player.GiveItem("GreenSolution", 2)
	player.SelectItemById("Clentaminator2")
	pcam.global_position = center_world + Vector3(0.0, 4.0, 0.0)
	pcam.look_at(center_world, Vector3(0.0, 0.0, -1.0))
	await physics_frame
	var purified_before2 := int(wp.PurifiedCells)
	player.UseSelectedItem()
	await process_frame
	var terra_delta := int(wp.PurifiedCells) - purified_before2
	var terra_near = get_block(scene, Vector3i(center.x + 3, top_y, center.z + 2))
	var terra_corner = get_block(scene, Vector3i(center.x + 6, top_y, center.z - 3))
	set_camera(center_world + Vector3(0.4, 4.6, 9.0), center_world + Vector3(0.0, 0.1, 0.0), 55.0)
	await create_timer(0.5).timeout
	await wait_process_frames(20)
	await shot("05_terraformer_purified_platform")
	print("sh05 purified_delta=%d radius4_cell=%s corner=%s selected_green=%d purified_total=%d" % [
		terra_delta, terra_near, terra_corner,
		int(player.CountInventoryItem("GreenSolution")), int(wp.PurifiedCells)])

	print("Hardmode V-strip/spread showcase passed: hallow=%s evil=%s sunflower=%s clentaminator=%d terraformer=%d" % [
		hallow_block, evil_block, str(used_real_sunflower), purified_delta, terra_delta])
	world.queue_free()
	await create_timer(0.2).timeout
	quit(0)
