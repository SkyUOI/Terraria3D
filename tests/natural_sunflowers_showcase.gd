extends SceneTree

# Rendered Vulkan showcase for WORLDGEN-NATURAL-SUNFLOWERS:
# 01: Normal world natural surface Sunflower furniture on Forest Grass (SunflowersPart2).
# 02: Remix world natural Sunflower on the relocated surface band Grass (SpreadingGrass).

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control
var terrain: Node
var progress: Node
var free_cam: Camera3D
var fill_light: OmniLight3D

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

func _write_world_file(remix: bool) -> void:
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
		"RemixWorld": remix,
		"CreatedAt": "2026-01-01",
	}))
	f.close()

func _boot_world(remix: bool) -> bool:
	_write_world_file(remix)
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	world = load("res://src/main.tscn").instantiate()
	var viewer = world.get_node("Player/VoxelViewer")
	viewer.view_distance = 36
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
	return settled

func _sunflowers() -> Array:
	var nodes: Array = []
	for node in get_nodes_in_group("floor_models"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() \
				and str(node.FurnitureId) == "Sunflower" and node.get_parent() == world:
			nodes.append(node)
	nodes.sort_custom(func(a, b):
		var pa: Vector3i = a.VoxelPos
		var pb: Vector3i = b.VoxelPos
		return pa.x * pa.x + pa.z * pa.z < pb.x * pb.x + pb.z * pb.z)
	return nodes

func _flower_visibility_score(anchor: Vector3i) -> int:
	var origin := Vector3i(anchor.x - 11, anchor.y - 2, anchor.z - 11)
	var size := Vector3i(23, 16, 23)
	var buf := VoxelBuffer.new()
	buf.create(size.x, size.y, size.z)
	terrain.generator.generate_block(buf, origin, 0)
	var cam := Vector3i(anchor.x + 7, anchor.y + 5, anchor.z + 8)
	if cam.x < origin.x or cam.y < origin.y or cam.z < origin.z \
			or cam.x >= origin.x + size.x or cam.y >= origin.y + size.y or cam.z >= origin.z + size.z:
		return -1
	if int(buf.get_voxel(cam.x - origin.x, cam.y - origin.y, cam.z - origin.z, 0)) != 0:
		return -1
	for target_off in [Vector3i(0, 1, 0), Vector3i(1, 1, 0), Vector3i(0, 3, 0), Vector3i(1, 3, 0)]:
		var target: Vector3i = anchor + target_off
		var delta := Vector3(target - cam)
		var steps := maxi(absi(delta.x), maxi(absi(delta.y), absi(delta.z))) * 2
		for i in range(1, steps):
			var p := Vector3(cam).lerp(Vector3(target), float(i) / float(steps)).floor()
			var cell := Vector3i(int(p.x), int(p.y), int(p.z))
			if cell.x < origin.x or cell.y < origin.y or cell.z < origin.z \
					or cell.x >= origin.x + size.x or cell.y >= origin.y + size.y or cell.z >= origin.z + size.z:
				continue
			if int(buf.get_voxel(cell.x - origin.x, cell.y - origin.y, cell.z - origin.z, 0)) == 0:
				continue
			if cell.x >= anchor.x and cell.x <= anchor.x + 1 \
					and cell.y >= anchor.y and cell.y <= anchor.y + 3 and cell.z == anchor.z:
				continue
			return -1
	var blocked := 0
	for dz in range(-5, 6):
		for dx in range(-5, 6):
			for dy in range(2, 10):
				var cell := anchor + Vector3i(dx, dy, dz)
				if cell.x < origin.x or cell.y < origin.y or cell.z < origin.z \
						or cell.x >= origin.x + size.x or cell.y >= origin.y + size.y or cell.z >= origin.z + size.z:
					continue
				if cell.x >= anchor.x and cell.x <= anchor.x + 1 and dy <= 4 and dz == 0:
					continue
				if int(buf.get_voxel(cell.x - origin.x, cell.y - origin.y, cell.z - origin.z, 0)) != 0:
					blocked += 1
	return 2000 - blocked

func _pick_flower(nodes: Array, max_candidates: int) -> Node:
	var best: Node = nodes[0]
	var best_score := -99999
	var checked := 0
	for node in nodes:
		if checked >= max_candidates:
			break
		checked += 1
		var score := _flower_visibility_score(node.VoxelPos)
		if score > best_score:
			best_score = score
			best = node
		if score >= 2000:
			break
	return best

func _slice_valid(anchor: Vector3i) -> bool:
	var buf := VoxelBuffer.new()
	buf.create(2, 6, 1)
	terrain.generator.generate_block(buf, Vector3i(anchor.x, anchor.y - 2, anchor.z), 0)
	for lx in 2:
		if str(progress.GetBlockIdForModel(int(buf.get_voxel(lx, 1, 0, 0)))) != "Grass":
			return false
		for ly in range(2, 6):
			if int(buf.get_voxel(lx, ly, 0, 0)) != 0:
				return false
	return true

func _look_at_flower(node: Node, remix: bool) -> void:
	var anchor: Vector3i = node.VoxelPos
	var target := Vector3(anchor.x + 1.0, anchor.y + 1.7, anchor.z + 0.5)
	player.global_position = terrain.to_global(Vector3(anchor.x + 0.5, anchor.y + 1.5, anchor.z + 0.5))
	if free_cam == null:
		free_cam = Camera3D.new()
		free_cam.name = "NaturalSunflowersShowcaseCamera"
		free_cam.near = 0.05
		root.add_child(free_cam)
	free_cam.current = true
	free_cam.fov = 58.0
	var back := Vector3(6.5, 3.6, 7.5)
	free_cam.global_position = terrain.to_global(target + back)
	free_cam.look_at(terrain.to_global(target), Vector3.UP)
	for _i in range(200):
		await physics_frame
	if remix:
		if fill_light == null:
			fill_light = OmniLight3D.new()
			fill_light.light_color = Color(1.0, 0.88, 0.68)
			fill_light.omni_range = 34.0
			fill_light.shadow_enabled = false
			root.add_child(fill_light)
		fill_light.light_energy = 3.2
		fill_light.global_position = terrain.to_global(target + Vector3(3.0, 5.0, 4.0))
	world.Lighting.RebuildNow()
	for _i in range(25):
		await physics_frame

func _dispose_world() -> void:
	if is_instance_valid(world):
		world.queue_free()
	await create_timer(0.25).timeout
	preload("res://tests/gdunit/WorldCleanup.cs").new().Drain()
	await process_frame

func run() -> void:
	# 01: Normal world natural surface sunflower.
	var normal_settled := await _boot_world(false)
	await create_timer(0.8).timeout
	await process_frame
	var normal_nodes := _sunflowers()
	var normal_ok := normal_settled and not bool(world.RemixTerrainActiveForTest) \
		and normal_nodes.size() > 0
	var normal_pos := Vector3i.ZERO
	var normal_slice_ok := false
	if normal_nodes.size() > 0:
		var node: Node = _pick_flower(normal_nodes, 12)
		normal_pos = node.VoxelPos
		normal_slice_ok = _slice_valid(normal_pos) \
			and normal_pos.y == int(progress.GetPlayableSurfaceHeightAt(normal_pos.x, normal_pos.z)) + 1
		normal_ok = normal_ok and normal_slice_ok
		await _look_at_flower(node, false)
		await shot("01_normal_natural_sunflower")
	print("Natural sunflowers normal shot: count=%d pos=%s slice_ok=%s ok=%s" % [
		normal_nodes.size(), str(normal_pos), str(normal_slice_ok), str(normal_ok)])
	await _dispose_world()

	# 02: Remix relocated surface band natural sunflower.
	var remix_settled := await _boot_world(true)
	await create_timer(0.8).timeout
	await process_frame
	var remix_nodes := _sunflowers()
	var remix_ok := remix_settled and bool(world.RemixTerrainActiveForTest) \
		and remix_nodes.size() > 0
	var remix_pos := Vector3i.ZERO
	var remix_slice_ok := false
	if remix_nodes.size() > 0:
		var node: Node = _pick_flower(remix_nodes, 12)
		remix_pos = node.VoxelPos
		remix_slice_ok = _slice_valid(remix_pos) \
			and remix_pos.y == int(progress.GetPlayableSurfaceHeightAt(remix_pos.x, remix_pos.z)) + 1 \
			and remix_pos.y < -100
		remix_ok = remix_ok and remix_slice_ok
		await _look_at_flower(node, true)
		await shot("02_remix_natural_sunflower")
	print("Natural sunflowers remix shot: count=%d pos=%s slice_ok=%s ok=%s" % [
		remix_nodes.size(), str(remix_pos), str(remix_slice_ok), str(remix_ok)])

	var ok: bool = normal_ok and remix_ok
	print("Natural sunflowers showcase complete: ok=%s normal_count=%d remix_count=%d normal_pos=%s remix_pos=%s" % [
		str(ok), normal_nodes.size(), remix_nodes.size(), str(normal_pos), str(remix_pos)])
	await _dispose_world()
	quit(0 if ok else 1)
