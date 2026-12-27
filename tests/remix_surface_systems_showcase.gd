extends SceneTree

# Rendered Vulkan showcase for REMIX-SURFACE-SYSTEMS-PARITY:
# 01: Remix relocated surface meteor crater with embedded Meteorite blocks.
# 02: Relocated Remix ocean shore with Sleeping Angler (NPC 376) bound town NPC.
# 03: Remix Hardmode V-strip generated around the relocated surface band.

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control
var terrain: Node
var progress: Node
var free_cam: Camera3D
var fill_lights: Array = []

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

func _clear_fill_lights() -> void:
	for l in fill_lights:
		if is_instance_valid(l):
			l.queue_free()
	fill_lights.clear()

func _add_fill_light(local_pos: Vector3, color: Color, energy: float, light_range: float) -> void:
	var light := OmniLight3D.new()
	light.light_color = color
	light.light_energy = energy
	light.omni_range = light_range
	light.shadow_enabled = false
	root.add_child(light)
	light.global_position = terrain.to_global(local_pos)
	fill_lights.append(light)

func _ensure_cam() -> void:
	if free_cam == null:
		free_cam = Camera3D.new()
		free_cam.name = "RemixSurfaceSystemsShowcaseCamera"
		free_cam.near = 0.05
		root.add_child(free_cam)
	free_cam.current = true

func _frame_camera(local_cam: Vector3, local_target: Vector3, fov: float) -> void:
	_ensure_cam()
	free_cam.fov = fov
	free_cam.global_position = terrain.to_global(local_cam)
	free_cam.look_at(terrain.to_global(local_target), Vector3.UP)

func _wait_surface_load(center: Vector3i, expected_ids: Array, max_frames: int = 360) -> bool:
	player.global_position = terrain.to_global(Vector3(center.x + 0.5, center.y + 2.5, center.z + 0.5))
	for _i in range(max_frames):
		await physics_frame
		var id := str(world.GetVoxelBlockId(center))
		if id in expected_ids:
			return true
	return false

func _go_to_site(local_target: Vector3, local_cam: Vector3, fov: float, wait_frames: int = 230) -> void:
	player.global_position = terrain.to_global(local_target + Vector3(0, 1.5, 0))
	_frame_camera(local_cam, local_target, fov)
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

func _count_ids(origin: Vector3i, size: Vector3i, ids: Array) -> int:
	var buf := _gen(origin, size)
	var sz: Vector3i = buf.get_size()
	var total := 0
	for z in sz.z:
		for x in sz.x:
			for y in sz.y:
				var m := int(buf.get_voxel(x, y, z, 0))
				if m != 0 and str(progress.GetBlockIdForModel(m)) in ids:
					total += 1
	return total

func run() -> void:
	_write_remix_world_file()
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	world = load("res://src/main.tscn").instantiate()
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

	var playable := int(progress.GetPlayableSurfaceHeightAt(0, 0))
	var surface_ready := await _wait_surface_load(Vector3i(0, playable, 0), ["Grass", "Dirt"])
	var remix_ok := bool(world.RemixTerrainActiveForTest) and playable == -170 and surface_ready

	# 01: Remix surface meteor crater.
	_clear_fill_lights()
	var meteor_ok: bool = bool(world.WorldEvents.DropMeteor())
	var center: Vector3i = world.WorldEvents.LastMeteorCenter
	var sample: Vector3i = world.WorldEvents.LastMeteorSampleCell
	var meteor_blocks := int(world.WorldEvents.LastMeteorBlockCount)
	meteor_ok = meteor_ok and meteor_blocks > 10 \
		and center.y == int(progress.GetPlayableSurfaceHeightAt(center.x, center.z)) \
		and str(world.GetVoxelBlockId(sample)) == "Meteorite"
	_add_fill_light(Vector3(center.x, center.y + 12.0, center.z), Color(1.0, 0.72, 0.48), 5.0, 46.0)
	await _go_to_site(
		Vector3(center.x, center.y + 1.5, center.z),
		Vector3(center.x + 16.0, center.y + 15.0, center.z + 22.0), 64.0, 230)
	meteor_ok = meteor_ok and str(world.GetVoxelBlockId(sample)) == "Meteorite"
	await shot("01_remix_surface_meteor_crater")

	# 02: Relocated Remix ocean with Sleeping Angler on the shore.
	_clear_fill_lights()
	var angler_site: Vector3 = world.GetBoundTownNpcSpawnSite("SleepingAngler")
	var angler_local: Vector3 = terrain.to_local(angler_site)
	var ocean_floor_cell := Vector3i(int(floor(angler_local.x)), int(progress.GetPlayableSurfaceHeightAt(
		int(floor(angler_local.x)), int(floor(angler_local.z)))), 0)
	var angler_site_valid: bool = bool(world.CanSpawnBoundTownNpcAt("SleepingAngler", angler_site))
	var old_angler_pos: Vector3 = terrain.to_global(Vector3(
		angler_local.x, progress.GetSurfaceHeightAt(int(floor(angler_local.x)), 0) + 2.1, 0.5))
	var old_angler_valid: bool = bool(world.CanSpawnBoundTownNpcAt("SleepingAngler", old_angler_pos))
	var angler = world.SpawnBoundTownNpcAt("SleepingAngler", angler_site, true)
	if angler != null:
		angler.set_physics_process(false)
		angler.global_position = angler_site
		angler.visible = true
	_add_fill_light(Vector3(angler_local.x - 1.0, angler_local.y + 10.0, 1.0), Color(0.72, 0.86, 1.0), 4.8, 42.0)
	await _go_to_site(
		Vector3(angler_local.x - 2.0, angler_local.y - 1.0, 1.0),
		Vector3(angler_local.x - 11.0, angler_local.y + 8.0, 13.0), 64.0, 250)
	var ocean_ready := str(world.GetVoxelBlockId(ocean_floor_cell)) in [
		"Sand", "Dirt", "Grass", "Sandstone",
		"EbonsandBlock", "CorruptSandstone", "CrimsandBlock", "CrimsonSandstone"]
	var angler_ok: bool = angler != null and angler_site_valid and not old_angler_valid
	await shot("02_remix_ocean_sleeping_angler")

	# 03: Remix Hardmode V-strip generated around the relocated surface band.
	_clear_fill_lights()
	if angler != null and is_instance_valid(angler):
		angler.visible = false
	var hallow_side := int(progress.VHallowSide)
	# The V-strip crosses the surface at x = +/-72 (72 -> 0 over 150 depth).
	var hx := hallow_side * 71
	var surf_h := int(progress.GetPlayableSurfaceHeightAt(hx, 0))
	var hallow_origin := Vector3i(hx - 7, surf_h - 8, -4)
	var chunk_size := Vector3i(15, 12, 9)
	var hallow_ids := ["HallowedGrass", "Pearlstone", "Pearlsand"]
	progress.ApplyHardmodeNow()
	progress.set_process(false)
	_add_fill_light(Vector3(hx, surf_h + 10.0, 0), Color(0.86, 1.0, 0.96), 5.0, 40.0)
	await _go_to_site(
		Vector3(hx, surf_h + 2.0, 0.0),
		Vector3(hx + hallow_side * 11.0, surf_h + 10.5, 14.0), 62.0, 250)
	var vstrip_ready := str(world.GetVoxelBlockId(Vector3i(hx, surf_h, 0))) in [
		"Grass", "Dirt", "HallowedGrass", "Pearlstone", "Ebonstone", "CorruptGrass", "Crimstone", "CrimsonGrass"]
	var hallow_blocks := _count_ids(hallow_origin, chunk_size, hallow_ids)
	var vstrip_ok: bool = bool(progress.PlanHardmodeActive) and hallow_blocks > 0
	await shot("03_remix_hardmode_v_strip_surface")

	var ok: bool = remix_ok and meteor_ok and ocean_ready and angler_ok and vstrip_ready and vstrip_ok
	print("Remix surface systems showcase complete: ok=%s remix=%s meteor=%s ocean=%s angler=%s vstrip=%s playable=%d meteor_center=%s meteor_blocks=%d angler_local=(%.1f,%.1f,%.1f) hallow_blocks=%d" % [
		str(ok), str(remix_ok), str(meteor_ok), str(ocean_ready), str(angler_ok),
		str(vstrip_ok), playable, str(center), meteor_blocks,
		angler_local.x, angler_local.y, angler_local.z, hallow_blocks])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
