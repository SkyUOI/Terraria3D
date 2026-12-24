extends SceneTree

# Rendered Vulkan showcase for ITEM-MECHUSA-RAZOR-SUMMON-VANILLA-BAR:
# 01: Ocram's Razor summoned Mechdusa (four mech bosses + two Probes) on Get Fixed Boi.
#     Vanilla boss bar tracks the nearest mechanical boss (Twins share their two-eye bar).
# 02: With only the Twins alive, nearest Retinazer shows the shared two-eye health bar.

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

func freeze_bosses() -> void:
	for boss in get_nodes_in_group("boss"):
		if is_instance_valid(boss):
			boss.set_physics_process(false)
			boss.velocity = Vector3.ZERO
	for part in get_nodes_in_group("boss_part"):
		if is_instance_valid(part):
			part.set_physics_process(false)
	for minion in get_nodes_in_group("boss_minion"):
		if is_instance_valid(minion):
			minion.set_physics_process(false)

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
	world.DayCycleNode.SetMinutes(600.0)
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
	freeze_bosses()
	var prime: Node = null
	var rein: Node = null
	var spaz: Node = null
	var destroyer: Node = null
	for boss in get_nodes_in_group("boss"):
		if not is_instance_valid(boss) or boss.is_queued_for_deletion() or bool(boss.IsDead):
			continue
		match str(boss.TypeId):
			"SkeletronPrime": prime = boss
			"Retinazer": rein = boss
			"Spazmatism": spaz = boss
			"TheDestroyer": destroyer = boss
	var base: Vector3 = player.global_position
	var types: Array = []
	for boss in get_nodes_in_group("boss"):
		if is_instance_valid(boss) and not boss.is_queued_for_deletion() and not bool(boss.IsDead):
			types.append(str(boss.TypeId))
	if prime != null:
		prime.TeleportWithParts(base + Vector3(-4.2, 4.9, -7.2))
	if rein != null:
		rein.TeleportWithParts(base + Vector3(2.8, 5.8, -6.8))
	if spaz != null:
		spaz.TeleportWithParts(base + Vector3(5.6, 3.6, -6.0))
	if destroyer != null:
		destroyer.global_position = base + Vector3(0.8, 2.6, -3.8)
		destroyer.ResetDestroyerTrail()
		destroyer.set_physics_process(true)
		await physics_frame
		destroyer.set_physics_process(false)
		destroyer.velocity = Vector3.ZERO
	var probes: Array = []
	for part in get_nodes_in_group("boss_part"):
		if is_instance_valid(part) and not part.is_queued_for_deletion() \
				and str(part.PartKind) == "Probe" and not bool(part.IsDead):
			probes.append(part)
	for i in probes.size():
		probes[i].global_position = base + Vector3(3.8 + i * 0.9, 3.3 + i * 0.9, -4.4)

	cam = Camera3D.new()
	cam.name = "MechdusaShowcaseCamera"
	cam.fov = 55.0
	cam.near = 0.05
	root.add_child(cam)
	cam.global_position = base + Vector3(0.2, 4.8, 6.6)
	cam.look_at(base + Vector3(0.2, 4.3, -6.5), Vector3.UP)
	cam.current = true
	for _i in range(4):
		await process_frame

	var nearest: Node = null
	var nearest_dist := INF
	for node in get_nodes_in_group("boss"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and not bool(node.IsDead):
			var dist: float = player.global_position.distance_squared_to(node.global_position)
			if dist < nearest_dist:
				nearest_dist = dist
				nearest = node
	var bar := ui.find_child("BossHealthBar", true, false) as Control
	var current_label := bar.find_child("Current", true, false) as Label if bar != null else null
	var max_label := bar.find_child("Maximum", true, false) as Label if bar != null else null
	var expected_max := str(int(nearest.DisplayHealthMax)) if nearest != null else ""
	var total_all := 0
	for node in get_nodes_in_group("boss"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and not bool(node.IsDead):
			total_all += int(node.DisplayHealthMax)
	var ok: bool = int(world.SpawnManager.MechdusaTargetCountForTest()) == 4 \
		and "SkeletronPrime" in types and "Retinazer" in types \
		and "Spazmatism" in types and "TheDestroyer" in types \
		and probes.size() == 2 \
		and player.CountInventoryItem("MechdusaSummon") == 0 \
		and bar != null and bar.visible and max_label != null and expected_max != "" \
		and max_label.text == expected_max and int(max_label.text) != total_all \
		and nearest != null and str(nearest.TypeId) == "TheDestroyer"
	var first_bar_max := str(max_label.text if max_label != null else "?")
	var first_nearest := str(nearest.TypeId if nearest != null else "?")
	await shot("01_mechdusa_summon_vanilla_boss_bar")

	# 02: Keep only the Twins. The nearest Retinazer shows the vanilla shared two-eye bar.
	for node in get_nodes_in_group("boss"):
		if is_instance_valid(node) and str(node.TypeId) not in ["Retinazer", "Spazmatism"]:
			node.queue_free()
	for node in get_nodes_in_group("boss_part"):
		if is_instance_valid(node):
			node.queue_free()
	await process_frame
	await process_frame
	if rein != null:
		rein.TeleportWithParts(base + Vector3(-2.2, 4.0, -5.0))
	if spaz != null:
		spaz.TeleportWithParts(base + Vector3(3.0, 5.1, -6.5))
	for _i in range(4):
		await process_frame
	var twins_ok: bool = rein != null and spaz != null and bar != null and bar.visible \
		and max_label != null and current_label != null \
		and bar.HeadTextureForTest != null \
		and str(bar.HeadTextureForTest.resource_path).ends_with("NPC_Head_Boss_15.png") \
		and current_label.text == str(int(rein.DisplayHealthCurrent)) \
		and max_label.text == str(int(rein.DisplayHealthMax)) \
		and int(rein.DisplayHealthMax) == int(rein.Health.MaxHealth) + int(spaz.Health.MaxHealth)
	await shot("02_mechdusa_twins_shared_boss_bar")
	print("Mechdusa boss showcase complete: ok=%s twins=%s bosses=%s probes=%d bar_max=%s nearest=%s twins_bar=%s" % [
		str(ok), str(twins_ok), str(types), probes.size(),
		first_bar_max, first_nearest,
		str(max_label.text if max_label != null else "?")])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok and twins_ok else 1)
