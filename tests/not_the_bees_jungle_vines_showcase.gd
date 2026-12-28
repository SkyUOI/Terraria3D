extends SceneTree

# Rendered Vulkan showcase for NOT-THE-BEES-JUNGLE-VINES-PARITY:
# 01: Not the Bees surface close-up of converted JungleVines (Tile 62 cutout,
#     Tiles_62.png) growing above JungleGrass after FinishNotTheBees conversion.
# 02: Wider daytime surface view around the same vine column.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control
var terrain: VoxelTerrain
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

func _write_world_file() -> void:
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
		"RemixWorld": false,
		"NotTheBeesWorld": true,
		"CreatedAt": "2026-01-01",
	}))
	f.close()

func _scan_surface_vines() -> Dictionary:
	var progress = world.get_node("WorldProgress")
	var x0 := -40
	var z0 := -40
	var extent := 81
	var min_s := 100000
	var max_s := -100000
	for z in range(z0, z0 + extent):
		for x in range(x0, x0 + extent):
			var s := int(progress.GetSurfaceHeightAt(x, z))
			min_s = mini(min_s, s)
			max_s = maxi(max_s, s)
	var y0 := min_s - 3
	var sy := max_s - min_s + 8
	var buf := VoxelBuffer.new()
	buf.create(extent, sy, extent)
	terrain.generator.generate_block(buf, Vector3i(x0, y0, z0), 0)
	var counts := {}
	var candidates: Array = []
	var unconverted := 0
	for z in extent:
		for x in extent:
			for y in sy:
				var m := int(buf.get_voxel(x, y, z, 0))
				if m == 0:
					continue
				var id := str(progress.GetBlockIdForModel(m))
				counts[id] = int(counts.get(id, 0)) + 1
				if id == "JungleVines":
					var clear := true
					if x > 1 and x < extent - 2 and z > 1 and z < extent - 2 and y < sy - 2:
						for dz in range(-2, 3):
							for dx in range(-2, 3):
								if dx == 0 and dz == 0:
									continue
								var n := int(buf.get_voxel(x + dx, y, z + dz, 0))
								var nid := str(progress.GetBlockIdForModel(n))
								if nid == "Trunk" or nid == "Leaves":
									clear = false
						if int(buf.get_voxel(x, y + 1, z, 0)) != 0:
							clear = false
					else:
						clear = false
					if clear:
						candidates.append(Vector3i(x0 + x, y0 + y, z0 + z))
				if id == "Vines" and y > 0:
					var below := str(progress.GetBlockIdForModel(int(buf.get_voxel(x, y - 1, z, 0))))
					if below == "JungleGrass" or below == "JungleVines":
						unconverted += 1
	var first_vine: Vector3i = candidates[0] if not candidates.is_empty() else Vector3i.ZERO
	return {"counts": counts, "first_vine": first_vine, "candidates": candidates.size(), "unconverted": unconverted}

func _look_from(local_cam: Vector3, local_target: Vector3, wait_frames: int = 200) -> void:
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

func run() -> void:
	_write_world_file()
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	world = load("res://src/main.tscn").instantiate()
	var viewer = world.get_node("Player/VoxelViewer")
	viewer.view_distance = 28
	viewer.view_distance_vertical_ratio = 0.6
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	terrain = world.get_node("Terrarin")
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
	ui.visible = false
	await create_timer(0.8).timeout
	await process_frame

	var scan := _scan_surface_vines()
	var counts: Dictionary = scan["counts"]
	var vine: Vector3i = scan["first_vine"]
	var ok: bool = int(world.GetBlockModel("JungleVines")) > 0 \
		and int(counts.get("JungleVines", 0)) > 0 \
		and int(scan["unconverted"]) == 0
	if vine != Vector3i.ZERO:
		await _look_from(
			Vector3(vine.x - 2.2, vine.y + 2.2, vine.z + 3.8),
			Vector3(vine.x + 0.5, vine.y + 0.2, vine.z + 0.5),
			220)
		await shot("01_not_the_bees_jungle_vines_closeup")
		await _look_from(
			Vector3(vine.x - 7.0, vine.y + 7.0, vine.z + 10.0),
			Vector3(vine.x + 1.0, vine.y - 1.0, vine.z),
			220)
		await shot("02_not_the_bees_jungle_vines_surface")
	print("Not the Bees JungleVines showcase complete: ok=%s jungleVines=%d unconverted=%d candidates=%d sample=%s size=%s" % [
		str(ok), int(counts.get("JungleVines", 0)), int(scan["unconverted"]), int(scan["candidates"]), str(vine), str(root.size)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
