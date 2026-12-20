extends SceneTree

# Rendered Vulkan showcase for COM-FOOD-JOJACOLA-WELLFED-BATCH:
# 01: Inventory hover tooltip for Joja Cola (name, Consumable, vanilla MinorStats + quote).
# 02: After eating one Joja Cola: hotbar count decremented and Vanilla Buff_26 Well Fed icon/timer.
# 03: Well Fed buff icon hover tooltip (name + vanilla description).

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

func _push_motion(pos: Vector2) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	root.push_input(motion, true)

func _tr(key: String) -> String:
	return str(TranslationServer.translate(key))

func _resolved_joja_tooltip() -> String:
	var raw := _tr("Items.ItemTooltip.JojaCola")
	var minor := _tr("Items.CommonItemTooltip.MinorStats")
	return raw.replace("{$CommonItemTooltip.MinorStats}", minor)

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
	await create_timer(2.0).timeout
	await process_frame

	player.ClearMainInventory()
	player.GiveItem("JojaCola", 2)
	player.SelectHotbarSlot(0)
	await process_frame

	# 01: Inventory tooltip.
	ui.SetPlayerInventoryOpen(true)
	await process_frame
	ui.RefreshAllHud()
	await process_frame
	var slot := ui.find_child("InvSlot_0", true, false) as Control
	var ok1 := false
	var tip_text := ""
	if slot != null:
		_push_motion(slot.get_global_rect().get_center())
		await process_frame
		await process_frame
		await shot("01_joja_cola_inventory_tooltip")
		var tooltip := ui.find_child("Tooltip", true, false) as Control
		tip_text = str((ui.find_child("TooltipText", true, false) as Label).text)
		print("Inventory tooltip visible=%s text=%s" % [str(tooltip != null and tooltip.is_visible_in_tree()), tip_text.replace("\n", " | ")])
		var expected_name := _tr("Items.ItemName.JojaCola")
		var expected_tip := _resolved_joja_tooltip()
		ok1 = tooltip != null and tooltip.is_visible_in_tree() \
			and tip_text.contains(expected_name) and tip_text.contains(expected_tip)
	ui.SetPlayerInventoryOpen(false)
	await process_frame

	# 02: Consume one Joja Cola, show Well Fed buff icon/timer on HUD.
	var base_def := int(player.EffectiveDefense)
	var base_speed := float(player.EffectiveSpeed)
	player.SelectHotbarSlot(0)
	player.UseSelectedItem()
	await process_frame
	await process_frame
	await process_frame
	var remaining := float(player.GetBuffRemainingTime("WellFed1"))
	var icon := ui.find_child("BuffIcon_0", true, false) as Control
	var time_label: Label = icon.find_child("Time", true, false) as Label if icon != null else null
	await shot("02_well_fed_buff_active")
	print("After eating Joja Cola count=%d buff=%s remaining=%.2f defense=%d->%d speed_ok=%s buff_icon=%s timer=%s" % [
		int(player.CountInventoryItem("JojaCola")), str(player.HasBuff("WellFed1")), remaining,
		base_def, int(player.EffectiveDefense),
		str(absf((float(player.EffectiveSpeed) - base_speed) - float(player.Speed) * 0.20) < 0.01),
		str(ui.VisibleBuffSlotCount), str(time_label.text if time_label != null else "")])
	var ok2 := int(player.CountInventoryItem("JojaCola")) == 1 \
		and bool(player.HasBuff("WellFed1")) and remaining > 118.0 \
		and int(player.EffectiveDefense) == base_def + 2 \
		and absf((float(player.EffectiveSpeed) - base_speed) - float(player.Speed) * 0.20) < 0.01 \
		and int(ui.VisibleBuffSlotCount) == 1 and icon != null and icon.is_visible_in_tree()

	# 03: Well Fed buff icon hover tooltip.
	var ok3 := false
	if icon != null:
		_push_motion(icon.get_global_rect().get_center())
		await process_frame
		await process_frame
		await shot("03_well_fed_buff_tooltip")
		var buff_tip := ui.find_child("BuffTooltip", true, false) as Control
		var buff_tip_text := str((ui.find_child("BuffTooltipText", true, false) as Label).text)
		print("Buff tooltip visible=%s text=%s icon_buff26=%s" % [
			str(buff_tip != null and buff_tip.is_visible_in_tree()),
			buff_tip_text.replace("\n", " | "),
			str(icon.find_child("Icon", true, false).texture.resource_path.ends_with("Buff_26.png"))])
		ok3 = buff_tip != null and buff_tip.is_visible_in_tree() \
			and buff_tip_text.contains(_tr("Game.BuffName.WellFed")) \
			and buff_tip_text.contains(_tr("Game.BuffDescription.WellFed"))

	player.RemoveBuff("WellFed1")
	ui.SetPlayerInventoryOpen(false)
	print("Joja Cola food showcase complete: tooltip=%s buff=%s buff_tooltip=%s" % [str(ok1), str(ok2), str(ok3)])
	world.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok1 and ok2 and ok3 else 1)
