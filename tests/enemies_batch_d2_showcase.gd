extends SceneTree

# Live rendered showcase of all 36 Batch D2 Zombie-family & Blood Moon Undead enemies in the 3D voxel world.

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	var out_dir := OS.get_environment("SCREENSHOT_DIR")
	if out_dir.is_empty():
		out_dir = ".godot/continuation/enemies_batch_d2"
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

	var base: Vector3 = player.global_position + Vector3(0.0, 0.0, -8.0)
	var all_36 := [
		"Zombie", "DoctorBones", "TheGroom", "BaldZombie", "ZombieEskimo", "PincushionZombie",
		"SlimedZombie", "SwampZombie", "TwiggyZombie", "FemaleZombie", "ZombieRaincoat", "ZombieMushroom",
		"ZombieMushroomHat", "ZombieDoctor", "ZombieSuperman", "ZombiePixie", "ZombieXmas", "ZombieSweater",
		"ZombieElf", "ZombieElfBeard", "ZombieElfGirl", "ArmedZombie", "ArmedZombieEskimo", "ArmedZombiePincussion",
		"ArmedZombieSlimed", "ArmedZombieSwamp", "ArmedZombieTwiggy", "ArmedZombieCenx", "BloodZombie", "Drippler",
		"TheBride", "ZombieMerman", "TorchZombie", "ArmedTorchZombie", "MaggotZombie", "MossZombie",
	]
	var spawned: Array = []
	for i in all_36.size():
		var name: String = all_36[i]
		var ps: PackedScene = load("res://src/entities/enemies/models/%s.scn" % name)
		var m: Node3D = ps.instantiate()
		world.add_child(m)
		var row := i / 9
		var col := i % 9
		var y_off := 0.85 if name == "Drippler" else 0.05
		m.global_position = base + Vector3((col - 4.0) * 1.48, y_off, -row * 2.15)
		m.rotation_degrees = Vector3(0.0, 26.0, 0.0)
		# Pose outstretched zombie arms in live showcase!
		var al = m.get_node_or_null("ArmL")
		var ar = m.get_node_or_null("ArmR")
		if al != null:
			al.rotation = Vector3(-1.30, 0.0, 0.0)
		if ar != null:
			ar.rotation = Vector3(-1.30, 0.0, 0.0)
		spawned.append(m)
	cam.look_at_from_position(base + Vector3(0.0, 4.6, 8.2), base + Vector3(0.0, 1.0, -3.2), Vector3.UP)
	for _i in range(4):
		await process_frame
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(out_dir.path_join("01_enemies_batch_d2_live.png"))
	for m in spawned:
		m.queue_free()
	world.queue_free()
	await process_frame
	quit(0)
