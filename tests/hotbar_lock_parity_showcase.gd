extends SceneTree

# Rendered Vulkan showcase for UI-HOTBAR-LOCK-VANILLA-PARITY:
# 01_hotbar_lock_normal / 02_hotbar_lock_hover show the cropped vanilla Lock textures
# at (1.8,22.8) 16.2x16.2 with frame1 hover overlay at (0.9,21) 19.8x19.8.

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
	await create_timer(0.3).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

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
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	await process_frame
	await shot("01_hotbar_lock_normal")
	var lock := ui.find_child("HotbarLock", true, false) as Control
	if lock != null:
		lock.mouse_entered.emit()
		await process_frame
		await process_frame
		await shot("02_hotbar_lock_hover")
		lock.mouse_exited.emit()
	print("Hotbar lock parity showcase complete: lock=%s" % str(lock != null))
	if world != null and is_instance_valid(world):
		world.queue_free()
	await create_timer(0.3).timeout
	quit(0)
