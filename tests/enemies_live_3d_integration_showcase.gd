extends SceneTree

# Live gameplay 3D integration showcase: spawns REAL runtime gameplay Entity / Boss / BossPart /
# Event Enemy / Trail / Bound NPC instances in Main world, verifies programmatically that ZERO
# active 2D Hd2dQuad cardboard cutouts remain visible on any spawned entity/segment/part, and
# captures panoramic rendered screenshots via scripts/capture-game.sh.

func _initialize() -> void:
	call_deferred("_run")

func _freeze_tree(node: Node) -> void:
	node.set_physics_process(false)
	node.set_process(false)
	for child in node.get_children():
		_freeze_tree(child)

func _count_visible_2d_quads(root: Node, out_leaks: Array) -> void:
	if root is MeshInstance3D and root.name == "Hd2dQuad" and root.is_visible_in_tree():
		out_leaks.append(str(root.get_path()))
	for child in root.get_children():
		_count_visible_2d_quads(child, out_leaks)

func _run() -> void:
	var out_dir := OS.get_environment("SCREENSHOT_DIR")
	if out_dir == "":
		out_dir = OS.get_environment("CAPTURE_DIR")
	if out_dir == "":
		out_dir = "/tmp/live_3d_integration"
	DirAccess.make_dir_recursive_absolute(out_dir)

	var main_scene: PackedScene = load("res://src/main.tscn")
	var main := main_scene.instantiate()
	root.add_child(main)
	current_scene = main

	for _i in range(20):
		await process_frame
		await physics_frame

	if main.has_node("Ui"):
		main.get_node("Ui").visible = false
	main.SpawnManager.SpawnTimer.stop()

	# Clear any natural ambient spawns before setting our curated live arena
	for grp in ["enemy", "boss", "boss_minion", "boss_part", "boss_projectile", "npc"]:
		for n in get_nodes_in_group(grp):
			if is_instance_valid(n) and not n.is_queued_for_deletion():
				n.queue_free()
	await process_frame
	await physics_frame

	# Build a bright sunlit sky terrace with solid floor collision so live entities stand cleanly
	var base := Vector3(0.0, 260.0, 0.0)
	var stage := Node3D.new()
	stage.name = "Live3dArena"
	main.add_child(stage)

	var floor_body := StaticBody3D.new()
	floor_body.position = base + Vector3(0.0, -0.2, -3.0)
	var floor_col := CollisionShape3D.new()
	var floor_shape := BoxShape3D.new()
	floor_shape.size = Vector3(54.0, 0.4, 38.0)
	floor_col.shape = floor_shape
	floor_body.add_child(floor_col)
	var floor_mi := MeshInstance3D.new()
	var floor_mesh := BoxMesh.new()
	floor_mesh.size = Vector3(54.0, 0.4, 38.0)
	floor_mi.mesh = floor_mesh
	var floor_mat := StandardMaterial3D.new()
	floor_mat.albedo_color = Color(0.28, 0.46, 0.24)
	floor_mat.roughness = 0.92
	floor_mi.material_override = floor_mat
	floor_body.add_child(floor_mi)
	stage.add_child(floor_body)

	var player = main.Player
	if player != null:
		player.set_physics_process(false)
		player.global_position = base + Vector3(0.0, 1.0, 16.0)
		player.visible = false

	var sun := DirectionalLight3D.new()
	sun.light_energy = 1.6
	sun.rotation_degrees = Vector3(-42.0, 28.0, 0.0)
	stage.add_child(sun)

	var fill := DirectionalLight3D.new()
	fill.light_energy = 0.75
	fill.light_color = Color(0.84, 0.91, 1.0)
	fill.rotation_degrees = Vector3(-18.0, -145.0, 0.0)
	stage.add_child(fill)

	var spawned: Array = []

	# Row 1 (front ground): classic + biome + hardmode live Enemy instances via SpawnMinion
	var row1_types := [
		"Zombie", "DemonEye", "GoblinWarrior", "Skeleton", "RainbowSlime",
		"UmbrellaSlime", "Paladin", "IceGolem", "Medusa", "Unicorn",
		"GraniteGolem", "SandElemental", "Demon", "Pixie",
	]
	for i in range(row1_types.size()):
		var tid: String = row1_types[i]
		var x := -14.0 + float(i) * 2.15
		var pos := base + Vector3(x, 1.2, 6.0)
		main.SpawnManager.SpawnMinion(tid, pos)
		for n in get_nodes_in_group("enemy"):
			if is_instance_valid(n) and n.TypeId == tid and n not in spawned:
				n.global_position = pos
				spawned.append(n)
				break

	# Row 2 (midground): specialized event enemies + trailing worms + newly wired boss minions!
	var bm_dread = main.WorldEvents.SpawnBloodMoonFishingEnemyForTest(618, base + Vector3(-14.5, 2.2, 0.5))
	if bm_dread != null:
		spawned.append(bm_dread)
	var bm_eel = main.WorldEvents.SpawnBloodMoonFishingEnemyForTest(621, base + Vector3(-10.0, 2.2, 0.5))
	if bm_eel != null:
		spawned.append(bm_eel)
	var mothron = main.WorldEvents.SpawnMothronEnemyForTest(477, base + Vector3(-5.2, 2.5, 0.5))
	if mothron != null:
		spawned.append(mothron)
	var dd2_drakin = main.WorldEvents.SpawnDd2EnemyForTest(570, base + Vector3(-1.2, 1.3, 0.5))
	if dd2_drakin != null:
		spawned.append(dd2_drakin)
	var wyvern = main.SpawnManager.SpawnBetsyWyvern(null, base + Vector3(2.8, 2.5, 0.5))
	if wyvern != null:
		spawned.append(wyvern)
	var crawltipede = main.SpawnManager.SpawnLunarEnemy("SolarCrawltipede", base + Vector3(7.5, 2.4, 0.5), "")
	if crawltipede != null:
		spawned.append(crawltipede)
	var weaver = main.SpawnManager.SpawnLunarEnemy("StardustMilkywayWeaver", base + Vector3(12.2, 2.4, 0.5), "")
	if weaver != null:
		spawned.append(weaver)

	# Row 3 (back grand bosses + newly upgraded 3D boss parts & trails!)
	var pumpking = main.SpawnManager.SpawnBossAt("Pumpking", base + Vector3(-15.0, 4.5, -8.0))
	if pumpking != null:
		spawned.append(pumpking)
	var skel = main.SpawnManager.SpawnBossAt("Skeletron", base + Vector3(-9.0, 4.5, -8.5))
	if skel != null:
		spawned.append(skel)
	var moon = main.SpawnManager.SpawnBossAt("MoonLord", base + Vector3(0.5, 4.2, -10.5))
	if moon != null:
		spawned.append(moon)
		var ml_eye = main.SpawnManager.SpawnMoonLordTrueEye(moon, base + Vector3(6.8, 5.2, -7.5), 0)
		if ml_eye != null:
			spawned.append(ml_eye)
	var cultist = main.SpawnManager.SpawnBossAt("LunaticCultist", base + Vector3(12.5, 4.2, -8.5))
	if cultist != null:
		spawned.append(cultist)
		var dragon = main.SpawnManager.SpawnCultistDragon(cultist, base + Vector3(15.5, 4.8, -6.5))
		if dragon != null:
			spawned.append(dragon)
		var clone = main.SpawnManager.SpawnCultistClone(cultist, 0, base + Vector3(9.6, 3.2, -7.0))
		if clone != null:
			spawned.append(clone)
	var destroyer = main.SpawnManager.SpawnBossAt("TheDestroyer", base + Vector3(-7.0, 3.2, -7.0))
	if destroyer != null:
		var probe = main.SpawnManager.SpawnDestroyerProbe(destroyer, base + Vector3(-5.8, 3.0, -3.5))
		if probe != null:
			spawned.append(probe)
		destroyer.queue_free()

	# Let 3 physics frames run so multi-part bosses (MoonLord Head/Hands, Skeletron Hands) spawn & settle
	for _i in range(3):
		await physics_frame
		await process_frame

	# Keep MoonLord Head & Hands cleanly framed around MoonLord Core and Skeletron Hands beside Skeletron
	for part in get_nodes_in_group("boss_part"):
		if is_instance_valid(part) and not part.is_queued_for_deletion():
			var kind := str(part.PartKind)
			if kind == "MoonLordHead" and moon != null:
				part.global_position = moon.global_position + Vector3(0.0, 4.8, 0.2)
			elif kind == "MoonLordHandLeft" and moon != null:
				part.global_position = moon.global_position + Vector3(-4.8, 1.2, 0.5)
			elif kind == "MoonLordHandRight" and moon != null:
				part.global_position = moon.global_position + Vector3(4.8, 1.2, 0.5)
			elif kind == "SkeletronHand" and skel != null:
				var sign_x := -1.0 if str(part.name).ends_with("Left") else 1.0
				part.global_position = skel.global_position + Vector3(sign_x * 2.8, -0.8, 0.4)
			_freeze_tree(part)

	# Snap midground flyers cleanly above the floor and freeze all live entities
	if mothron != null and is_instance_valid(mothron):
		mothron.global_position = base + Vector3(-5.2, 2.5, 0.5)
	if dd2_drakin != null and is_instance_valid(dd2_drakin):
		dd2_drakin.global_position = base + Vector3(-1.2, 1.2, 0.5)
	if wyvern != null and is_instance_valid(wyvern):
		wyvern.global_position = base + Vector3(2.8, 2.5, 0.5)

	for node in spawned:
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			_freeze_tree(node)
			var m3 = node.get_node_or_null("Enemy3dModel")
			if m3 is Node3D:
				m3.rotation = Vector3.ZERO

	# Programmatic ZERO-CARDBOARD audit across ALL spawned entities & boss parts!
	var visible_quads: Array = []
	for node in spawned:
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			_count_visible_2d_quads(node, visible_quads)
	for part in get_nodes_in_group("boss_part"):
		if is_instance_valid(part) and not part.is_queued_for_deletion():
			_count_visible_2d_quads(part, visible_quads)

	print("LIVE_3D_SPAWNED_COUNT=", spawned.size())
	print("LIVE_3D_BOSS_PARTS_COUNT=", get_nodes_in_group("boss_part").size())
	print("LIVE_3D_VISIBLE_2D_QUADS=", visible_quads.size())
	if visible_quads.size() > 0:
		for leak in visible_quads:
			push_error("CARDBOARD_LEAK: " + str(leak))
	else:
		print("LIVE_3D_INTEGRATION_ZERO_CARDBOARD_OK")

	var cam := Camera3D.new()
	cam.fov = 44.0
	cam.far = 250.0
	stage.add_child(cam)
	cam.make_current()
	cam.global_position = base + Vector3(0.0, 13.0, 26.5)
	cam.look_at(base + Vector3(0.0, 4.4, -3.5), Vector3.UP)

	for _i in range(4):
		await process_frame

	var shot_path := out_dir.path_join("live_3d_integration.png")
	root.get_viewport().get_texture().get_image().save_png(shot_path)
	print("SAVED_LIVE_SHOT=", shot_path)

	for grp in ["enemy", "boss", "boss_minion", "boss_part", "boss_projectile", "npc"]:
		for n in get_nodes_in_group(grp):
			if is_instance_valid(n) and not n.is_queued_for_deletion():
				n.queue_free()
	main.queue_free()
	await process_frame
	await process_frame
	quit(0 if visible_quads.size() == 0 else 1)
