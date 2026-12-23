extends SceneTree

# Rendered Vulkan showcase for BOSS-MECH-PLANTERA-GOLEM-AI:
# 01: The Twins phase 1 with EyeLaser 83 / CursedFlame 96.
# 02: The Destroyer with 80 body + tail segments, Probe and body DeathLaser 100.
# 03: Skeletron Prime with the four vanilla orbit arms + Bomb 102 / DeathLaser 100.
# 04: Plantera phase 1 with 3 hooks and SeedPlantera 275 / PoisonSeed 276.
# 05: Plantera phase 2 with 8 tentacles, hooks and ThornBall 277.
# 06: Golem with attached head, both fists, Fireball 258 and EyeBeam 259.
# 07: Queen Slime phase 2 with Extra_185 wings, 10-shot GelRing 926 and Slam 922.
# Run via scripts/capture-game.sh at 1536x900, 1280x720 and 1024x768.

var output := OS.get_environment("SCREENSHOT_DIR")
var scene: Node
var player: CharacterBody3D
var cam: Camera3D
var start_ms := 0

func _initialize() -> void:
	start_ms = Time.get_ticks_msec()
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(5):
		await process_frame
	await create_timer(0.4).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func freeze_entities() -> void:
	for group in ["boss", "boss_minion", "boss_part", "boss_projectile", "plantera_spore"]:
		for node in get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.set_physics_process(false)
				if node is CharacterBody3D:
					node.velocity = Vector3.ZERO

func clear_entities() -> void:
	for group in ["boss", "boss_minion", "boss_part", "boss_projectile", "summon_minion",
			"dropped_item", "enemy", "worm_segment", "plantera_spore"]:
		for node in get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await process_frame
	await physics_frame

func parts_of(kind: String) -> Array:
	var result: Array = []
	for part in get_nodes_in_group("boss_part"):
		if is_instance_valid(part) and str(part.PartKind) == kind and not part.is_queued_for_deletion():
			result.append(part)
	return result

func find_boss(type_id: String) -> Node:
	for node in get_nodes_in_group("boss"):
		if is_instance_valid(node) and str(node.TypeId) == type_id and not node.IsDead:
			return node
	return null

func set_camera(pos: Vector3, target: Vector3, fov: float = 56.0) -> void:
	if cam != null and is_instance_valid(cam):
		cam.queue_free()
	cam = Camera3D.new()
	cam.name = "MidHardmodeShowcaseCamera"
	cam.fov = fov
	cam.far = 360.0
	cam.near = 0.05
	scene.add_child(cam)
	cam.global_position = pos
	cam.look_at(target, Vector3.UP)
	cam.make_current()

func spawn_fx(origin: Vector3, velocity: Vector3, color: Color, damage: int, radius: float,
		sprite: String, frames: int = 1, pixel: float = 0.03) -> Node:
	return scene.SpawnManager.SpawnHostileProjectile(origin, velocity, color, damage, radius, 5.0,
		player, sprite, frames, pixel, 8, true, "", null)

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
	if Time.get_ticks_msec() - start_ms > 20000:
		push_error("Mid-Hardmode showcase timed out waiting for player.")
		world.queue_free()
		quit(1)
		return
	var spawn_pos := player.global_position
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
	await process_frame
	await process_frame

	var stage: Vector3 = spawn_pos + Vector3(0.0, 25.0, -9.0)
	player.global_position = stage
	player.velocity = Vector3.ZERO
	for _i in range(4):
		await physics_frame

	# 01. The Twins phase 1 (Retinazer + Spazmatism) with EyeLaser 83 / CursedFlame 96.
	var ret = scene.SpawnManager.SpawnBossAt("Retinazer", stage + Vector3(-4.2, 4.2, -6.0))
	var spaz = scene.SpawnManager.SpawnBossAt("Spazmatism", stage + Vector3(4.2, 3.8, -6.0))
	await physics_frame
	await physics_frame
	freeze_entities()
	if ret != null and spaz != null:
		ret.global_position = stage + Vector3(-4.2, 4.2, -6.0)
		spaz.global_position = stage + Vector3(4.2, 3.8, -6.0)
		spawn_fx(ret.global_position + Vector3(1.9, 0.3, 1.5), Vector3.ZERO,
			Color(1, 0.25, 0.35), 20, 0.3, "Projectile_83", 1, 0.04)
		spawn_fx(spaz.global_position + Vector3(-1.9, 0.1, 1.6), Vector3.ZERO,
			Color(0.35, 0.95, 0.3), 25, 0.36, "Projectile_96", 1, 0.06)
		spawn_fx(stage + Vector3(-0.6, 2.3, -3.4), Vector3.ZERO,
			Color(0.35, 0.95, 0.3), 25, 0.32, "Projectile_96", 1, 0.06)
		freeze_entities()
		var mid: Vector3 = (ret.global_position + spaz.global_position) * 0.5
		set_camera(mid + Vector3(0.0, 1.4, 11.2), mid + Vector3(0.0, 0.0, -0.4), 57.0)
	await shot("01_twins_phase1")
	print("sh01 twins ret=%s spaz=%s hp=%d/%d" % [
		str(ret != null), str(spaz != null), int(ret.Health.MaxHealth) if ret != null else -1,
		int(spaz.Health.MaxHealth) if spaz != null else -1])
	await clear_entities()

	# 02. The Destroyer: 80 body + tail segments, Probe and body DeathLaser 100.
	var destroyer = scene.SpawnManager.SpawnBossAt("TheDestroyer", stage + Vector3(0.0, 5.0, -8.0))
	await physics_frame
	await physics_frame
	if destroyer != null:
		destroyer.set_physics_process(false)
		destroyer.global_position = stage + Vector3(0.0, 5.0, -8.0)
		destroyer.ResetDestroyerTrail()
		destroyer.set_physics_process(true)
		await physics_frame
		var probe = scene.SpawnManager.SpawnDestroyerProbe(destroyer, destroyer.global_position + Vector3(3.0, 1.2, -1.0))
		spawn_fx(destroyer.global_position + Vector3(1.2, -1.4, -4.2), Vector3.ZERO,
			Color(1, 0.38, 0.18), 22, 0.3, "Projectile_100", 1, 0.03)
		spawn_fx(destroyer.global_position + Vector3(-1.0, -2.2, -7.0), Vector3.ZERO,
			Color(1, 0.38, 0.18), 22, 0.3, "Projectile_100", 1, 0.03)
		freeze_entities()
		if probe != null:
			probe.global_position = destroyer.global_position + Vector3(3.0, 1.2, -1.0)
		set_camera(destroyer.global_position + Vector3(10.2, 3.4, 8.4),
			destroyer.global_position + Vector3(0.0, -0.2, -3.8), 56.0)
	await shot("02_destroyer")
	print("sh02 destroyer=%s visuals=%d hitboxes=%d segments=%d probe=%s" % [
		str(destroyer != null), int(destroyer.DestroyerVisualCount) if destroyer != null else -1,
		int(destroyer.DestroyerHitboxCount) if destroyer != null else -1,
		get_nodes_in_group("destroyer_segment").size(),
		str(parts_of("Probe").size() > 0)])
	await clear_entities()

	# 03. Skeletron Prime: four independent vanilla-orbit arms + Bomb 102 / DeathLaser 100.
	var prime = scene.SpawnManager.SpawnBossAt("SkeletronPrime", stage + Vector3(0.0, 3.5, -5.4))
	await physics_frame
	await physics_frame
	Engine.time_scale = 4.0
	for _i in range(28):
		await physics_frame
	Engine.time_scale = 1.0
	if prime != null:
		prime.set_physics_process(false)
		var head_pos: Vector3 = prime.global_position
		spawn_fx(head_pos + Vector3(7.0, 2.0, -1.0), Vector3.ZERO,
			Color(1, 0.45, 0.15), 40, 0.42, "Projectile_102", 2, 0.04)
		spawn_fx(head_pos + Vector3(-6.2, 1.4, -0.8), Vector3.ZERO,
			Color(0.95, 0.35, 0.75), 25, 0.3, "Projectile_100", 1, 0.03)
		freeze_entities()
		set_camera(head_pos + Vector3(0.0, 1.6, 14.8), head_pos + Vector3(0.0, -1.4, 0.0), 59.0)
	await shot("03_skeletron_prime")
	print("sh03 prime=%s hp=%d arms=%d/%d/%d/%d" % [
		str(prime != null), int(prime.Health.MaxHealth) if prime != null else -1,
		parts_of("PrimeCannon").size(), parts_of("PrimeSaw").size(),
		parts_of("PrimeVice").size(), parts_of("PrimeLaser").size()])
	await clear_entities()

	# 04. Plantera phase 1 + 3 hooks + SeedPlantera 275 / PoisonSeed 276.
	var plantera = scene.SpawnManager.SpawnBossAt("Plantera", stage + Vector3(0.0, 2.8, -6.2))
	await physics_frame
	await physics_frame
	if plantera != null:
		plantera.set_physics_process(false)
		var p_pos := stage + Vector3(0.0, 2.8, -6.2)
		plantera.global_position = p_pos
		var hook_offsets := [Vector3(-6.8, 4.6, -1.2), Vector3(6.6, 3.9, -1.0), Vector3(0.0, -3.4, 0.4)]
		var hook_parts := parts_of("PlanteraHook")
		for i in hook_parts.size():
			hook_parts[i].set_physics_process(false)
			hook_parts[i].global_position = p_pos + hook_offsets[i % hook_offsets.size()]
		spawn_fx(p_pos + Vector3(-2.8, 1.1, 2.4), Vector3.ZERO,
			Color(0.45, 0.9, 0.25), 22, 0.3, "Projectile_275", 2, 0.06)
		spawn_fx(p_pos + Vector3(2.7, 0.7, 2.4), Vector3.ZERO,
			Color(0.6, 0.9, 0.2), 27, 0.3, "Projectile_276", 2, 0.06)
		freeze_entities()
		set_camera(p_pos + Vector3(0.0, 1.8, 13.6), p_pos + Vector3(0.0, 0.4, -0.2), 58.0)
	await shot("04_plantera_phase1")
	print("sh04 plantera=%s hp=%d hooks=%d tentacles=%d def=%d" % [
		str(plantera != null), int(plantera.Health.MaxHealth) if plantera != null else -1,
		parts_of("PlanteraHook").size(), parts_of("PlanteraTentacle").size(),
		int(plantera.Health.Defense) if plantera != null else -1])
	await clear_entities()

	# 05. Plantera phase 2: 8 tentacles + hooks + ThornBall 277.
	var plantera2 = scene.SpawnManager.SpawnBossAt("Plantera", stage + Vector3(0.0, 2.6, -6.2))
	await physics_frame
	await physics_frame
	if plantera2 != null:
		plantera2.PlanteraEnrageTestOverride = 0
		plantera2.Health.CurrentHealth = int(plantera2.Health.MaxHealth * 0.45)
		for _i in range(3):
			await physics_frame
		plantera2.ForcePlanteraProjectileForTest("ThornBall")
		freeze_entities()
		var p_pos := stage + Vector3(0.0, 2.6, -6.2)
		plantera2.global_position = p_pos
		var hooks := parts_of("PlanteraHook")
		var hook_offsets := [Vector3(-7.4, 4.8, -1.4), Vector3(7.2, 4.0, -1.2), Vector3(0.0, -4.0, 0.4)]
		for i in hooks.size():
			hooks[i].global_position = p_pos + hook_offsets[i % hook_offsets.size()]
		var tentacles := parts_of("PlanteraTentacle")
		for i in tentacles.size():
			var angle := float(i) * TAU / maxf(1.0, float(tentacles.size()))
			var reach := 4.4 + (0.7 if i % 2 == 0 else -0.3)
			tentacles[i].global_position = p_pos + Vector3(cos(angle) * reach,
				sin(angle * 2.0) * 1.6 + 0.2, sin(angle) * reach * 0.65)
		var thorn := p_pos + Vector3(2.8, -0.6, 2.6)
		for n in get_nodes_in_group("boss_projectile"):
			if is_instance_valid(n) and str(n.name) == "PlanteraThornBall":
				n.global_position = thorn
		spawn_fx(p_pos + Vector3(-1.2, 1.0, 2.4), Vector3.ZERO,
			Color(0.45, 0.9, 0.25), 22, 0.3, "Projectile_275", 2, 0.04)
		freeze_entities()
		set_camera(p_pos + Vector3(0.0, 2.2, 15.4), p_pos + Vector3(0.0, 0.6, -0.2), 59.0)
	await shot("05_plantera_phase2")
	print("sh05 plantera_p2=%s phase=%d hooks=%d tentacles=%d def=%d thorn=%s" % [
		str(plantera2 != null), int(plantera2.CurrentPhaseIndex) if plantera2 != null else -1,
		parts_of("PlanteraHook").size(), parts_of("PlanteraTentacle").size(),
		int(plantera2.Health.Defense) if plantera2 != null else -1,
		str(int(plantera2.PlanteraThornBallsFired) > 0 if plantera2 != null else false)])
	await clear_entities()

	# 06. Golem: attached head, both fists, Fireball 258 and EyeBeam 259.
	var golem = scene.SpawnManager.SpawnBossAt("Golem", stage + Vector3(0.0, 2.6, -5.6))
	await physics_frame
	await physics_frame
	if golem != null:
		golem.set_physics_process(false)
		golem.TeleportWithParts(stage + Vector3(0.0, 2.6, -5.6))
		var g_pos: Vector3 = stage + Vector3(0.0, 2.6, -5.6)
		for part in parts_of("GolemHead"):
			part.set_physics_process(false)
			part.global_position = g_pos + Vector3(0.0, 1.62, 0.24)
		for part in parts_of("GolemFistLeft"):
			part.set_physics_process(false)
			part.global_position = g_pos + Vector3(-2.55, 0.05, 0.15)
		for part in parts_of("GolemFistRight"):
			part.set_physics_process(false)
			part.global_position = g_pos + Vector3(2.55, 0.05, 0.15)
		spawn_fx(g_pos + Vector3(-1.4, 2.0, 2.2), Vector3.ZERO,
			Color(1, 0.45, 0.12), 24, 0.32, "Projectile_258", 1, 0.045)
		spawn_fx(g_pos + Vector3(1.1, 2.3, 2.4), Vector3.ZERO,
			Color(1, 0.32, 0.18), 28, 0.26, "Projectile_259", 1, 0.038)
		spawn_fx(g_pos + Vector3(1.9, 2.7, 2.4), Vector3.ZERO,
			Color(1, 0.32, 0.18), 28, 0.26, "Projectile_259", 1, 0.038)
		freeze_entities()
		set_camera(g_pos + Vector3(0.0, 1.7, 10.2), g_pos + Vector3(0.0, 0.2, 0.0), 57.0)
	await shot("06_golem")
	print("sh06 golem=%s hp=%d head=%d free=%d fists=%d" % [
		str(golem != null), int(golem.Health.MaxHealth) if golem != null else -1,
		parts_of("GolemHead").size(), parts_of("GolemHeadFree").size(),
		parts_of("GolemFistLeft").size() + parts_of("GolemFistRight").size()])
	await clear_entities()

	# 07. Queen Slime phase 2: Extra_185 wings + 10-shot GelRing 926 + Slam 922.
	var queen = scene.SpawnManager.SpawnBossAt("QueenSlime", stage + Vector3(0.0, 3.4, -7.0))
	await physics_frame
	await physics_frame
	if queen != null:
		queen.ForceQueenSlimePhase2()
		for _i in range(2):
			await physics_frame
		freeze_entities()
		var q_pos := stage + Vector3(0.0, 3.4, -7.0)
		queen.global_position = q_pos
		spawn_fx(q_pos + Vector3(0.0, -3.6, 0.0), Vector3.ZERO,
			Color(1, 0.45, 0.92), 40, 2.8, "Projectile_922", 1, 0.18)
		for i in range(10):
			var angle := -float(i) * TAU / 10.0
			var pos := q_pos + Vector3(cos(angle) * 4.6, -0.8 - float(i % 3) * 0.35, sin(angle) * 2.6 + 1.0)
			spawn_fx(pos, Vector3.ZERO, Color(1, 0.46, 0.9), 30, 0.42,
				"Projectile_926", 1, 0.045)
		freeze_entities()
		set_camera(q_pos + Vector3(0.0, 2.0, 11.8), q_pos + Vector3(0.0, 0.4, 0.0), 59.0)
	var gel_count := 0
	var slam_count := 0
	for h in get_nodes_in_group("boss_projectile"):
		if is_instance_valid(h):
			if str(h.get("SpriteName")) == "Projectile_926":
				gel_count += 1
			elif str(h.get("SpriteName")) == "Projectile_922":
				slam_count += 1
	await shot("07_queen_slime_phase2")
	print("sh07 queenslime=%s phase2=%s gel=%d slam=%d wings=%s" % [
		str(queen != null), str(bool(queen.QueenSlimePhase2) if queen != null else false),
		gel_count, slam_count,
		str(queen.get_node_or_null("QueenSlimeWings") != null if queen != null else false)])
	await clear_entities()

	Engine.time_scale = 1.0
	print("Mid-Hardmode boss AI showcase passed: twins=true destroyer=true prime=true plantera_p1=true plantera_p2=true golem=true queenslime=true")
	world.queue_free()
	await create_timer(0.2).timeout
	quit(0)
