extends SceneTree

# Offscreen visual showcase for Plan B (vanilla 1.4.8.5 normal world opening +
# distinct seed-varied terrain across newly created worlds).
# Run via: bash scripts/capture-game.sh vanilla_opening_1280x720 tests/vanilla_opening_multiworld_showcase.gd 1280x720

func _initialize() -> void:
	call_deferred("_run")

func _write_wld(world_name: String, seed_val: int, size_name: String) -> void:
	var wld_path := ProjectSettings.globalize_path("user://Worlds/%s.wld" % world_name)
	var state_path := ProjectSettings.globalize_path("user://Worlds/%s/world_state.json" % world_name)
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var f := FileAccess.open(wld_path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": world_name,
		"Seed": seed_val,
		"WorldSize": size_name,
		"Difficulty": "Classic",
		"WorldEvil": "Corruption",
		"CreatedAt": "2026-12-30",
	}))
	f.close()

func _capture_world(out_dir: String, world_name: String, seed_val: int, size_name: String, filename: String) -> void:
	_write_wld(world_name, seed_val, size_name)
	var world: Node = load("res://src/main.tscn").instantiate()
	world.WorldName = world_name
	root.add_child(world)
	current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	for _i in range(400):
		await physics_frame
		if player.is_on_floor():
			break
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	world.get_node("SpawnManager/SpawnTimer").stop()
	var guide: Node3D = null
	var npc_names: Array[String] = []
	for npc in get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc_names.append(str(npc.TypeId))
			if str(npc.TypeId) == "Guide":
				guide = npc
	var cam := Camera3D.new()
	world.add_child(cam)
	cam.fov = 65.0
	var focus: Vector3 = player.global_position + Vector3(1.5, 0.8, -1.5)
	if guide != null:
		focus = (player.global_position + guide.global_position) * 0.5 + Vector3(0.0, 0.8, 0.0)
	cam.global_position = focus + Vector3(-5.5, 5.2, 8.5)
	cam.look_at(focus)
	cam.make_current()
	for _i in range(75):
		await process_frame
	await RenderingServer.frame_post_draw
	var img: Image = root.get_viewport().get_texture().get_image()
	var out_path := out_dir.path_join(filename)
	img.save_png(out_path)
	var progress = world.get_node("WorldProgress")
	print("[Showcase] passed %s seed=%d npcs=%s dungeon=%s sky=%s spawnBaseY=%d saved=%s" % [
		world_name, seed_val, str(npc_names), str(progress.DungeonSite), str(progress.SkyIslandSite),
		int(progress.PlanSpawnBaseY), out_path])
	world.queue_free()
	for _i in range(12):
		await process_frame

func _run() -> void:
	var out_dir := OS.get_environment("SCREENSHOT_DIR")
	if out_dir.is_empty():
		out_dir = ProjectSettings.globalize_path("res://.godot/continuation/vanilla_opening_1280x720")
	DirAccess.make_dir_recursive_absolute(out_dir)
	await _capture_world(out_dir, "ShowcaseSeedA", 11111, "Small", "01_world_seed_11111_spawn.png")
	await _capture_world(out_dir, "ShowcaseSeedB", 88888, "Small", "02_world_seed_88888_spawn.png")
	quit(0)
