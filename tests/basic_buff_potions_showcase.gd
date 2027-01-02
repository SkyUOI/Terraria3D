extends SceneTree

# Rendered Vulkan showcase for ITEM-BASIC-BUFF-POTIONS.
# 01_potions_inventory_tooltip: hotbar shows Regeneration/Swiftness/Ironskin/
#    Mana Regeneration potions with vanilla tooltip.
# 02_buff_bar_four_potion_buffs: QuickBuff consumes all four and the buff bar shows
#    each 480s (28800 tick) buff.
# 03_buff_bar_potion_tooltip: hovered buff icon tooltip.
# Run: bash scripts/capture-game.sh basic-buff-potions tests/basic_buff_potions_showcase.gd 1280x720

var output := OS.get_environment("SCREENSHOT_DIR")
var world: Node
var player: CharacterBody3D
var ui: Control

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String, delay_seconds: float = 0.05) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(delay_seconds).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	var size := DisplayServer.window_get_size()
	root.get_texture().get_image().save_png(
		output.path_join("%s_%dx%d.png" % [file_name, size.x, size.y]))

func _push_motion(pos: Vector2) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	root.push_input(motion, true)

func run() -> void:
	var scene_node = load("res://src/main.tscn").instantiate()
	if DisplayServer.get_name() == "headless":
		scene_node.get_node("Player/VoxelViewer").requires_visuals = false
	root.add_child(scene_node)
	current_scene = scene_node
	world = scene_node
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	var floor_frames := 0
	for _i in range(1800):
		await physics_frame
		if player.Enable and player.is_on_floor():
			floor_frames += 1
			if floor_frames >= 15:
				break
		else:
			floor_frames = 0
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
	player.HealthMax = 100
	player.Health = 100
	player.ManaMax = 100
	player.Mana = 100
	player.ClearAllBuffsForTest()
	player.ClearEquippedGear()
	player.ClearMainInventory()
	player.ResetUseCooldownForTest()
	player.set_physics_process(false)
	player.set_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.HalloweenSeasonOverrideForTest = 0
	ui.visible = true
	await create_timer(1.0).timeout
	await process_frame

	# 01 Inventory hotbar with all four potions and hovered tooltip.
	player.SetMainSlotForTest(0, "RegenerationPotion", 5, 0)
	player.SetMainSlotForTest(1, "SwiftnessPotion", 5, 0)
	player.SetMainSlotForTest(2, "IronskinPotion", 5, 0)
	player.SetMainSlotForTest(3, "ManaRegenerationPotion", 5, 0)
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	var slot := ui.find_child("InvSlot_3", true, false) as Control
	if slot != null:
		_push_motion(slot.get_global_rect().get_center())
		await process_frame
		await process_frame
	await shot("01_potions_inventory_tooltip", 0.35)
	var tip = ui.find_child("Tooltip", true, false)
	var inventory_tip_visible: bool = tip != null and tip.visible and tip.is_visible_in_tree()
	ui.SetPlayerInventoryOpen(false)
	await process_frame

	# 02 QuickBuff consumes all four and shows four 8-minute buff icons.
	player.ResetUseCooldownForTest()
	var quick_used: bool = player.QuickBuff()
	await process_frame
	ui.RefreshAllHud()
	for _i in range(12):
		await process_frame
	var buff_slots := int(ui.VisibleBuffSlotCount)
	var durations_ok := true
	for buff_id in ["Regeneration", "Swiftness", "Ironskin", "ManaRegeneration"]:
		var remaining := float(player.GetBuffRemainingTime(str(buff_id)))
		if remaining < 479.0 or remaining > 480.01:
			durations_ok = false
	await shot("02_buff_bar_four_potion_buffs", 0.25)

	# 03 Hover the first buff icon to show its tooltip.
	var buff_tooltip_visible := false
	var hovered_alpha := -1.0
	var icon := ui.find_child("BuffIcon_0", true, false) as Control
	if icon != null:
		_push_motion(icon.get_global_rect().get_center())
		for _i in range(12):
			await process_frame
		hovered_alpha = float(icon.modulate.a)
		var buff_tip := ui.find_child("BuffTooltip", true, false) as Control
		buff_tooltip_visible = buff_tip != null and buff_tip.is_visible_in_tree()
		await shot("03_buff_bar_potion_tooltip", 0.25)

	print("Basic buff potions showcase complete: tip=%s quick=%s slots=%d durations_ok=%s hover=%.2f buff_tip=%s" % [
		str(inventory_tip_visible), str(quick_used), buff_slots, str(durations_ok),
		hovered_alpha, str(buff_tooltip_visible)])
	var ok := inventory_tip_visible and quick_used and buff_slots == 4 and durations_ok 		and hovered_alpha >= 0.95 and buff_tooltip_visible
	if world != null and is_instance_valid(world):
		world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
