extends SceneTree

# Rendered showcase for MINING-PALM-TRUNK-FRAME-PARITY:
# Shows a naturally generated ocean-beach palm tree with the blocking base
# PalmTrunk model (vanilla TileID 323 frameX 66) and thinner non-blocking
# TreeBranchOrRoot frame alias models on upper trunk cells.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control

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

func run() -> void:
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	await create_timer(1.5).timeout
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for enemy in get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	ui.visible = false
	player.visible = false
	player.set_physics_process(false)

	var palm_base := int(world.GetBlockModel("PalmTrunk"))
	var palm_upper := int(world.GetBlockFrameVariantModel("PalmTrunk", 1))
	var progress = world.get_node("WorldProgress")
	var ocean_start := int(progress.OceanStartX)
	var gen_origin := Vector3i(ocean_start - 4, 20, -32)
	var gen_size := Vector3i(32, 48, 64)
	var buf := VoxelBuffer.new()
	buf.create(gen_size.x, gen_size.y, gen_size.z)
	world.Terrain.generator.generate_block(buf, gen_origin, 0)
	var found := false
	var base := Vector3i.ZERO
	var best_abs_z := 1 << 30
	for z in gen_size.z:
		for x in gen_size.x:
			for y in range(0, gen_size.y - 3):
				if int(buf.get_voxel(x, y, z, 0)) != palm_base:
					continue
				if int(buf.get_voxel(x, y + 1, z, 0)) != palm_upper:
					continue
				if int(buf.get_voxel(x, y + 2, z, 0)) != palm_upper:
					continue
				var candidate := gen_origin + Vector3i(x, y, z)
				if abs(candidate.z) < best_abs_z:
					best_abs_z = abs(candidate.z)
					base = candidate
					found = true
	if not found:
		print("PALM_TRUNK_FRAME_SHOWCASE found=false")
		quit(1)
		return
	player.global_position = world.Terrain.to_global(Vector3(base.x + 0.5, base.y + 3.0, base.z + 0.5))
	await create_timer(8.0).timeout
	for _i in range(60):
		await physics_frame
	var live_tool = world.Terrain.get_voxel_tool()
	var live_palm_base := int(live_tool.get_voxel(base))
	var live_scan_found := false
	var live_best := Vector3i.ZERO
	var live_best_dist := 1 << 30
	for z in range(base.z - 8, base.z + 9):
		for x in range(base.x - 8, base.x + 9):
			for y in range(base.y - 12, base.y + 13):
				if int(live_tool.get_voxel(Vector3i(x, y, z))) != palm_base:
					continue
				if int(live_tool.get_voxel(Vector3i(x, y + 1, z))) != palm_upper:
					continue
				var dist: int = absi(x - base.x) + absi(z - base.z)
				if dist < live_best_dist:
					live_best_dist = dist
					live_best = Vector3i(x, y, z)
					live_scan_found = true
	live_tool = null
	if live_scan_found:
		base = live_best

	var cam := Camera3D.new()
	cam.fov = 46.0
	cam.near = 0.05
	world.add_child(cam)
	var center: Vector3 = world.Terrain.to_global(Vector3(base.x + 0.5, base.y + 3.0, base.z + 0.5))
	cam.global_position = center + Vector3(0.0, 0.4, 3.8)
	cam.look_at(center, Vector3.UP)
	var follow_cam := player.get_node_or_null("FollowPlayer") as Camera3D
	if follow_cam != null:
		follow_cam.current = false
	cam.current = true
	var fill := OmniLight3D.new()
	fill.light_color = Color(0.96, 0.97, 1.0)
	fill.light_energy = 2.4
	fill.omni_range = 10.0
	fill.shadow_enabled = false
	world.add_child(fill)
	fill.global_position = center + Vector3(0.0, 1.2, 2.5)
	await create_timer(1.0).timeout
	for _i in range(10):
		await process_frame
	await shot("01_palm_trunk_frames")
	print("PALM_TRUNK_FRAME_SHOWCASE found=%s live_base=%d live_scan_found=%s base=%s base_model=%d upper_model=%d current_cam=%s" % [
		str(found), live_palm_base, str(live_scan_found), str(base), palm_base, palm_upper, str(root.get_camera_3d() == cam)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
