extends SceneTree

# Live rendered showcase of all 39 Batch D1 Slime-family & Demon-Eye-family enemies in the 3D voxel world.

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	var out_dir := OS.get_environment("SCREENSHOT_DIR")
	if out_dir.is_empty():
		out_dir = ".godot/continuation/enemies_batch_d1"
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
	cam.fov = 52.0
	root.add_child(cam)
	cam.current = true

	var base: Vector3 = player.global_position + Vector3(0.0, 0.0, -7.5)
	var all_39 := [
		"MotherSlime", "LavaSlime", "DungeonSlime", "CorruptSlime", "Slimer", "Gastropod", "IlluminantSlime", "ToxicSludge",
		"IceSlime", "Crimslime", "SpikedIceSlime", "SpikedJungleSlime", "UmbrellaSlime", "RainbowSlime", "SlimeMasked", "HoppinJack",
		"SlimeRibbonWhite", "SlimeRibbonYellow", "SlimeRibbonGreen", "SlimeRibbonRed", "SlimeSpiked", "SandSlime", "QueenSlimeMinionBlue", "QueenSlimeMinionPink",
		"QueenSlimeMinionPurple", "GoldenSlime", "ShimmerSlime", "BoundTownSlimeOld", "BoundTownSlimePurple", "DemonEye", "ServantofCthulhu", "WanderingEye",
		"CataractEye", "SleepyEye", "DialatedEye", "GreenEye", "PurpleEye", "DemonEyeOwl", "DemonEyeSpaceship",
	]
	var spawned: Array = []
	for i in all_39.size():
		var name: String = all_39[i]
		var ps: PackedScene = load("res://src/entities/enemies/models/%s.scn" % name)
		var m: Node3D = ps.instantiate()
		world.add_child(m)
		var row := i / 8
		var col := i % 8
		var hover_y := 0.55 if (name.ends_with("Eye") or name in ["ServantofCthulhu", "Slimer", "Gastropod", "QueenSlimeMinionPurple", "DemonEyeOwl", "DemonEyeSpaceship"]) else 0.08
		m.global_position = base + Vector3((col - 3.5) * 1.42, hover_y, -row * 1.65)
		m.rotation_degrees = Vector3(0.0, 28.0, 0.0)
		spawned.append(m)
	cam.look_at_from_position(base + Vector3(0.0, 4.2, 6.8), base + Vector3(0.0, 0.45, -2.8), Vector3.UP)
	for _i in range(4):
		await process_frame
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(out_dir.path_join("01_enemies_batch_d1_live.png"))
	for m in spawned:
		m.queue_free()
	world.queue_free()
	await process_frame
	quit(0)
