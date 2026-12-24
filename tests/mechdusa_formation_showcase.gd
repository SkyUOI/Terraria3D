extends SceneTree

# Rendered Vulkan showcase for UI-MECHDUSA-FORMATION-SHOWCASE:
# 01/02: Live Get Fixed Boi Mechdusa formation after Ocram's Razor summon:
# - Queen center 14px above Skeletron Prime, rotating by Prime.velocity.X * 0.025;
# - Retinazer/Spazmatism upper-side formation offsets, Destroyer pinned below;
# - two linked +/-26px Probes, side-fire flames and 8px/tick leading Probe lasers;
# - vanilla nearest-boss health bar (no four-boss aggregate).

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control
var cam: Camera3D

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func freeze_visual_state() -> void:
	for group in ["boss", "boss_part", "boss_minion", "boss_projectile"]:
		for node in get_nodes_in_group(group):
			if is_instance_valid(node):
				node.set_physics_process(false)

func run() -> void:
	world = load("res://src/main.tscn").instantiate()
	root.add_child(world)
	current_scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	world.get_node("SpawnManager/SpawnTimer").stop()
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
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(180.0) # night: Prime's mechQueen formation is active
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	ui.visible = true
	await create_timer(1.2).timeout
	await process_frame

	world.SetSpecialSeedFlagsForTest(false, true, true)
	player.ClearMainInventory()
	player.GiveItem("MechdusaSummon", 1)
	player.SelectItemById("MechdusaSummon")
	player.UseSelectedItem()
	await physics_frame
	await physics_frame

	# Run ~2.5s so the formation rotates, Spazmatism side-fires, Retinazer fires
	# formation lasers and both linked Probes snap off 8px/tick leading shots while
	# Retinazer's vanilla 60-tick smoothing is mid-swing around its orbit anchor.
	for _i in range(150):
		await physics_frame

	var prime: Node = null
	var rein: Node = null
	var spaz: Node = null
	var destroyer: Node = null
	var types: Array = []
	for node in get_nodes_in_group("boss"):
		if not is_instance_valid(node) or node.is_queued_for_deletion() or bool(node.IsDead):
			continue
		types.append(str(node.TypeId))
		match str(node.TypeId):
			"SkeletronPrime": prime = node
			"Retinazer": rein = node
			"Spazmatism": spaz = node
			"TheDestroyer": destroyer = node
	var probes: Array = []
	for node in get_nodes_in_group("boss_part"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() \
				and str(node.PartKind) == "Probe":
			probes.append(node)
	var center: Vector3 = prime.MechdusaQueenCenterForTest if prime != null else player.global_position
	var angle: float = float(prime.MechdusaFormationAngleForTest) if prime != null else 0.0
	var formation_ok: bool = prime != null and rein != null and spaz != null and destroyer != null \
		and bool(prime.MechdusaFormationActive) and bool(rein.MechdusaFormationActive) \
		and bool(spaz.MechdusaFormationActive) and bool(destroyer.MechdusaFormationActive) \
		and absf(angle) > 0.002 and probes.size() == 2 \
		and bool(probes[0].LinkedFormationActive) and bool(probes[1].LinkedFormationActive) \
		and int(destroyer.DestroyerHitboxCount) == 101 \
		and int(spaz.SpazmatismFormationSideFlamesFired) > 0 \
		and int(rein.RetinazerLasersFired) > 0 \
		and int(probes[0].ProjectilesFired) + int(probes[1].ProjectilesFired) > 0

	# Freeze the live night frame so the screenshot captures the rotating formation and
	# shots; then switch to daylight only for legible showcase lighting (boss physics is
	# frozen so no day-enrage tick runs).
	freeze_visual_state()
	world.DayCycleNode.SetMinutes(600.0)
	await process_frame
	await process_frame
	# Frame the whole four-boss formation (Destroyer below, eyes above, Prime center).
	cam = Camera3D.new()
	cam.name = "MechdusaFormationShowcaseCamera"
	cam.fov = 62.0
	cam.near = 0.05
	root.add_child(cam)
	cam.global_position = center + Vector3(0.0, 4.0, 16.0)
	cam.look_at(center + Vector3(0.0, 3.0, 0.0), Vector3.UP)
	cam.current = true
	for _i in range(4):
		await process_frame

	var bar := ui.find_child("BossHealthBar", true, false) as Control
	var max_label: Label = null
	if bar != null:
		max_label = bar.find_child("Maximum", true, false) as Label
	var nearest: Node = null
	var nearest_dist := INF
	for node in get_nodes_in_group("boss"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and not bool(node.IsDead):
			var dist: float = player.global_position.distance_squared_to(node.global_position)
			if dist < nearest_dist:
				nearest_dist = dist
				nearest = node
	var total_all := 0
	for node in get_nodes_in_group("boss"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and not bool(node.IsDead):
			total_all += int(node.DisplayHealthMax)
	var bar_ok: bool = bar != null and bar.visible and max_label != null and nearest != null \
		and max_label.text == str(int(nearest.DisplayHealthMax)) \
		and int(max_label.text) != total_all
	var ok: bool = formation_ok and bar_ok and int(world.SpawnManager.MechdusaTargetCountForTest()) == 4
	await shot("01_mechdusa_live_formation")

	# 02: Closer three-quarter framing of the same frozen formation.
	cam.global_position = center + Vector3(3.2, 3.2, 12.2)
	cam.look_at(center + Vector3(0.0, 2.8, 0.0), Vector3.UP)
	cam.fov = 62.0
	for _i in range(3):
		await process_frame
	await shot("02_mechdusa_formation_closeup")
	print("Mechdusa formation showcase complete: ok=%s formation=%s bar=%s bosses=%s probes=%d angle=%.4f sideflames=%d lasers=%d probe_shots=%d" % [
		str(ok), str(formation_ok), str(bar_ok), str(types), probes.size(), angle,
		int(spaz.SpazmatismFormationSideFlamesFired) if spaz != null else -1,
		int(rein.RetinazerLasersFired) if rein != null else -1,
		int(probes[0].ProjectilesFired) + int(probes[1].ProjectilesFired) if probes.size() == 2 else -1])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
