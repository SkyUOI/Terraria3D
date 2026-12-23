extends SceneTree

# Rendered Vulkan showcase for UI-BOSS-BAR-SPECIAL-RULES-PARITY:
# 01: PirateShip cannon-based bar (NPC_Head_Boss_26).
# 02: MartianSaucer combined part + core bar (NPC_Head_Boss_9).
# 03: Golem body + attached head bar (NPC_Head_Boss_5).

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control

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

func clear_bosses() -> void:
	for group in ["boss", "boss_minion", "boss_part", "boss_projectile", "pirate_ship_cannon",
			"martian_saucer_part", "dropped_item"]:
		for node in get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await process_frame
	await physics_frame
	await physics_frame

func spawn_boss(type_id: String, offset: Vector3 = Vector3(0.0, 4.0, -9.0)) -> Node:
	var boss = world.SpawnManager.SpawnBossAt(type_id, player.global_position + offset)
	if boss == null:
		return null
	for _i in range(3):
		await physics_frame
	await process_frame
	for part in get_nodes_in_group("boss_part"):
		if is_instance_valid(part):
			part.set_physics_process(false)
	if is_instance_valid(boss):
		boss.set_physics_process(false)
	return boss

func bar_status() -> String:
	var bar = ui.find_child("BossHealthBar", true, false)
	if bar == null:
		return "missing"
	var cur = bar.find_child("Current", true, false)
	var mx = bar.find_child("Maximum", true, false)
	return "visible=%s text=%s/%s fill=%s" % [str(bar.visible), str(cur.text), str(mx.text), str(bar.FillWidth)]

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
	player.Health = 400
	player.HealthMax = 400
	player.set_physics_process(false)
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	ui.visible = true
	await create_timer(1.5).timeout
	await process_frame

	var ok := true
	await clear_bosses()
	world.SetWorldDifficulty("Classic")
	var ship = await spawn_boss("PirateShip")
	if ship != null:
		var cannons = get_nodes_in_group("pirate_ship_cannon")
		if cannons.size() >= 2:
			cannons[0].Health.CurrentHealth = 1500
			cannons[1].Health.CurrentHealth = 1750
		await process_frame
		await process_frame
		print("PirateShip: ", bar_status())
		ok = ok and bool(ship.DisplayHealthMax == 8000) and bool(ship.DisplayHealthCurrent == 7250)
		await shot("01_pirate_ship_boss_bar")
	else:
		ok = false

	await clear_bosses()
	var saucer = await spawn_boss("MartianSaucer")
	if saucer != null:
		for part in get_nodes_in_group("martian_saucer_part"):
			if bool(part.IsTurret):
				part.Health.CurrentHealth = int(part.Health.MaxHealth) - 1200
				break
		await process_frame
		await process_frame
		print("MartianSaucer: ", bar_status())
		ok = ok and bool(saucer.DisplayHealthMax == 17000) and bool(saucer.DisplayHealthCurrent == 15800)
		await shot("02_martian_saucer_boss_bar")
	else:
		ok = false

	await clear_bosses()
	var golem = await spawn_boss("Golem")
	if golem != null:
		for part in get_nodes_in_group("boss_part"):
			if str(part.TypeId) == "GolemHead":
				part.Health.CurrentHealth = int(part.Health.MaxHealth) - 2500
				break
		await process_frame
		await process_frame
		print("Golem: ", bar_status())
		ok = ok and bool(golem.DisplayHealthMax == 40000) and bool(golem.DisplayHealthCurrent == 37500)
		await shot("03_golem_boss_bar")
	else:
		ok = false

	print("Special boss bar parity showcase complete: ok=%s" % str(ok))
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
