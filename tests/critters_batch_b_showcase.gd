extends SceneTree

# Live rendered showcase of all 32 Batch B Classic Critters in the 3D voxel forest.

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	var out_dir := OS.get_environment("SCREENSHOT_DIR")
	if out_dir.is_empty():
		out_dir = ".godot/continuation/critters_batch_b"
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(out_dir))

	var world_scene: PackedScene = load("res://src/main.tscn")
	var world: Node = world_scene.instantiate()
	root.add_child(world)
	current_scene = world

	var player: CharacterBody3D = world.get_node("Player")
	for _i in range(240):
		await physics_frame
		if player.is_on_floor():
			break

	world.get_node("SpawnManager/SpawnTimer").stop()
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(640.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	player.set_physics_process(false)
	player.SetThirdPersonView(false)
	var ui := world.get_node_or_null("MainGameUI")
	if ui != null:
		ui.visible = false

	for g in ["npc", "enemy", "ambient_critters", "graveyard_critters"]:
		for n in get_nodes_in_group(g):
			if is_instance_valid(n):
				n.queue_free()
	await process_frame
	await process_frame

	var cam := Camera3D.new()
	cam.fov = 50.0
	root.add_child(cam)
	cam.current = true

	var base: Vector3 = player.global_position + Vector3(0.0, 0.0, -5.5)
	var all_32 := [
		"Bunny", "Squirrel", "SquirrelRed", "Mouse", "Bird", "BirdBlue", "BirdRed", "Duck",
		"DuckWhite", "Penguin", "Seagull", "Owl", "Frog", "Goldfish", "Worm", "TruffleWorm",
		"EnchantedNightcrawler", "Snail", "GlowingSnail", "Grasshopper", "Scorpion", "ScorpionBlack", "Butterfly", "Firefly",
		"LightningBug", "Grubby", "Sluggy", "Buggy", "Turtle", "TurtleJungle", "LadyBug", "Dolphin",
	]
	var spawned: Array = []
	for i in all_32.size():
		var ps: PackedScene = load("res://src/entities/critters/models/%s.scn" % all_32[i])
		var m: Node3D = ps.instantiate()
		world.add_child(m)
		var row := i / 8
		var col := i % 8
		m.global_position = base + Vector3((col - 3.5) * 0.92, 0.08, -row * 1.15)
		m.rotation_degrees = Vector3(0.0, 30.0, 0.0)
		spawned.append(m)
	cam.look_at_from_position(base + Vector3(0.0, 2.3, 4.4), base + Vector3(0.0, 0.25, -1.5), Vector3.UP)
	for _i in range(4):
		await process_frame
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(out_dir.path_join("01_critters_batch_b_live.png"))
	for m in spawned:
		m.queue_free()
	world.queue_free()
	await process_frame
	quit(0)
