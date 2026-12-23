extends SceneTree

# Rendered Vulkan showcase for UI-BUFF-TOOLTIP-MOUSETEXT-PARITY:
# 01_buff_tooltip_mousetext: Builder buff hover draws vanilla MouseText name+description
# with outlined text only (no dark panel) next to the cursor.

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
	await create_timer(0.25).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func _push_motion(pos: Vector2) -> void:
	Input.warp_mouse(pos)
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	root.push_input(motion, true)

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
	await create_timer(0.8).timeout

	player.RemoveBuff("Builder")
	player.ApplyBuff("Builder", 2700.0)
	for _i in range(8):
		await process_frame
	var icon := ui.find_child("BuffIcon_0", true, false) as Control
	var ok := false
	if icon != null:
		Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
		Input.warp_mouse(icon.get_global_rect().get_center())
		await create_timer(0.15).timeout
		_push_motion(icon.get_global_rect().get_center())
		for _i in range(6):
			await process_frame
		var tooltip := ui.find_child("BuffTooltip", true, false) as Control
		var label := ui.find_child("BuffTooltipText", true, false) as Label
		ok = tooltip != null and tooltip.is_visible_in_tree() and tooltip.get_child_count() == 1 \
			and label != null and not label.text.is_empty()
	await shot("01_buff_tooltip_mousetext")
	print("Buff tooltip MouseText showcase complete: ok=%s" % str(ok))
	if world != null and is_instance_valid(world):
		world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
