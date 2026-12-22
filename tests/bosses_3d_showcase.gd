extends SceneTree

# Rendered verification for ART-BOSS-3D-MODELS (batch 2) in the real game scene.
var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var cam: Camera3D
var stage: Vector3

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	for _i in range(4):
		await process_frame
	await create_timer(0.25).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func freeze_entities() -> void:
	for group in ["boss", "boss_minion", "boss_part", "boss_projectile"]:
		for node in get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.set_physics_process(false)
				if node is CharacterBody3D:
					node.velocity = Vector3.ZERO

func clear_entities() -> void:
	for group in ["boss", "boss_minion", "boss_part", "boss_projectile", "summon_minion", "dropped_item", "enemy", "worm_segment", "plantera_spore"]:
		for node in get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await process_frame
	await physics_frame

func set_camera(pos: Vector3, target: Vector3, fov: float = 56.0) -> void:
	if cam != null and is_instance_valid(cam):
		cam.queue_free()
	cam = Camera3D.new()
	cam.name = "Boss3DShowcaseCamera"
	cam.fov = fov
	cam.far = 320.0
	cam.near = 0.05
	scene.add_child(cam)
	cam.global_position = pos
	cam.look_at(target, Vector3.UP)
	cam.make_current()

func find_boss(type_id: String) -> Node:
	for node in get_nodes_in_group("boss"):
		if is_instance_valid(node) and str(node.TypeId) == type_id and not node.IsDead:
			return node
	return null

func spawn_at(type_id: String, pos: Vector3) -> Node:
	var boss = scene.SpawnManager.SpawnBossAt(type_id, pos)
	await physics_frame
	await physics_frame
	freeze_entities()
	if boss != null and is_instance_valid(boss):
		boss.global_position = pos
	await physics_frame
	return boss

func run() -> void:
	var world = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		world.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(world)
	current_scene = world
	scene = world
	player = world.get_node("Player")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	scene.get_node("SpawnManager/SpawnTimer").stop()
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
	scene.SetWorldDifficulty("Classic")
	scene.DayCycleNode.TimeFrozen = true
	scene.DayCycleNode.SetMinutes(600.0)
	scene.WorldEvents.AutoWeatherEnabled = false
	scene.WorldEvents.set_process(false)
	scene.WorldEvents.SetRain(false)
	if scene.get("MainGameUi") != null:
		scene.MainGameUi.hide()
	await process_frame
	await process_frame
	stage = player.global_position + Vector3(0.0, 26.0, -10.0)

	# 01. The Destroyer: head + 80 body + tail 3D segments.
	var destroyer = await spawn_at("TheDestroyer", stage + Vector3(0.0, 4.0, -4.0))
	if destroyer != null:
		var dp: Vector3 = destroyer.global_position
		set_camera(dp + Vector3(9.0, 5.0, 8.0), dp + Vector3(0.0, -0.8, -5.0), 58.0)
		await shot("01_destroyer")
		var seg0 = destroyer.get_node_or_null("DestroyerSegment_0/Model3D")
		var seg80 = destroyer.get_node_or_null("DestroyerSegment_80/Model3D")
		print("boss3d destroyer visuals=%d head_model=%s body=%s tail=%s" % [
			int(destroyer.DestroyerVisualCount), str(destroyer.get_node_or_null("Model/Model3D") != null),
			str(seg0 != null), str(seg80 != null)])
	await clear_entities()

	# 02. Plantera phase 1.
	var plantera = await spawn_at("Plantera", stage + Vector3(0.0, 2.5, -5.0))
	if plantera != null:
		var pp: Vector3 = plantera.global_position
		set_camera(pp + Vector3(0.0, 1.4, 11.5), pp + Vector3(0.0, 0.0, 0.0), 56.0)
		await shot("02_plantera_p1")
		print("boss3d plantera p1 phase=%d model=%s" % [int(plantera.CurrentPhaseIndex), str(plantera.get_node_or_null("Model/Model3D/Phase1") != null)])
	await clear_entities()

	# 03. Plantera phase 2 (model swap).
	var plantera2 = await spawn_at("Plantera", stage + Vector3(0.0, 2.5, -5.0))
	if plantera2 != null:
		plantera2.Health.CurrentHealth = int(plantera2.Health.MaxHealth * 0.4)
		plantera2.set_physics_process(true)
		for _i in range(3):
			await physics_frame
		freeze_entities()
		var pp2: Vector3 = plantera2.global_position
		set_camera(pp2 + Vector3(0.0, 1.4, 11.5), pp2, 56.0)
		await shot("03_plantera_p2")
		var holder = plantera2.get_node("Model/Model3D")
		print("boss3d plantera p2 phase=%d p1vis=%s p2vis=%s" % [
			int(plantera2.CurrentPhaseIndex), str(holder.get_node("Phase1").visible), str(holder.get_node("Phase2").visible)])
	await clear_entities()

	# 04. Golem body + attached head model.
	var golem = await spawn_at("Golem", stage + Vector3(0.0, 2.6, -4.5))
	if golem != null:
		var gp: Vector3 = stage + Vector3(0.0, 2.6, -4.5)
		golem.TeleportWithParts(gp)
		await physics_frame
		freeze_entities()
		var head_model := false
		for part in get_nodes_in_group("boss_part"):
			if is_instance_valid(part) and str(part.PartKind) == "GolemHead":
				head_model = part.get_node_or_null("Model3D") != null and not part.get_node("Hd2dSprite").visible
		set_camera(gp + Vector3(1.5, 1.8, 12.0), gp + Vector3(0.0, 0.1, 0.0), 56.0)
		await shot("04_golem")
		print("boss3d golem model=%s head_model=%s" % [str(golem.get_node_or_null("Model/Model3D") != null), str(head_model)])
	await clear_entities()

	# 05. Queen Slime base 3D model.
	var queen = await spawn_at("QueenSlime", stage + Vector3(0.0, 3.5, -5.0))
	if queen != null:
		var qp: Vector3 = queen.global_position
		set_camera(qp + Vector3(2.0, 1.6, 11.0), qp, 56.0)
		await shot("05_queen_slime")
		print("boss3d queen_slime model=%s" % str(queen.get_node_or_null("Model/Model3D") != null))
	await clear_entities()

	# 06. Duke Fishron.
	var duke = await spawn_at("DukeFishron", stage + Vector3(0.0, 3.5, -5.0))
	if duke != null:
		var fp: Vector3 = duke.global_position
		set_camera(fp + Vector3(8.0, 1.8, 10.0), fp, 56.0)
		await shot("06_duke_fishron")
		print("boss3d duke model=%s" % str(duke.get_node_or_null("Model/Model3D") != null))
	await clear_entities()

	# 07. Empress of Light.
	var empress = await spawn_at("EmpressOfLight", stage + Vector3(0.0, 3.5, -5.0))
	if empress != null:
		empress.ForceEmpressAttack("Dash")
		await process_frame
		var ep: Vector3 = empress.global_position
		set_camera(ep + Vector3(2.5, 1.2, 12.0), ep, 56.0)
		await shot("07_empress_of_light")
		print("boss3d empress model=%s" % str(empress.get_node_or_null("Model/Model3D") != null))
	await clear_entities()

	# 08. Lunatic Cultist.
	var cultist = await spawn_at("LunaticCultist", stage + Vector3(0.0, 3.0, -5.0))
	if cultist != null:
		var cp: Vector3 = cultist.global_position
		set_camera(cp + Vector3(1.5, 1.0, 9.0), cp, 56.0)
		await shot("08_lunatic_cultist")
		print("boss3d cultist model=%s" % str(cultist.get_node_or_null("Model/Model3D") != null))
	await clear_entities()

	# 09. Deerclops.
	var deer = await spawn_at("Deerclops", stage + Vector3(0.0, 3.0, -5.0))
	if deer != null:
		var drp: Vector3 = deer.global_position
		set_camera(drp + Vector3(2.0, 1.2, 12.0), drp, 56.0)
		await shot("09_deerclops")
		print("boss3d deerclops model=%s" % str(deer.get_node_or_null("Model/Model3D") != null))
	await clear_entities()

	scene.queue_free()
	await create_timer(0.3).timeout
	preload("res://tests/gdunit/WorldCleanup.cs").new().Drain()
	await process_frame
	print("Boss 3D showcase passed")
	quit()
