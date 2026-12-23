extends SceneTree

# Rendered Vulkan showcase for UI-BUFF-BAR-VANILLA-PARITY:
# 01_buff_bar_resting_timers: six buff icons at vanilla 0.4 resting alpha with
#    timers at icon-local (0, 32) using abbreviated localized durations.
# 02_buff_bar_hover_tooltip: hovered BuffIcon_0 rises to full alpha with tooltip.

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
	player.RemoveBuff("MagicPower")
	player.RemoveBuff("Ironskin")
	player.RemoveBuff("Regeneration")
	player.RemoveBuff("ManaRegeneration")
	player.RemoveBuff("Swiftness")
	player.ApplyBuff("Builder", 2700.0)
	player.ApplyBuff("MagicPower", 14400.0)
	player.ApplyBuff("Ironskin", 14400.0)
	player.ApplyBuff("Regeneration", 14400.0)
	player.ApplyBuff("ManaRegeneration", 14400.0)
	player.ApplyBuff("Swiftness", 14400.0)
	for _i in range(12):
		await process_frame
	var icon0 := ui.find_child("BuffIcon_0", true, false) as Control
	var resting_alpha := float(icon0.modulate.a) if icon0 != null else -1.0
	var timers_ok := true
	for i in range(6):
		var icon := ui.find_child("BuffIcon_%d" % i, true, false) as Control
		if icon == null:
			timers_ok = false
			continue
		var time := icon.find_child("Time", true, false) as Label
		if time == null or time.text.is_empty() or not time.position.is_equal_approx(Vector2(0, 32)):
			timers_ok = false
	await shot("01_buff_bar_resting_timers")

	var hovered_alpha := -1.0
	var tooltip_visible := false
	var hover_icon := ui.find_child("BuffIcon_5", true, false) as Control
	if hover_icon != null:
		_push_motion(hover_icon.get_global_rect().get_center())
		for _i in range(8):
			await process_frame
		hovered_alpha = float(hover_icon.modulate.a)
		var tip := ui.find_child("BuffTooltip", true, false) as Control
		tooltip_visible = tip != null and tip.is_visible_in_tree()
	await shot("02_buff_bar_hover_tooltip")
	print("Buff bar parity showcase complete: slots=%d resting_alpha=%.2f hovered_alpha=%.2f timers_ok=%s tooltip=%s" % [
		int(ui.VisibleBuffSlotCount), resting_alpha, hovered_alpha, str(timers_ok), str(tooltip_visible)])
	var ok := int(ui.VisibleBuffSlotCount) == 6 and absf(resting_alpha - 0.4) < 0.02 \
		and hovered_alpha >= 0.95 and timers_ok and tooltip_visible
	if world != null and is_instance_valid(world):
		world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
