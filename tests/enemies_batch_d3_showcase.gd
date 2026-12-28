extends SceneTree

# Live rendered showcase of all 36 Batch D3 Goblin Army & Classic/Dungeon Skeleton enemies in the 3D voxel world.

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	var out_dir := OS.get_environment("SCREENSHOT_DIR")
	if out_dir.is_empty():
		out_dir = ".godot/continuation/enemies_batch_d3"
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

	var base: Vector3 = player.global_position + Vector3(0.0, 0.0, 0.0)
	var all_36 := [
		"GoblinPeon", "GoblinThief", "GoblinWarrior", "GoblinSorcerer", "GoblinScout", "GoblinArcher",
		"GoblinSummoner", "Skeleton", "UndeadMiner", "ArmoredSkeleton", "SkeletonArcher", "UndeadViking",
		"ArmoredViking", "HeadacheSkeleton", "MisassembledSkeleton", "PantlessSkeleton", "SkeletonTopHat", "SkeletonAstonaut",
		"SkeletonAlien", "BoneThrowingSkeleton", "BoneThrowingSkeleton2", "BoneThrowingSkeleton3", "BoneThrowingSkeleton4", "GreekSkeleton",
		"SporeSkeleton", "LibrarianSkeleton", "AngryBones", "AngryBonesBig", "AngryBonesBigMuscle", "AngryBonesBigHelmet",
		"DarkCaster", "Tim", "RuneWizard", "CursedSkull", "GiantCursedSkull", "DungeonSpirit",
	]
	var floating := {
		"GoblinSummoner": true,
		"CursedSkull": true,
		"GiantCursedSkull": true,
		"DungeonSpirit": true,
	}
	var space: PhysicsDirectSpaceState3D = world.get_world_3d().direct_space_state
	var spawned: Array = []
	for i in all_36.size():
		var name: String = all_36[i]
		var ps: PackedScene = load("res://src/entities/enemies/models/%s.scn" % name)
		var m: Node3D = ps.instantiate()
		world.add_child(m)
		var row := i / 9
		var col := i % 9
		var xz := base + Vector3((col - 4.0) * 1.48, 0.0, -row * 2.15 - 2.0)
		var ground_y := base.y
		var q := PhysicsRayQueryParameters3D.create(
			Vector3(xz.x, base.y + 18.0, xz.z),
			Vector3(xz.x, base.y - 18.0, xz.z)
		)
		var hit: Dictionary = space.intersect_ray(q)
		if not hit.is_empty():
			ground_y = hit.position.y
		var y_off := 0.90 if floating.has(name) else 0.02
		m.global_position = Vector3(xz.x, ground_y + y_off, xz.z)
		m.rotation_degrees = Vector3(0.0, 26.0, 0.0)
		var al = m.get_node_or_null("ArmL")
		var ar = m.get_node_or_null("ArmR")
		if al != null:
			al.rotation = Vector3(-0.22, 0.0, 0.0)
		if ar != null:
			ar.rotation = Vector3(0.22, 0.0, 0.0)
		spawned.append(m)
	cam.look_at_from_position(base + Vector3(0.0, 6.2, 7.6), base + Vector3(0.0, 1.0, -5.0), Vector3.UP)
	for _i in range(40):
		await process_frame
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(out_dir.path_join("01_enemies_batch_d3_live.png"))
	for m in spawned:
		m.queue_free()
	world.queue_free()
	await process_frame
	quit(0)
