extends SceneTree

# Live rendered showcase of all 36 Batch D4 Hardmode Dungeon & Bat/Flyer enemies in the 3D voxel world.

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	var out_dir := OS.get_environment("SCREENSHOT_DIR")
	if out_dir.is_empty():
		out_dir = ".godot/continuation/enemies_batch_d4"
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

	var base: Vector3 = player.global_position + Vector3(0.0, 0.0, -7.8)
	var all_36 := [
		"RustyArmoredBonesAxe", "RustyArmoredBonesFlail", "RustyArmoredBonesSword", "RustyArmoredBonesSwordNoArmor",
		"BlueArmoredBones", "BlueArmoredBonesMace", "BlueArmoredBonesNoPants", "BlueArmoredBonesSword",
		"HellArmoredBones", "HellArmoredBonesSpikeShield", "HellArmoredBonesMace", "HellArmoredBonesSword",
		"RaggedCaster", "RaggedCasterOpenCoat", "Necromancer", "NecromancerArmored",
		"DiabolistRed", "DiabolistWhite", "BoneLee", "Paladin",
		"SkeletonSniper", "TacticalSkeleton", "SkeletonCommando", "CaveBat",
		"JungleBat", "Hellbat", "GiantBat", "IlluminantBat",
		"IceBat", "Lavabat", "GiantFlyingFox", "VampireBat",
		"SporeBat", "Harpy", "Vulture", "Raven",
	]
	var winged := {
		"CaveBat": true, "JungleBat": true, "Hellbat": true, "GiantBat": true,
		"IlluminantBat": true, "IceBat": true, "Lavabat": true, "GiantFlyingFox": true,
		"VampireBat": true, "SporeBat": true, "Harpy": true, "Vulture": true, "Raven": true,
	}
	var spawned: Array = []
	for i in all_36.size():
		var name: String = all_36[i]
		var ps: PackedScene = load("res://src/entities/enemies/models/%s.scn" % name)
		var m: Node3D = ps.instantiate()
		world.add_child(m)
		var row := i / 9
		var col := i % 9
		var y_off := 1.05 if winged.has(name) else 0.05
		m.global_position = base + Vector3((col - 4.0) * 1.56, y_off, -row * 2.25)
		m.rotation_degrees = Vector3(0.0, 26.0, 0.0)
		var wl = m.get_node_or_null("WingL")
		var wr = m.get_node_or_null("WingR")
		if wl != null and wr != null:
			var angle := 0.22 if (i % 2 == 0) else -0.18
			wl.rotation = Vector3(0.0, 0.0, -angle)
			wr.rotation = Vector3(0.0, 0.0, angle)
		spawned.append(m)
	cam.look_at_from_position(base + Vector3(0.0, 4.9, 8.6), base + Vector3(0.0, 1.05, -3.4), Vector3.UP)
	for _i in range(20):
		await process_frame
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(out_dir.path_join("01_enemies_batch_d4_live.png"))
	for m in spawned:
		m.queue_free()
	world.queue_free()
	await process_frame
	quit(0)
