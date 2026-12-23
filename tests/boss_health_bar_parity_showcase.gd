extends SceneTree

# Rendered Vulkan showcase for UI-BOSS-BAR-TEXT-VANILLA-PARITY:
# 01: Eye of Cthulhu classic boss bar with Item_Stack health numbers 700/2800.
# 02: Twins combined health bar (Retinazer + Spazmatism) 14000/30000.
# Run via capture-game.sh at 1536x900, 1280x720 and 1024x768.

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
	for group in ["boss", "boss_minion", "boss_part", "boss_projectile", "dropped_item"]:
		for node in get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion():
				node.queue_free()
	await process_frame
	await physics_frame

func spawn_boss(type_id: String, offset: Vector3) -> Node:
	var boss = world.SpawnManager.SpawnBossAt(type_id, player.global_position + offset)
	if boss != null:
		await physics_frame
		await physics_frame
		if is_instance_valid(boss):
			boss.set_physics_process(false)
	return boss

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
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	ui.visible = true
	await create_timer(1.5).timeout
	await process_frame

	await clear_bosses()
	var eye = await spawn_boss("EyeOfCthulhu", Vector3(0.0, 4.0, -9.0))
	var ok1 := false
	if eye != null:
		eye.Health.MaxHealth = 2800
		eye.Health.CurrentHealth = 700
		await process_frame
		await process_frame
		await shot("01_eye_boss_bar_text")
		var bar = ui.find_child("BossHealthBar", true, false)
		var cur = bar.find_child("Current", true, false)
		var mx = bar.find_child("Maximum", true, false)
		ok1 = bar.visible and str(cur.text) == "700" and str(mx.text) == "2800"
		print("Eye boss bar: visible=%s text=%s/%s fill=%s" % [str(bar.visible), str(cur.text), str(mx.text), str(bar.FillWidth)])

	await clear_bosses()
	var rein = await spawn_boss("Retinazer", Vector3(-2.0, 4.0, -9.0))
	var spaz = await spawn_boss("Spazmatism", Vector3(2.0, 4.0, -9.0))
	var ok2 := false
	if rein != null and spaz != null:
		rein.Health.MaxHealth = 14000
		rein.Health.CurrentHealth = 5000
		spaz.Health.MaxHealth = 16000
		spaz.Health.CurrentHealth = 9000
		await process_frame
		await process_frame
		await shot("02_twins_boss_bar_text")
		var bar = ui.find_child("BossHealthBar", true, false)
		var cur = bar.find_child("Current", true, false)
		var mx = bar.find_child("Maximum", true, false)
		ok2 = bar.visible and str(cur.text) == "14000" and str(mx.text) == "30000"
		print("Twins boss bar: visible=%s text=%s/%s fill=%s" % [str(bar.visible), str(cur.text), str(mx.text), str(bar.FillWidth)])

	print("Boss health bar parity showcase complete: eye=%s twins=%s" % [str(ok1), str(ok2)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok1 and ok2 else 1)
