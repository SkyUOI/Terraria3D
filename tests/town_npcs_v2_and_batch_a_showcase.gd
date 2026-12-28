extends SceneTree

# Live rendered showcase verifying upgraded 0.041m Town NPCs, Bound Town NPCs,
# and Batch A Boss Parts & DD2 structures inside the real 3D game world.

var _world: Node = null

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	var out_dir := OS.get_environment("SCREENSHOT_DIR")
	if out_dir.is_empty():
		out_dir = OS.get_environment("T3_CAPTURE_OUT")
	if out_dir.is_empty():
		out_dir = ".godot/continuation/town_v2_batch_a"
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(out_dir))

	var res := OS.get_environment("T3_CAPTURE_SIZE")
	if not res.is_empty():
		var dims := res.split("x")
		root.borderless = true
		root.size = Vector2i(int(dims[0]), int(dims[1]))
		await process_frame
		await process_frame

	var world_scene: PackedScene = load("res://src/main.tscn")
	_world = world_scene.instantiate()
	root.add_child(_world)
	current_scene = _world

	var player: CharacterBody3D = _world.get_node("Player")
	for _i in range(240):
		await physics_frame
		if player.is_on_floor():
			break

	_world.get_node("SpawnManager/SpawnTimer").stop()
	_world.DayCycleNode.TimeFrozen = true
	_world.DayCycleNode.SetMinutes(640.0)
	_world.WorldEvents.AutoWeatherEnabled = false
	_world.WorldEvents.set_process(false)
	_world.WorldEvents.SetRain(false)
	player.set_physics_process(false)
	player.SetThirdPersonView(false)

	var ui := _world.get_node_or_null("MainGameUI")
	if ui != null:
		ui.visible = false

	# Clear default roaming NPCs/enemies out of camera view
	for g in ["npc", "enemy", "boss", "boss_minion", "boss_part"]:
		for n in get_nodes_in_group(g):
			if is_instance_valid(n):
				n.queue_free()
	await process_frame
	await process_frame

	var cam := Camera3D.new()
	cam.fov = 52.0
	root.add_child(cam)
	cam.current = true

	var base: Vector3 = player.global_position + Vector3(0.0, 0.0, -8.0)

	# Shot 1: Upgraded 0.041m Town NPC hero lineup (12 diverse NPCs standing on voxel terrain)
	var active_sample := [
		"Guide", "Merchant", "Nurse", "Dryad", "Demolitionist", "GoblinTinkerer",
		"Wizard", "Mechanic", "Steampunker", "BestiaryGirl", "WitchDoctor", "SantaClaus",
	]
	var spawned: Array = []
	for i in active_sample.size():
		var ps: PackedScene = load("res://src/entities/npcs/models/%s.scn" % active_sample[i])
		var m: Node3D = ps.instantiate()
		_world.add_child(m)
		var row := i / 6
		var col := i % 6
		m.global_position = base + Vector3((col - 2.5) * 1.45, 0.05, -row * 2.1)
		m.rotation_degrees = Vector3(0.0, 22.0, 0.0)
		spawned.append(m)
	cam.look_at_from_position(base + Vector3(0.0, 2.7, 6.2), base + Vector3(0.0, 0.9, -1.0), Vector3.UP)
	await _snap(out_dir.path_join("01_town_npcs_v2_lineup.png"))
	for m in spawned:
		m.queue_free()
	spawned.clear()
	await process_frame

	# Shot 2: All 7 Bound Town NPCs + rescued counterparts behind them
	var bound_ids := [
		"BoundGoblin", "BoundWizard", "BoundMechanic", "WebbedStylist",
		"SleepingAngler", "BartenderUnconscious", "GolferRescue",
	]
	for i in bound_ids.size():
		var ps: PackedScene = load("res://src/entities/npcs/models/%s.scn" % bound_ids[i])
		var m: Node3D = ps.instantiate()
		_world.add_child(m)
		m.global_position = base + Vector3((i - 3.0) * 1.65, 0.05, 0.0)
		m.rotation_degrees = Vector3(0.0, 24.0, 0.0)
		spawned.append(m)
	cam.look_at_from_position(base + Vector3(0.0, 2.3, 6.4), base + Vector3(0.0, 0.7, 0.0), Vector3.UP)
	await _snap(out_dir.path_join("02_bound_npcs_3d.png"))
	for m in spawned:
		m.queue_free()
	spawned.clear()
	await process_frame

	# Shot 3: Batch A Boss Parts & DD2 structures live in-world
	var parts := [
		["PrimeCannon", Vector3(-6.2, 1.8, -1.0), 0.82],
		["PrimeSaw", Vector3(-4.5, 2.2, -1.0), 0.82],
		["PrimeVice", Vector3(-2.8, 2.0, -1.0), 0.82],
		["PrimeLaser", Vector3(-1.1, 2.1, -1.0), 0.82],
		["GolemFistLeft", Vector3(0.9, 1.8, -1.0), 0.78],
		["Creeper", Vector3(2.8, 1.7, -1.0), 0.68],
		["PumpkingBlade", Vector3(5.2, 2.1, -1.0), 0.82],
		["MartianSaucerTurret", Vector3(-4.8, 1.5, 1.8), 0.85],
		["MartianSaucerCannon", Vector3(-3.0, 1.5, 1.8), 0.78],
		["MartianSaucerCore", Vector3(-1.0, 1.6, 1.8), 0.85],
		["PirateShipCannon", Vector3(1.1, 1.4, 1.8), 0.82],
		["DD2EterniaCrystal", Vector3(3.2, 1.7, 1.8), 0.74],
		["DD2LanePortal", Vector3(5.6, 2.75, 1.5), 1.05],
	]
	for entry in parts:
		var ps: PackedScene = load("res://src/entities/bosses/models/%s.scn" % entry[0])
		var m: Node3D = ps.instantiate()
		_world.add_child(m)
		m.global_position = base + entry[1]
		m.scale = Vector3.ONE * float(entry[2])
		m.rotation_degrees = Vector3(0.0, 22.0, 0.0)
		spawned.append(m)
	cam.look_at_from_position(base + Vector3(0.2, 3.6, 9.8), base + Vector3(0.2, 1.8, 0.4), Vector3.UP)
	await _snap(out_dir.path_join("03_batch_a_parts_and_dd2.png"))
	for m in spawned:
		m.queue_free()
	await process_frame

	_world.queue_free()
	await process_frame
	quit(0)

func _snap(path: String) -> void:
	for _i in range(4):
		await process_frame
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(path)
	print("Saved showcase: ", path)
